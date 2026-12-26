using System;
using UnityEngine;
using UnityEngine.UIElements;

namespace Suika.UI
{
    /// <summary>Shared palette and shapes. Ivory is reserved for aiming and red for overflow.</summary>
    internal static class VaultTheme
    {
        public static readonly Color Cream = new Color32(255, 252, 233, 255);
        public static readonly Color Gold = new Color32(255, 209, 0, 255);
        public static readonly Color Slate = new Color32(38, 49, 73, 255);
        public static readonly Color Brown = new Color32(12, 11, 20, 255);
        public static readonly Color Primary = new Color32(255, 207, 8, 255);
        public static readonly Color Ocean = new Color32(20, 44, 60, 255);
        public static readonly Color Berry = new Color32(172, 10, 83, 255);
        public static readonly Color Navy = new Color32(14, 17, 32, 255);
        public static readonly Color Well = new Color32(12, 18, 44, 255);
        public static readonly Color Aim = new Color32(255, 246, 185, 255);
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

        /// <summary>An ink panel with a thick lower lip.</summary>
        public static VisualElement Plate(Color fill, float radius) {
            radius = Mathf.Min(radius, 10);
            var plate = Shape(Brown, radius);
            var rim = Shape(new Color32(0, 222, 228, 255), radius);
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
            bool primary = color == VaultTheme.Primary;
            var ink = VaultTheme.Brown;
            var edge = primary ? VaultTheme.Cream : color == VaultTheme.Berry ?
                (Color)new Color32(255, 64, 142, 255) : (Color)new Color32(10, 223, 231, 255);
            VaultTheme.Round(this, 9);
            s.backgroundColor = primary ? (Color)new Color32(254, 102, 22, 255) : ink;
            face = VaultTheme.Shape(color, 8);
            VaultTheme.Border(face, primary ? 4 : 2, edge);
            Sink(false);
            Add(face);
            var slash = VaultTheme.Shape(edge, 0);
            VaultTheme.Box(slash, 8, 5, primary ? 26 : 12, 3);
            slash.style.rotate = new Rotate(-12);
            face.Add(slash);
            Caption = new Label(title) { pickingMode = PickingMode.Ignore, enableRichText = false };
            VaultTheme.Inset(Caption, 4, 0, 4, 0);
            Caption.style.unityTextAlign = TextAnchor.MiddleCenter;
            Caption.style.whiteSpace = WhiteSpace.Normal;
            Caption.style.fontSize = fontSize;
            Caption.style.color = primary ? ink : VaultTheme.Cream;
            Caption.style.unityFontStyleAndWeight = FontStyle.Bold;
            if (!primary) VaultTheme.Outline(Caption, 1, ink);
            face.Add(Caption);
            void Highlight(bool active) {
                face.style.backgroundColor = active ? VaultTheme.Shade(color, .16f) : color;
                VaultTheme.Border(face, primary ? 4 : 2, active ? Color.white : edge);
            }
            RegisterCallback<PointerEnterEvent>(_ => Highlight(true));
            RegisterCallback<PointerLeaveEvent>(_ => Highlight(false));
            RegisterCallback<FocusInEvent>(_ => Highlight(true));
            RegisterCallback<FocusOutEvent>(_ => Highlight(false));
            // The clickable stops propagation, so listen on the way down.
            RegisterCallback<PointerDownEvent>(_ => Sink(true), TrickleDown.TrickleDown);
            RegisterCallback<PointerUpEvent>(_ => Sink(false), TrickleDown.TrickleDown);
            RegisterCallback<PointerLeaveEvent>(_ => Sink(false));
            RegisterCallback<PointerCaptureOutEvent>(_ => Sink(false));
        }

        void Sink(bool down) => VaultTheme.Inset(face, 0, down ? Lip - 2 : 0, 0, down ? 2 : Lip);
    }

    internal sealed class VaultSky : VisualElement
    {
        public VaultSky() {
            name = "VaultSky";
            pickingMode = PickingMode.Ignore;
            VaultTheme.Inset(this, 0, 0, 0, 0);
            style.backgroundColor = VaultTheme.Navy;
            style.backgroundImage = Resources.Load<Texture2D>("PirateCove");
            style.backgroundSize = new BackgroundSize(BackgroundSizeType.Cover);
            style.backgroundPositionX = new BackgroundPosition(BackgroundPositionKeyword.Center);
            style.backgroundPositionY = new BackgroundPosition(BackgroundPositionKeyword.Center);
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
            new(255, 255), new(767, 255), new(1280, 255),
            new(255, 767), new(767, 767), new(1280, 767)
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
            const float radius = 253;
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
