using System.Collections.Generic;
using System.IO;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.UIElements;

namespace Suika.UI
{
    // Orthographic Blender stage rendered below the HUD in the same 540 x 960 coordinates.
    internal sealed partial class DockStage : System.IDisposable
    {
        readonly Dictionary<string, Mesh> models = new();
        readonly Mesh[] coins = new Mesh[6];
        readonly Material surface;
        readonly MaterialPropertyBlock props = new();
        readonly CommandBuffer commands = new() { name = "Bank Vault 3D" };
        float openedAt = -1;
        readonly RenderTexture target;
        // One instanced batch per model: the six coins, then the two chips.
        static readonly string[] BatchModels =
            { "Coin0", "Coin1", "Coin2", "Coin3", "Coin4", "Coin5", "Chip2", "Chip5" };
        readonly Matrix4x4[][] batches = new Matrix4x4[8][];
        readonly int[] counts = new int[8];
        Vector2 pan;
        readonly Matrix4x4 projection = GL.GetGPUProjectionMatrix(
            Matrix4x4.Ortho(-270, 270, -480, 480, 1, 1600), true) *
            Matrix4x4.Translate(new Vector3(0, 0, -800));
        static readonly int Tint = Shader.PropertyToID("_DockTint");
        static readonly int Projection = Shader.PropertyToID("_DockProjection");

        public DockStage(VisualElement frame) {
            var data = Resources.Load<TextAsset>("Dock");
            using var reader = new BinaryReader(new MemoryStream(data.bytes));
            int count = reader.ReadInt32();
            for (int i = 0; i < count; i++) {
                string name = reader.ReadString();
                int vertices = reader.ReadInt32(), indices = reader.ReadInt32();
                var mesh = new Mesh { name = name };
                // ArtSource/dock.py writes position, split normal, packed color and UV.
                mesh.SetVertexBufferParams(vertices,
                    new VertexAttributeDescriptor(VertexAttribute.Position),
                    new VertexAttributeDescriptor(VertexAttribute.Normal),
                    new VertexAttributeDescriptor(VertexAttribute.Color, VertexAttributeFormat.UNorm8, 4),
                    new VertexAttributeDescriptor(VertexAttribute.TexCoord0, VertexAttributeFormat.Float32, 2));
                var bytes = reader.ReadBytes(vertices * 36);
                mesh.SetVertexBufferData(bytes, 0, 0, bytes.Length);
                mesh.SetIndexBufferParams(indices, IndexFormat.UInt16);
                var faces = reader.ReadBytes(indices * 2);
                mesh.SetIndexBufferData(faces, 0, 0, faces.Length);
                mesh.subMeshCount = 1;
                mesh.SetSubMesh(0, new SubMeshDescriptor(0, indices));
                mesh.RecalculateBounds();
                mesh.UploadMeshData(true);
                models.Add(name, mesh);
            }
            for (int i = 0; i < coins.Length; i++) coins[i] = models["Coin" + i];
            for (int i = 0; i < batches.Length; i++) batches[i] = new Matrix4x4[1023]; // DrawMeshInstanced limit
            surface = new Material(Resources.Load<Shader>("DockSurface")) {
                enableInstancing = SystemInfo.supportsInstancing
            };
            int width = Mathf.Clamp(Screen.width, 540, 1080);
            target = new RenderTexture(width, Mathf.RoundToInt(width * 16f / 9), 24) { name = "Dock stage" };
            target.Create();
            screen = new Image { image = target, pickingMode = PickingMode.Ignore, scaleMode = ScaleMode.StretchToFill };
            VaultTheme.Box(screen, 0, 0, 540, 960);
            frame.Insert(0, screen);
        }

        void SetSurface(Color tint, int depth = 0) {
            props.SetFloat("_Finish", depth);
            props.SetFloat("_Sweep", Time.unscaledTime * 1.8f + pan.x);
            props.SetMatrix(Projection, projection);
            props.SetColor(Tint, tint);
        }

        void Layer(string name, float offset, float x = 0, float y = 0, float rotation = 0) {
            var shift = new Vector3(pan.x * offset + x, pan.y * offset + y, 0);
            commands.DrawMesh(models[name], Matrix4x4.TRS(shift, Quaternion.Euler(0,0,rotation),
                Vector3.one), surface, 0, 0, props);
        }

        public void Begin(float aim, float closing = 0) {
            float now = Time.unscaledTime;
            if (openedAt < 0) openedAt = now;
            float open = Mathf.Min(Mathf.Clamp01((now-openedAt)/.85f), 1-Mathf.Clamp01(closing));
            var goal = new Vector2(Mathf.Clamp((aim-270)/156, -1, 1) + .12f*Mathf.Sin(now*.48f),
                .18f*Mathf.Sin(now*.69f));
            pan = Vector2.Lerp(pan, goal, 1 - Mathf.Exp(-6*Time.unscaledDeltaTime));
            RenderVault(open, closing > 0);
        }

        void RenderVault(float open, bool cashout) {
            commands.Clear();
            commands.SetRenderTarget(target);
            commands.ClearRenderTarget(true, true, Color.black);
            SetSurface(Color.white * .55f);
            Layer("Wall", -4);
            Layer("Safe", -11);
            SetSurface(Color.white * .29f);
            Layer("Wheel", -11, 0, -108, -120 * Mathf.SmoothStep(0,1,open));
            SetSurface(Color.white * .58f);
            float travel = 184 * Mathf.SmoothStep(0,1,(open-.09f)/.91f);
            if (open < 1) {
                Layer("Left", 0, -travel);
                Layer("Right", 0, travel);
            }
            Layer("Boxes", -6);
            Layer("Header", -2);
            SetSurface(Color.white * .82f);
            Layer("Tags", -6);
            Layer("Bolts", 5, 0, 12*Mathf.SmoothStep(0,1,open));
            SetSurface(Color.white);
            Layer("Frame", 0);
            if (!cashout) Layer("Emitters", 0, 0, 480-VaultView.LossLine);
            System.Array.Clear(counts, 0, counts.Length);
            DrawWell();
        }

        public void Piece(int tier, Vector2 point, float diameter, float degrees, bool chip,
            int depth, Color tint, bool held = false) {
            float tilt = held ? 21*Mathf.Sin(Time.unscaledTime*2) : pan.x*9 + (point.x-270)*.032f;
            var rotation = Quaternion.Euler(held ? 12 : 5, tilt, -degrees);
            var matrix = Matrix4x4.TRS(new Vector3(point.x-270, 480-point.y, held ? 55 : 0),
                rotation, Vector3.one * diameter);
            // Tinted or chained coins need their own properties, so they are drawn one at a time.
            if (tint == Color.white && (chip || depth == 0) && surface.enableInstancing) {
                int batch = chip ? (tier == 2 ? 6 : 7) : tier;
                if (counts[batch] < batches[batch].Length) { batches[batch][counts[batch]++] = matrix; return; }
            }
            SetSurface(tint, chip ? 0 : depth);
            commands.DrawMesh(chip ? models[tier == 2 ? "Chip2" : "Chip5"] : coins[tier],
                matrix, surface, 0, 0, props);
        }

        public void End() {
            SetSurface(Color.white);
            for (int i = 0; i < batches.Length; i++)
                if (counts[i] > 0)
                    commands.DrawMeshInstanced(models[BatchModels[i]], 0, surface, 0, batches[i], counts[i], props);
            Develop();
            Graphics.ExecuteCommandBuffer(commands);
        }

        public void Dispose() {
            commands.Release();
            foreach (var mesh in models.Values) Object.Destroy(mesh);
            Object.Destroy(surface);
            Object.Destroy(target);
            DisposeFx();
        }
    }
}
