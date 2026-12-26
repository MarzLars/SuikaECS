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
        float vaultBrightness = 1;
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
        static readonly int Finish = Shader.PropertyToID("_Finish");
        static readonly int Sweep = Shader.PropertyToID("_Sweep");

        public DockStage(VisualElement frame) {
            var data = Resources.Load<TextAsset>("Dock");
            using var reader = new BinaryReader(new MemoryStream(data.bytes));
            int count = reader.ReadInt32();
            for (int i = 0; i < count; i++) {
                string name = reader.ReadString();
                int vertices = reader.ReadInt32(), indices = reader.ReadInt32();
                var mesh = new Mesh { name = name };
                mesh.SetVertexBufferParams(vertices,
                    new VertexAttributeDescriptor(VertexAttribute.Position),
                    new VertexAttributeDescriptor(VertexAttribute.Normal, VertexAttributeFormat.SNorm8, 4),
                    new VertexAttributeDescriptor(VertexAttribute.Color, VertexAttributeFormat.UNorm8, 4));
                var bytes = Pack(reader.ReadBytes(vertices * SourceStride), vertices);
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
            target = new RenderTexture(16, 16, 24, RenderTextureFormat.ARGB32) {
                name = "Vault stage", filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp
            };
            Resize();
            WarmUp();
            screen = new Image { image = target, pickingMode = PickingMode.Ignore, scaleMode = ScaleMode.StretchToFill };
            VaultTheme.Box(screen, 0, 0, 540, 960);
            frame.Insert(0, screen);
        }

        // ArtSource/dock.py writes position, split normal, packed color and UV. Nothing samples a
        // texture, so drop the UV and keep a byte per normal axis: 36 bytes a vertex become 20.
        const int SourceStride = 36, PackedStride = 20;

        static byte[] Pack(byte[] source, int vertices) {
            var packed = new byte[vertices * PackedStride];
            for (int v = 0; v < vertices; v++) {
                int from = v * SourceStride, to = v * PackedStride;
                System.Buffer.BlockCopy(source, from, packed, to, 12);
                for (int axis = 0; axis < 3; axis++)
                    packed[to + 12 + axis] = (byte)(sbyte)Mathf.RoundToInt(
                        Mathf.Clamp(System.BitConverter.ToSingle(source, from + 12 + axis * 4), -1, 1) * 127);
                System.Buffer.BlockCopy(source, from + 24, packed, to + 16, 4);
            }
            return packed;
        }

        // The UI fits a 9:16 frame into the safe area. Size the 3D pass in physical pixels.
        void Resize() {
            Rect safe = Screen.safeArea;
            float pixels = Mathf.Min(safe.width, safe.height * 9f / 16);
            bool mobile = Application.isMobilePlatform;
            int width = Mathf.Clamp(Mathf.CeilToInt(pixels * (mobile ? 1f : 1.25f) / 36) * 36,
                540, mobile ? 1080 : 1800);
            if (target.width != width || !target.IsCreated()) Allocate(width);
        }

        void Allocate(int width) {
            var desc = new RenderTextureDescriptor(width, width * 16 / 9, RenderTextureFormat.ARGB32, 24) {
                msaaSamples = Application.isMobilePlatform ? 2 : 4, sRGB = QualitySettings.activeColorSpace == ColorSpace.Linear
            };
            desc.msaaSamples = Mathf.Max(1, SystemInfo.GetRenderTextureSupportedMSAASampleCount(desc));
            target.Release();
            target.descriptor = desc;
            target.Create();
        }

        void SetSurface(Color tint, int depth = 0) {
            props.SetFloat(Finish, depth);
            props.SetFloat(Sweep, Time.unscaledTime * 1.8f + pan.x);
            props.SetMatrix(Projection, projection);
            props.SetColor(Tint, tint);
        }

        void Layer(string name, float offset, float x = 0, float y = 0, float rotation = 0) {
            var shift = new Vector3(pan.x * offset + x, pan.y * offset + y, 0);
            commands.DrawMesh(models[name], Matrix4x4.TRS(shift, Quaternion.Euler(0,0,rotation),
                Vector3.one), surface, 0, 0, props);
        }

        public void Begin(float aim, float closing = 0) {
            Resize();
            float now = Time.unscaledTime;
            if (openedAt < 0) openedAt = now;
            float open = Mathf.Min(Mathf.Clamp01((now-openedAt)/.85f), 1-Mathf.Clamp01(closing));
            var goal = new Vector2(Mathf.Clamp((aim-270)/156, -1, 1) + .12f*Mathf.Sin(now*.48f),
                .18f*Mathf.Sin(now*.69f));
            pan = Vector2.Lerp(pan, goal, 1 - Mathf.Exp(-6*Time.unscaledDeltaTime));
            vaultBrightness = Mathf.Lerp(1, .25f, closing);
            RenderVault(open, closing > 0);
        }

        void RenderVault(float open, bool cashout) {
            commands.Clear();
            commands.SetRenderTarget(target);
            commands.ClearRenderTarget(true, true, Color.black);
            // Opaque layers go nearest first, so depth testing skips the pixels they hide.
            SetSurface(Color.white * vaultBrightness);
            if (!cashout) Layer("Emitters", 0, 0, 480-VaultView.LossLine);
            Layer("Frame", 0);
            SetSurface(Color.white * vaultBrightness * .82f);
            Layer("Bolts", 5, 0, 12*Mathf.SmoothStep(0,1,open));
            Layer("Tags", -6);
            SetSurface(Color.white * vaultBrightness * .58f);
            Layer("Header", -2);
            Layer("Boxes", -6);
            float travel = 184 * Mathf.SmoothStep(0,1,(open-.09f)/.91f);
            if (open < 1) {
                Layer("Right", 0, travel);
                Layer("Left", 0, -travel);
            }
            SetSurface(Color.white * vaultBrightness * .29f);
            Layer("Wheel", -11, 0, -108, -120 * Mathf.SmoothStep(0,1,open));
            SetSurface(Color.white * vaultBrightness * .55f);
            Layer("Safe", -11);
            Layer("Wall", -4);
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

        // Cash sits in front of the board. Keep its depth within the orthographic
        // clip range even when all 36 bundles are visible.
        public void CashBundle(int index, int count, Vector2 origin, float t) {
            int columns = count <= 10 ? 1 : count <= 22 ? 2 : 3;
            int column = index % columns, row = index / columns;
            float lane = column - (columns - 1) * .5f;
            float side = index % 2 == 0 ? -1 : 1;
            float arc = Mathf.Sin(t * Mathf.PI);
            float width = columns == 1 ? 252 : columns == 2 ? 184 : 147;
            float stackX = 270 + lane * width * .97f + 5 * Mathf.Sin(index * 4);
            float stackY = 585 - row * 19 + Mathf.Abs(lane) * 13;
            float x = Mathf.Lerp(origin.x, stackX, t) + side * 60 * arc;
            float y = Mathf.Lerp(origin.y, stackY, t) - Mathf.Min(240, origin.y * .64f) * arc;
            float size = width * Mathf.SmoothStep(.14f, 1, t * 1.45f);
            var rotation = Quaternion.Euler(-33 + arc * 45 * Mathf.Cos(t * 6),
                -12 + lane * 12 + side * 50 * arc, side * (3 + 32 * arc * Mathf.Cos(t * 5)));
            var position = new Vector3(x - 270, 480 - y, 210 + index * 13);
            SetSurface(Color.white);
            commands.DrawMesh(models["Cash"], Matrix4x4.TRS(position, rotation, Vector3.one * size),
                surface, 0, 0, props);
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
