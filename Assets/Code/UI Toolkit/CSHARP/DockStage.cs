using System.Collections.Generic;
using System.IO;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.UIElements;

namespace Suika.UI
{
    // Orthographic Blender stage rendered below the HUD in the same 540 x 960 coordinates.
    internal sealed class DockStage : System.IDisposable
    {
        readonly Dictionary<string, Mesh> models = new();
        readonly Mesh[] coins = new Mesh[6];
        readonly Material surface;
        readonly MaterialPropertyBlock props = new();
        readonly CommandBuffer commands = new() { name = "Pirate Loot 3D" };
        readonly Texture mural = Resources.Load<Texture2D>("PirateCove");
        readonly Texture atlas;
        readonly RenderTexture target;
        readonly Matrix4x4[] gold = new Matrix4x4[256], diamonds = new Matrix4x4[256];
        int goldCount, diamondCount;
        Vector2 pan;
        readonly Matrix4x4 projection = GL.GetGPUProjectionMatrix(
            Matrix4x4.Ortho(-270, 270, -480, 480, 1, 1600), true) *
            Matrix4x4.Translate(new Vector3(0, 0, -800));
        static readonly int SurfaceMap = Shader.PropertyToID("_MainTex");
        static readonly int Tint = Shader.PropertyToID("_DockTint");
        static readonly int IsMural = Shader.PropertyToID("_Mural");
        static readonly int Projection = Shader.PropertyToID("_DockProjection");

        public DockStage(VisualElement frame, Texture atlas) {
            this.atlas = atlas;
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
            surface = new Material(Resources.Load<Shader>("DockSurface")) {
                enableInstancing = SystemInfo.supportsInstancing
            };
            int width = Mathf.Clamp(Screen.width, 540, 1080);
            target = new RenderTexture(width, Mathf.RoundToInt(width * 16f / 9), 24) { name = "Dock stage" };
            target.Create();
            var image = new Image { image = target, pickingMode = PickingMode.Ignore, scaleMode = ScaleMode.StretchToFill };
            VaultTheme.Box(image, 0, 0, 540, 960);
            frame.Insert(0, image);
        }

        void SetSurface(Texture map, Color tint) {
            props.SetMatrix(Projection, projection);
            props.SetTexture(SurfaceMap, map);
            props.SetColor(Tint, tint);
            props.SetFloat(IsMural, map == mural ? 1 : 0);
        }

        void Layer(string name, float offset, float sway = 0) {
            Vector3 shift = new Vector3(pan.x * offset + sway, pan.y * offset, 0);
            commands.DrawMesh(models[name], Matrix4x4.Translate(shift), surface, 0, 0, props);
        }

        public void Begin(float aim) {
            var time = Time.unscaledTime;
            var goal = new Vector2(Mathf.Clamp((aim-270)/156, -1, 1) + .12f*Mathf.Sin(time*.48f),
                .18f*Mathf.Sin(time*.69f));
            pan = Vector2.Lerp(pan, goal, 1 - Mathf.Exp(-6*Time.unscaledDeltaTime));
            commands.Clear();
            commands.SetRenderTarget(target);
            commands.ClearRenderTarget(true, true, Color.black);
            SetSurface(mural, Color.white);
            Layer("Mural", -5);
            SetSurface(Texture2D.whiteTexture, Color.white);
            Layer("Pipes", -10);
            Layer("Chains", -15, 3*Mathf.Sin(time*1.2f));
            Layer("Frame", 0);
            Layer("Cans", -22);
            goldCount = diamondCount = 0;
        }

        public void Piece(int tier, Vector2 point, float diameter, float degrees, bool chip,
            RenderTexture foil, Color tint, bool held = false) {
            float tilt = held ? 21*Mathf.Sin(Time.unscaledTime*2) : pan.x*9 + (point.x-270)*.032f;
            var rotation = Quaternion.Euler(held ? 12 : 5, tilt, -degrees);
            var matrix = Matrix4x4.TRS(new Vector3(point.x-270, 480-point.y, held ? 55 : 0),
                rotation, Vector3.one * diameter);
            if (chip && tint == Color.white && surface.enableInstancing) {
                if (tier == 2 && goldCount < gold.Length) { gold[goldCount++] = matrix; return; }
                if (tier == 5 && diamondCount < diamonds.Length) { diamonds[diamondCount++] = matrix; return; }
            }
            SetSurface(foil ? foil : atlas, tint);
            commands.DrawMesh(chip ? models[tier == 2 ? "Chip2" : "Chip5"] : coins[tier],
                matrix, surface, 0, 0, props);
        }

        public void End() {
            SetSurface(atlas, Color.white);
            if (goldCount > 0) commands.DrawMeshInstanced(models["Chip2"], 0, surface, 0, gold, goldCount, props);
            if (diamondCount > 0) commands.DrawMeshInstanced(models["Chip5"], 0, surface, 0, diamonds, diamondCount, props);
            Graphics.ExecuteCommandBuffer(commands);
        }

        public void Dispose() {
            commands.Release();
            foreach (var mesh in models.Values) Object.Destroy(mesh);
            Object.Destroy(surface);
            Object.Destroy(target);
        }
    }
}
