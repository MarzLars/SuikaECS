using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.UIElements;

namespace Suika.UI
{
    /// <summary>Shared resources for the passes of StreetFx.shader.</summary>
    internal static class StreetFx
    {
        public const int Backdrop = 0, Well = 1, Echo = 2, Print = 3;
        static Mesh quad;

        public static class Id
        {
            public static readonly int FxProjection = Shader.PropertyToID("_FxProjection");
            public static readonly int Canvas = Shader.PropertyToID("_Canvas");
            public static readonly int Beat = Shader.PropertyToID("_Beat");
            public static readonly int Waves = Shader.PropertyToID("_Waves");
            public static readonly int WaveColors = Shader.PropertyToID("_WaveColors");
            public static readonly int Burst = Shader.PropertyToID("_Burst");
            public static readonly int Focus = Shader.PropertyToID("_Focus");
            public static readonly int Clip = Shader.PropertyToID("_Clip");
            public static readonly int Spray = Shader.PropertyToID("_Spray");
            public static readonly int Danger = Shader.PropertyToID("_Danger");
            public static readonly int LossY = Shader.PropertyToID("_LossY");
            public static readonly int Key0 = Shader.PropertyToID("_Key0");
            public static readonly int Key1 = Shader.PropertyToID("_Key1");
            public static readonly int Key2 = Shader.PropertyToID("_Key2");
            public static readonly int Dissolve = Shader.PropertyToID("_Dissolve");
            public static readonly int Stage = Shader.PropertyToID("_Stage");
            public static readonly int Impact = Shader.PropertyToID("_Impact");
            public static readonly int Shock = Shader.PropertyToID("_Shock");
            public static readonly int Lobby = Shader.PropertyToID("_Lobby");
            public static readonly int Mode = Shader.PropertyToID("_Mode");
        }

        public static Mesh Quad {
            get {
                if (quad) return quad;
                quad = new Mesh { name = "Street FX quad", hideFlags = HideFlags.HideAndDontSave };
                quad.vertices = new Vector3[] { new(-.5f, -.5f), new(.5f, -.5f), new(-.5f, .5f), new(.5f, .5f) };
                quad.triangles = new[] { 0, 2, 1, 1, 2, 3 };
                return quad;
            }
        }

        public static Material Material() {
            var shader = Resources.Load<Shader>("StreetFx");
            return shader && shader.isSupported ? new Material(shader) { hideFlags = HideFlags.HideAndDontSave } : null;
        }

        /// <summary>Values that every full-screen pass needs. The canvas height is one.</summary>
        public static void Canvas(MaterialPropertyBlock props, RenderTexture target) {
            props.SetMatrix(StreetFx.Id.FxProjection,
                GL.GetGPUProjectionMatrix(Matrix4x4.Ortho(-.5f, .5f, -.5f, .5f, -1, 1), true));
            props.SetVector(StreetFx.Id.Canvas, new Vector4((float)target.width / target.height, 1f / target.height));
            props.SetFloat(StreetFx.Id.Beat, Time.unscaledTime * 2);
        }

        public static Vector2 FromFrame(Vector2 spot) => new((spot.x - 270) / 960, (480 - spot.y) / 960);
    }

    // Effects that react to the run. Everything decays from the moment of a hit, so an idle board stays clean.
    internal sealed partial class DockStage
    {
        struct Wave { public Vector2 Spot; public float Start, Strength; public Color Ink; }
        struct Ghost { public int Tier; public Vector2 Spot; public float Start, Size; }

        const int WaveCount = 6, GhostCount = 6;
        const float WaveLife = 1.4f, GhostLife = .5f;
        static readonly Color32[] TierInks = {
            new(196, 78, 20, 255), new(96, 122, 160, 255), new(200, 138, 0, 255),
            new(190, 12, 92, 255), new(0, 150, 84, 255), new(0, 168, 190, 255)
        };

        readonly Material fx = StreetFx.Material();
        readonly MaterialPropertyBlock paint = new();
        readonly Wave[] waves = new Wave[WaveCount];
        readonly Ghost[] ghosts = new Ghost[GhostCount];
        readonly Vector4[] waveData = new Vector4[WaveCount], waveInks = new Vector4[WaveCount];
        RenderTexture printed;
        Image screen;
        Wave burst, shock;
        int nextWave, nextGhost;
        float impact, danger, spray;

        /// <summary>Skips distortion and full-screen prints for players who are sensitive to flashing.</summary>
        public bool Calm;
        public bool Danger, Spraying;

        public void Hit(int tier, Vector2 spot, float diameter) {
            float now = Time.unscaledTime;
            waves[nextWave++ % WaveCount] = new Wave {
                Spot = StreetFx.FromFrame(spot), Start = now, Strength = .1f + .055f * tier, Ink = TierInks[tier]
            };
            ghosts[nextGhost++ % GhostCount] = new Ghost { Tier = tier, Spot = spot, Start = now, Size = diameter };
        }

        public void Chain(int length, Vector2 spot) => burst = new Wave {
            Spot = StreetFx.FromFrame(spot), Start = Time.unscaledTime, Strength = Mathf.Min(length, 5)
        };

        public void Slam(float strength, Vector2 spot) {
            impact = Mathf.Max(impact, strength);
            shock = new Wave { Spot = StreetFx.FromFrame(spot), Start = Time.unscaledTime, Strength = strength };
        }

        // A variant compiles on its first draw, which would stall the first merge. Draw each one now,
        // collapsed to a point, into targets shaped like the real ones.
        void WarmUp() {
            commands.Clear();
            commands.SetRenderTarget(target);
            commands.DrawMesh(coins[0], Matrix4x4.zero, surface, 0, 0, props);
            if (surface.enableInstancing)
                commands.DrawMeshInstanced(coins[0], 0, surface, 0, new[] { Matrix4x4.zero }, 1, props);
            var print = RenderTexture.GetTemporary(16, 16, 0);
            if (fx) {
                commands.DrawMesh(StreetFx.Quad, Matrix4x4.zero, fx, 0, StreetFx.Well, paint);
                commands.DrawMesh(coins[0], Matrix4x4.zero, fx, 0, StreetFx.Echo, paint);
                commands.SetRenderTarget(print);
                commands.DrawMesh(StreetFx.Quad, Matrix4x4.zero, fx, 0, StreetFx.Print, paint);
            }
            Graphics.ExecuteCommandBuffer(commands);
            RenderTexture.ReleaseTemporary(print);
        }

        void DrawWell() {
            if (!fx) return;
            float now = Time.unscaledTime, step = Time.unscaledDeltaTime;
            danger = Mathf.MoveTowards(danger, Danger ? 1 : 0, step * 2.5f);
            spray = Mathf.MoveTowards(spray, Spraying ? 1 : 0, step * 2.5f);
            impact *= Mathf.Exp(-3.2f * step);
            bool active = danger > 0 || spray > 0 || now - burst.Start < WaveLife;
            for (int i = 0; i < WaveCount; i++) {
                var wave = waves[i];
                bool alive = wave.Strength > 0 && now - wave.Start < WaveLife;
                active |= alive;
                waveData[i] = new Vector4(wave.Spot.x, wave.Spot.y, now - wave.Start, alive ? wave.Strength : 0);
                waveInks[i] = wave.Ink.linear;
            }
            var clip = new Vector4(-168f / 960, (480 - VaultView.CaseFloor) / 960, 168f / 960, 268f / 960);
            if (active) {
                StreetFx.Canvas(paint, target);
                paint.SetVectorArray(StreetFx.Id.Waves, waveData);
                paint.SetVectorArray(StreetFx.Id.WaveColors, waveInks);
                paint.SetVector(StreetFx.Id.Burst, new Vector4(burst.Spot.x, burst.Spot.y, now - burst.Start,
                    now - burst.Start < WaveLife ? burst.Strength : 0));
                paint.SetVector(StreetFx.Id.Focus, new Vector4(0, -.12f));
                paint.SetVector(StreetFx.Id.Clip, clip);
                paint.SetFloat(StreetFx.Id.Spray, spray);
                paint.SetFloat(StreetFx.Id.Danger, danger);
                paint.SetFloat(StreetFx.Id.LossY, (480 - VaultView.LossLine) / 960);
                paint.SetColor(StreetFx.Id.Key0, new Color32(104, 62, 0, 255));
                paint.SetColor(StreetFx.Id.Key1, new Color32(150, 10, 78, 255));
                paint.SetColor(StreetFx.Id.Key2, new Color32(104, 10, 18, 255));
                commands.DrawMesh(StreetFx.Quad, Matrix4x4.identity, fx, 0, StreetFx.Well, paint);
            }
            DrawGhosts(now, clip);
        }

        void DrawGhosts(float now, Vector4 clip) {
            foreach (var ghost in ghosts) {
                float t = (now - ghost.Start) / GhostLife;
                if (ghost.Size <= 0 || t >= 1) continue;
                float rise = 1 - Mathf.Exp(-9 * t);
                // The largest copy goes first, and a paper cutline sits right behind the coin.
                for (int layer = 3; layer >= 0; layer--) {
                    float zoom = ghost.Size * (1.1f + .2f * layer * rise);
                    var ink = layer switch { 0 => VaultTheme.Cream, 1 => VaultTheme.Hot, 2 => VaultTheme.Spray, _ => VaultTheme.Gold };
                    paint.SetMatrix(Projection, projection);
                    paint.SetColor(Tint, ink);
                    paint.SetVector(StreetFx.Id.Clip, clip);
                    paint.SetVector(StreetFx.Id.Canvas, new Vector4(.5625f, 1f / target.height));
                    paint.SetFloat(StreetFx.Id.Dissolve, Mathf.Clamp01(t * 1.7f - .7f + .12f * layer));
                    commands.DrawMesh(coins[ghost.Tier], Matrix4x4.TRS(
                        new Vector3(ghost.Spot.x - 270, 480 - ghost.Spot.y, 0),
                        Quaternion.Euler(0, 0, (layer - 1) * 7 * rise), Vector3.one * zoom), fx, 0, StreetFx.Echo, paint);
                }
            }
        }

        void Develop() {
            float held = Mathf.Max(impact, spray * .16f);
            bool active = fx && !Calm && held > .02f;
            if (active) {
                // The stage follows the window size, so the print has to as well.
                if (printed && printed.width != target.width) {
                    screen.image = target;
                    Object.Destroy(printed);
                    printed = null;
                }
                if (!printed) {
                    printed = new RenderTexture(target.width, target.height, 0) { name = "Dock print" };
                    printed.Create();
                }
                StreetFx.Canvas(paint, printed);
                paint.SetTexture(StreetFx.Id.Stage, target);
                paint.SetFloat(StreetFx.Id.Impact, held);
                paint.SetVector(StreetFx.Id.Shock, new Vector4(shock.Spot.x, shock.Spot.y, Time.unscaledTime - shock.Start, shock.Strength));
                paint.SetColor(StreetFx.Id.Key0, VaultTheme.Berry);
                commands.SetRenderTarget(printed);
                commands.DrawMesh(StreetFx.Quad, Matrix4x4.identity, fx, 0, StreetFx.Print, paint);
            }
            var shown = active ? printed : target;
            if (screen.image != shown) screen.image = shown;
        }

        void DisposeFx() {
            if (fx) Object.Destroy(fx);
            if (printed) Object.Destroy(printed);
        }
    }
}
