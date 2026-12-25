using System;
using UnityEngine;
using UnityEngine.UIElements;

namespace Suika.UI
{
    /// <summary>Shared palette and shapes. Cyan is reserved for aiming and red for overflow.</summary>
    internal static class VaultTheme
    {
        public static readonly Color Cream = new Color32(255, 243, 214, 255);
        public static readonly Color Gold = new Color32(255, 200, 48, 255);
        public static readonly Color Amber = new Color32(232, 137, 26, 255);
        public static readonly Color Brown = new Color32(92, 42, 20, 255);
        public static readonly Color Green = new Color32(92, 196, 52, 255);
        public static readonly Color Blue = new Color32(58, 110, 214, 255);
        public static readonly Color Violet = new Color32(140, 74, 200, 255);
        public static readonly Color Navy = new Color32(22, 32, 74, 255);
        public static readonly Color Well = new Color32(12, 18, 44, 255);
        public static readonly Color Aim = new Color32(95, 232, 240, 255);
        public static readonly Color Danger = new Color32(240, 62, 52, 255);

        public static Color Shade(Color color, float amount) {
            var target = amount < 0 ? Color.black : Color.white;
            var result = Color.Lerp(color, target, Mathf.Abs(amount));
            result.a = color.a;
            return result;
        }

        public static void Box(VisualElement element, float x, float y, float w, float h) {
            element.style.position = Position.Absolute;
            element.style.left = x;
            element.style.top = y;
            element.style.width = w;
            element.style.height = h;
        }

        public static void Inset(VisualElement element, float left, float top, float right, float bottom) {
            element.style.position = Position.Absolute;
            element.style.left = left;
            element.style.top = top;
            element.style.right = right;
            element.style.bottom = bottom;
        }

        public static void Round(VisualElement element, float radius) {
            var style = element.style;
            style.borderTopLeftRadius = style.borderTopRightRadius =
                style.borderBottomLeftRadius = style.borderBottomRightRadius = radius;
        }

        public static void Border(VisualElement element, float width, Color color) {
            var style = element.style;
            style.borderTopWidth = style.borderBottomWidth =
                style.borderLeftWidth = style.borderRightWidth = width;
            style.borderTopColor = style.borderBottomColor =
                style.borderLeftColor = style.borderRightColor = color;
        }

        public static VisualElement Shape(Color color, float radius) {
            var element = new VisualElement { pickingMode = PickingMode.Ignore };
            element.style.backgroundColor = color;
            Round(element, radius);
            return element;
        }

        public static void Outline(TextElement text, float width, Color color) {
            text.style.unityTextOutlineWidth = width;
            text.style.unityTextOutlineColor = color;
            text.style.textShadow = new TextShadow {
                offset = new Vector2(0, width * 2f), blurRadius = 0, color = color
            };
        }

        /// <summary>A gold-rimmed card with a thick lower lip.</summary>
        public static VisualElement Plate(Color fill, float radius) {
            var plate = Shape(Brown, radius);
            var rim = Shape(Gold, radius);
            Inset(rim, 0, 0, 0, 6);
            var face = Shape(fill, Mathf.Max(0, radius - 5));
            Inset(face, 5, 5, 5, 11);
            plate.Add(rim);
            plate.Add(face);
            return plate;
        }

        public static float Overshoot(float t) {
            t = Mathf.Clamp01(t) - 1;
            return 1 + 2.7f * t * t * t + 1.7f * t * t;
        }
    }

    /// <summary>A chunky button whose face sinks into its lip while pressed.</summary>
    internal sealed class VaultButton : Button
    {
        const float Lip = 8;
        readonly VisualElement face;
        public Label Caption { get; }

        public VaultButton(Action action, string title, Color color, float fontSize = 24) : base(action) {
            text = "";
            var s = style;
            s.marginLeft = s.marginRight = s.marginTop = s.marginBottom = 0;
            s.paddingLeft = s.paddingRight = s.paddingTop = s.paddingBottom = 0;
            VaultTheme.Border(this, 0, Color.clear);
            VaultTheme.Round(this, 20);
            s.backgroundColor = VaultTheme.Shade(color, -0.5f);
            face = VaultTheme.Shape(color, 20);
            VaultTheme.Border(face, 3, VaultTheme.Shade(color, 0.35f));
            Sink(false);
            Add(face);
            var gloss = VaultTheme.Shape(new Color(1, 1, 1, 0.2f), 12);
            VaultTheme.Inset(gloss, 7, 4, 7, 0);
            gloss.style.bottom = StyleKeyword.Auto;
            gloss.style.height = Length.Percent(36);
            face.Add(gloss);
            Caption = new Label(title) { pickingMode = PickingMode.Ignore, enableRichText = false };
            VaultTheme.Inset(Caption, 4, 0, 4, 0);
            Caption.style.unityTextAlign = TextAnchor.MiddleCenter;
            Caption.style.whiteSpace = WhiteSpace.Normal;
            Caption.style.fontSize = fontSize;
            Caption.style.color = Color.white;
            VaultTheme.Outline(Caption, 1.5f, VaultTheme.Shade(color, -0.65f));
            face.Add(Caption);
            // The clickable stops propagation, so listen on the way down.
            RegisterCallback<PointerDownEvent>(_ => Sink(true), TrickleDown.TrickleDown);
            RegisterCallback<PointerUpEvent>(_ => Sink(false), TrickleDown.TrickleDown);
            RegisterCallback<PointerLeaveEvent>(_ => Sink(false));
            RegisterCallback<PointerCaptureOutEvent>(_ => Sink(false));
        }

        void Sink(bool down) => VaultTheme.Inset(face, 0, down ? Lip - 2 : 0, 0, down ? 2 : Lip);
    }

    /// <summary>Evening gradient with slowly turning light rays.</summary>
    internal sealed class VaultSky : VisualElement
    {
        const float Reach = 2600;
        const int RayCount = 16;
        static readonly Color32 Top = new(38, 24, 104, 255);
        static readonly Color32 Middle = new(122, 48, 158, 255);
        static readonly Color32 Bottom = new(240, 130, 52, 255);
        readonly VisualElement rays = new() { pickingMode = PickingMode.Ignore };

        public VaultSky() {
            name = "VaultSky";
            pickingMode = PickingMode.Ignore;
            VaultTheme.Inset(this, 0, 0, 0, 0);
            style.overflow = Overflow.Hidden;
            generateVisualContent += DrawGradient;
            rays.style.position = Position.Absolute;
            rays.style.left = Length.Percent(50);
            rays.style.top = Length.Percent(24);
            rays.style.width = rays.style.height = 0;
            rays.usageHints = UsageHints.DynamicTransform;
            rays.generateVisualContent += DrawRays;
            Add(rays);
            schedule.Execute(() => rays.style.rotate = new Rotate(Time.unscaledTime * 4 % 360)).Every(33);
        }

        void DrawGradient(MeshGenerationContext context) {
            var area = contentRect;
            if (area.width <= 0 || area.height <= 0) return;
            var mesh = context.Allocate(6, 12);
            var colors = new[] { Top, Middle, Bottom };
            var stops = new[] { 0f, 0.55f, 1f };
            for (int i = 0; i < 3; i++) {
                float y = area.yMin + area.height * stops[i];
                mesh.SetNextVertex(new Vertex { position = new Vector3(area.xMin, y, Vertex.nearZ), tint = colors[i] });
                mesh.SetNextVertex(new Vertex { position = new Vector3(area.xMax, y, Vertex.nearZ), tint = colors[i] });
            }
            for (ushort row = 0; row < 4; row += 2) {
                mesh.SetNextIndex(row);
                mesh.SetNextIndex((ushort)(row + 1));
                mesh.SetNextIndex((ushort)(row + 3));
                mesh.SetNextIndex(row);
                mesh.SetNextIndex((ushort)(row + 3));
                mesh.SetNextIndex((ushort)(row + 2));
            }
        }

        static void DrawRays(MeshGenerationContext context) {
            var mesh = context.Allocate(RayCount * 3, RayCount * 3);
            var core = new Color32(214, 130, 255, 62);
            var edge = new Color32(255, 170, 120, 0);
            float step = Mathf.PI * 2 / RayCount;
            for (int i = 0; i < RayCount; i++) {
                float from = i * step, to = from + step * 0.5f;
                mesh.SetNextVertex(new Vertex { position = new Vector3(0, 0, Vertex.nearZ), tint = core });
                mesh.SetNextVertex(new Vertex {
                    position = new Vector3(Mathf.Cos(from) * Reach, Mathf.Sin(from) * Reach, Vertex.nearZ), tint = edge
                });
                mesh.SetNextVertex(new Vertex {
                    position = new Vector3(Mathf.Cos(to) * Reach, Mathf.Sin(to) * Reach, Vertex.nearZ), tint = edge
                });
                for (int corner = 0; corner < 3; corner++) mesh.SetNextIndex((ushort)(i * 3 + corner));
            }
        }
    }

    /// <summary>A bobbing row of all six coins for the boot and login screens.</summary>
    internal sealed class VaultCoins : VisualElement
    {
        const float Size = 118, Step = 122;

        public VaultCoins() {
            pickingMode = PickingMode.Ignore;
            style.width = Step * 6;
            style.height = Size + 40;
            var atlas = Resources.Load<Texture2D>("VaultTokens");
            var coins = new VaultToken[6];
            for (int i = 0; i < coins.Length; i++) {
                coins[i] = new VaultToken(atlas);
                coins[i].Face(i, Size);
                Add(coins[i]);
            }
            schedule.Execute(() => {
                for (int i = 0; i < coins.Length; i++) {
                    float phase = Time.unscaledTime * 2.4f + i * 0.8f;
                    coins[i].Place(Step * (i + 0.5f), Size / 2 + 20 + Mathf.Sin(phase) * 14, Mathf.Sin(phase * 0.7f) * 7);
                }
            }).Every(16);
        }
    }

    /// <summary>One coin face from the shared atlas. Moves by transform so layout stays untouched.</summary>
    internal sealed class VaultToken : VisualElement
    {
        static readonly Vector2[] Centers = {
            new(262, 249), new(766, 249), new(1272, 249),
            new(260, 758), new(764, 758), new(1271, 758)
        };
        int tier = -1;
        float size = -1;

        public VaultToken(Texture2D atlas) {
            pickingMode = PickingMode.Ignore;
            usageHints = UsageHints.DynamicTransform;
            style.position = Position.Absolute;
            style.left = style.top = 0;
            style.backgroundImage = atlas;
            style.backgroundRepeat = new BackgroundRepeat(Repeat.NoRepeat, Repeat.NoRepeat);
        }

        public void Face(int nextTier, float nextSize) {
            if (tier == nextTier && Mathf.Approximately(size, nextSize)) return;
            tier = nextTier;
            size = nextSize;
            float radius = tier < 3 ? 231 : 239;
            float zoom = size / (radius * 2);
            style.width = style.height = size;
            VaultTheme.Round(this, size / 2);
            style.backgroundSize = new BackgroundSize(1536 * zoom, 1024 * zoom);
            style.backgroundPositionX = new BackgroundPosition(BackgroundPositionKeyword.Left, (radius - Centers[tier].x) * zoom);
            style.backgroundPositionY = new BackgroundPosition(BackgroundPositionKeyword.Top, (radius - Centers[tier].y) * zoom);
        }

        public void Place(float x, float y, float degrees = 0, float zoom = 1) {
            style.translate = new Translate(x - size / 2, y - size / 2);
            style.rotate = new Rotate(degrees);
            style.scale = new Scale(new Vector3(zoom, zoom, 1));
        }
    }
}
