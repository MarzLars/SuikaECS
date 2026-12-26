using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;
using static Suika.UI.VaultTheme;

namespace Suika.UI
{
    /// <summary>Hand-cut shapes drawn as vectors, so they stay crisp at any size.</summary>
    internal static class StreetInk
    {
        /// <summary>Repeatable jitter. Panels must not change shape when they repaint.</summary>
        public static float Jitter(int index) {
            float x = Mathf.Sin(index * 127.1f + 11.7f) * 43758.547f;
            return x - Mathf.Floor(x);
        }

        /// <summary>A rectangle with snipped corners, clockwise from the top left.</summary>
        public static void Cut(Painter2D pen, Rect r, float tl, float tr, float br, float bl) {
            pen.BeginPath();
            pen.MoveTo(new Vector2(r.xMin + tl, r.yMin));
            pen.LineTo(new Vector2(r.xMax - tr, r.yMin));
            pen.LineTo(new Vector2(r.xMax, r.yMin + tr));
            pen.LineTo(new Vector2(r.xMax, r.yMax - br));
            pen.LineTo(new Vector2(r.xMax - br, r.yMax));
            pen.LineTo(new Vector2(r.xMin + bl, r.yMax));
            pen.LineTo(new Vector2(r.xMin, r.yMax - bl));
            pen.LineTo(new Vector2(r.xMin, r.yMin + tl));
            pen.ClosePath();
        }

        public static void Polygon(Painter2D pen, params Vector2[] points) {
            pen.BeginPath();
            pen.MoveTo(points[0]);
            for (int i = 1; i < points.Length; i++) pen.LineTo(points[i]);
            pen.ClosePath();
        }

        /// <summary>A halftone gradient that grows toward the right edge of the area.</summary>
        public static void Halftone(Painter2D pen, Rect area, float pitch, float strength, Color color) {
            if (strength <= 0.01f) return;
            pen.fillColor = color;
            pen.BeginPath();
            int row = 0;
            for (float y = area.yMin + pitch * .5f; y < area.yMax; y += pitch * .5f, row++) {
                for (float x = area.xMax - pitch * (row % 2 == 0 ? .5f : 1); x > area.xMin; x -= pitch) {
                    float ramp = (x - area.xMin) / area.width;
                    float radius = pitch * .42f * Mathf.Clamp01(ramp * 1.5f - 1.5f + strength * 1.35f);
                    if (radius < .5f) break;
                    pen.MoveTo(new Vector2(x + radius, y));
                    pen.Arc(new Vector2(x, y), radius, 0, 360);
                    pen.ClosePath();
                }
            }
            pen.Fill();
        }

        /// <summary>One line of a banknote rosette.</summary>
        public static void Rosette(Painter2D pen, Vector2 center, float radius, int petals, float depth, float phase) {
            pen.BeginPath();
            const int steps = 144;
            for (int i = 0; i <= steps; i++) {
                float a = i * Mathf.PI * 2 / steps;
                float r = radius * (1 - depth + depth * Mathf.Cos(a * petals + phase));
                var point = center + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * r;
                if (i == 0) pen.MoveTo(point); else pen.LineTo(point);
            }
            pen.Stroke();
        }
    }

    /// <summary>Bill: engraved page card. Sticker: die-cut readout. Brush: a swipe of paint behind a title.</summary>
    internal sealed class StreetPanel : VisualElement
    {
        public enum Style { Bill, Sticker, Brush }

        readonly Style look;
        readonly Color fill, edge;
        readonly float unit;

        public StreetPanel(Style look, Color fill, Color edge, float unit = 1) {
            this.look = look;
            this.fill = fill;
            this.edge = edge;
            this.unit = unit;
            pickingMode = PickingMode.Ignore;
            generateVisualContent += Draw;
        }

        /// <summary>Replaces the plain borders of UXML cards with bill panels. These screens use 1080 pixels.</summary>
        public static void Dress(VisualElement root) => root.Query(className: "card").ForEach(card => {
            Border(card, 0, Color.clear);
            card.style.backgroundColor = Color.clear;
            var bill = new StreetPanel(Style.Bill, Navy, Teal, 2);
            Inset(bill, 0, 0, 0, 0);
            card.Insert(0, bill);
        });

        void Draw(MeshGenerationContext context) {
            var area = new Rect(0, 0, layout.width, layout.height);
            if (!(area.width > 8 && area.height > 8)) return;
            var pen = context.painter2D;
            switch (look) {
                case Style.Bill: Bill(pen, area); break;
                case Style.Sticker: Sticker(pen, area); break;
                default: Brush(pen, area); break;
            }
        }

        static Rect Shrink(Rect r, float by) => new(r.x + by, r.y + by, r.width - by * 2, r.height - by * 2);
        static Rect Shift(Rect r, float x, float y) => new(r.x + x, r.y + y, r.width, r.height);

        void Bill(Painter2D pen, Rect r) {
            float u = unit, cut = 26 * u;
            // Paint runs out from under the card.
            pen.strokeColor = pen.fillColor = Hot;
            pen.lineCap = LineCap.Round;
            for (int i = 0; i < 7; i++) {
                float x = r.xMin + (40 + i * 13 + (i > 3 ? r.width / u - 170 : 0)) * u;
                pen.lineWidth = (4 + 4 * StreetInk.Jitter(i)) * u;
                pen.BeginPath();
                pen.MoveTo(new Vector2(x, r.yMax - 8 * u));
                pen.LineTo(new Vector2(x, r.yMax + (10 + 24 * StreetInk.Jitter(i + 20)) * u));
                pen.Stroke();
            }
            StreetInk.Cut(pen, Shift(r, 6 * u, 8 * u), cut, 6 * u, cut, 6 * u);
            pen.Fill();
            pen.fillColor = Brown;
            StreetInk.Cut(pen, r, cut, 6 * u, cut, 6 * u);
            pen.Fill();
            pen.fillColor = fill;
            StreetInk.Cut(pen, Shrink(r, 5 * u), cut - 2 * u, 4 * u, cut - 2 * u, 4 * u);
            pen.Fill();

            // Banknote engraving. It stays faint enough to read text on it.
            var faint = edge;
            pen.lineWidth = 1.1f * u;
            faint.a = .07f;
            pen.strokeColor = faint;
            float reach = Mathf.Min(r.width, r.height) * .4f;
            for (int i = 0; i < 7; i++)
                StreetInk.Rosette(pen, r.center, reach * (1 - i * .1f), 12, .16f, i * .55f);
            faint.a = .5f;
            pen.strokeColor = faint;
            var border = Shrink(r, 15 * u);
            for (int strand = 0; strand < 2; strand++) {
                float phase = strand * Mathf.PI;
                Wave(pen, new Vector2(border.xMin + 24 * u, border.yMax), Vector2.right, border.width - 48 * u, phase);
                Wave(pen, new Vector2(border.xMin, border.yMin + 24 * u), Vector2.up, border.height - 48 * u, phase);
                Wave(pen, new Vector2(border.xMax, border.yMin + 24 * u), Vector2.up, border.height - 48 * u, phase);
            }
            pen.lineWidth = 3 * u;
            pen.strokeColor = edge;
            StreetInk.Cut(pen, Shrink(r, 6 * u), cut - 2 * u, 4 * u, cut - 2 * u, 4 * u);
            pen.Stroke();
            // Marker brackets on the two square corners.
            pen.strokeColor = Gold;
            pen.lineWidth = 6 * u;
            pen.BeginPath();
            pen.MoveTo(new Vector2(r.xMax - 46 * u, r.yMin + 3 * u));
            pen.LineTo(new Vector2(r.xMax - 3 * u, r.yMin + 3 * u));
            pen.LineTo(new Vector2(r.xMax - 3 * u, r.yMin + 46 * u));
            pen.MoveTo(new Vector2(r.xMin + 3 * u, r.yMax - 46 * u));
            pen.LineTo(new Vector2(r.xMin + 3 * u, r.yMax - 3 * u));
            pen.LineTo(new Vector2(r.xMin + 46 * u, r.yMax - 3 * u));
            pen.Stroke();
        }

        void Wave(Painter2D pen, Vector2 from, Vector2 along, float length, float phase) {
            var side = new Vector2(-along.y, along.x);
            int steps = Mathf.Clamp(Mathf.CeilToInt(length / (4 * unit)), 2, 400);
            float turns = Mathf.Round(length / (26 * unit));
            pen.BeginPath();
            for (int i = 0; i <= steps; i++) {
                float t = (float)i / steps;
                var point = from + along * (length * t) +
                    side * (Mathf.Sin(t * turns * Mathf.PI * 2 + phase) * 4 * unit);
                if (i == 0) pen.MoveTo(point); else pen.LineTo(point);
            }
            pen.Stroke();
        }

        void Sticker(Painter2D pen, Rect r) {
            float slant = Mathf.Min(12, r.height * .22f) * unit;
            void Slab(float grow, float drop) => StreetInk.Polygon(pen,
                new Vector2(r.xMin + slant - grow, r.yMin - grow + drop), new Vector2(r.xMax + grow, r.yMin + 3 - grow + drop),
                new Vector2(r.xMax - slant + grow, r.yMax + grow + drop), new Vector2(r.xMin - grow, r.yMax - 3 + grow + drop));
            pen.fillColor = Brown;
            Slab(3, 5);
            pen.Fill();
            pen.fillColor = edge;
            Slab(0, 0);
            pen.Fill();
            pen.fillColor = fill;
            Slab(-4, 0);
            pen.Fill();
        }

        void Brush(Painter2D pen, Rect r) {
            // Two passes of a wide marker with bristles at both ends.
            void Swipe(Color color, float drop, int seed) {
                const int bristles = 9;
                var points = new List<Vector2>();
                points.Add(new Vector2(r.xMin + 8, r.yMin + 5 + drop));
                points.Add(new Vector2(r.xMax - 6, r.yMin + drop));
                for (int i = 0; i <= bristles; i++)
                    points.Add(new Vector2(r.xMax + (i % 2 == 0 ? 3 + 17 * StreetInk.Jitter(seed + i) : -9 * StreetInk.Jitter(seed + i)),
                        Mathf.Lerp(r.yMin + 3, r.yMax - 5, (float)i / bristles) + drop));
                points.Add(new Vector2(r.xMax - 10, r.yMax - 4 + drop));
                points.Add(new Vector2(r.xMin + 4, r.yMax + drop));
                for (int i = bristles; i >= 0; i--)
                    points.Add(new Vector2(r.xMin - (i % 2 == 0 ? 3 + 17 * StreetInk.Jitter(seed + 30 + i) : -9 * StreetInk.Jitter(seed + 30 + i)),
                        Mathf.Lerp(r.yMin + 6, r.yMax - 3, (float)i / bristles) + drop));
                pen.fillColor = color;
                StreetInk.Polygon(pen, points.ToArray());
                pen.Fill();
            }
            Swipe(Brown, 7, 3);
            Swipe(edge, 3, 8);
            Swipe(fill, 0, 3);
            pen.strokeColor = Shade(fill, -.28f);
            pen.lineCap = LineCap.Round;
            for (int i = 0; i < 6; i++) {
                float y = Mathf.Lerp(r.yMin + 9, r.yMax - 9, StreetInk.Jitter(i + 60));
                float x = r.xMin + r.width * .75f * StreetInk.Jitter(i + 70);
                pen.lineWidth = 1 + 2 * StreetInk.Jitter(i + 80);
                pen.BeginPath();
                pen.MoveTo(new Vector2(x, y));
                pen.LineTo(new Vector2(Mathf.Min(r.xMax, x + 60 + 110 * StreetInk.Jitter(i + 90)), y - 1));
                pen.Stroke();
            }
        }
    }

    /// <summary>A sticker button. Hover floods it with halftone, and a press squashes it into its lip.</summary>
    internal sealed class VaultButton : Button
    {
        const float Lip = 8;
        readonly VisualElement face;
        readonly Color color, edge, lip;
        readonly bool primary;
        IVisualElementScheduledItem motion;
        float flood, squash, shakeUntil;
        bool hot, down;
        public Label Caption { get; }

        public VaultButton(Action action, string title, Color color, float fontSize = 24) : base(action) {
            this.color = color;
            text = "";
            var s = style;
            s.marginLeft = s.marginRight = s.marginTop = s.marginBottom = 0;
            s.paddingLeft = s.paddingRight = s.paddingTop = s.paddingBottom = 0;
            s.backgroundColor = Color.clear;
            Border(this, 0, Color.clear);
            primary = color == Primary;
            edge = primary ? Cream : color == Berry ? Hot : Teal;
            lip = primary ? new Color32(226, 84, 10, 255) : Shade(color, -.62f);
            face = new VisualElement { pickingMode = PickingMode.Ignore };
            generateVisualContent += DrawLip;
            face.generateVisualContent += DrawFace;
            Sink(false);
            Add(face);
            Caption = new Label(title) { pickingMode = PickingMode.Ignore, enableRichText = false };
            Inset(Caption, 4, 0, 4, 0);
            Marker(Caption);
            Caption.style.unityTextAlign = TextAnchor.MiddleCenter;
            Caption.style.whiteSpace = WhiteSpace.Normal;
            Access.Size(Caption, fontSize);
            Caption.style.color = primary ? Brown : Cream;
            if (!primary) Outline(Caption, 1, Brown);
            face.Add(Caption);
            RegisterCallback<PointerEnterEvent>(_ => Heat(true));
            RegisterCallback<PointerLeaveEvent>(_ => { Heat(false); Sink(false); });
            RegisterCallback<FocusInEvent>(_ => Heat(true));
            RegisterCallback<FocusOutEvent>(_ => Heat(false));
            // The clickable stops propagation, so listen on the way down.
            RegisterCallback<PointerDownEvent>(_ => { if (enabledInHierarchy) { Sink(true); squash = Access.Motion ? 1 : 0; Haptics.Light(); Wake(); } }, TrickleDown.TrickleDown);
            RegisterCallback<PointerUpEvent>(_ => Sink(false), TrickleDown.TrickleDown);
            RegisterCallback<PointerCaptureOutEvent>(_ => Sink(false));
        }

        /// <summary>Shakes its head. For a purchase the player can't afford.</summary>
        public void Deny(string reason) {
            Caption.text = reason;
            Caption.style.color = Danger;
            shakeUntil = Access.Motion ? Time.unscaledTime + .38f : 0;
            Haptics.Medium();
            Wake();
        }

        void Heat(bool active) {
            hot = active;
            Wake();
        }

        void Sink(bool pressed) {
            down = pressed;
            Inset(face, 0, down ? Lip - 2 : 0, 0, down ? 2 : Lip);
        }

        // Runs only while something moves, so a page of idle buttons costs nothing.
        void Wake() {
            if (motion == null) motion = schedule.Execute(Animate).Every(16);
            else motion.Resume();
        }

        void Animate() {
            float step = Mathf.Min(Time.unscaledDeltaTime, .05f), goal = hot && enabledInHierarchy ? 1 : 0;
            float before = flood;
            flood = Mathf.MoveTowards(flood, goal, step * 7);
            squash = Mathf.MoveTowards(squash, 0, step * 4.5f);
            float bounce = Mathf.Sin(squash * Mathf.PI * 2) * .045f * squash;
            face.style.scale = new Scale(new Vector3(1 + bounce, 1 - bounce * 1.6f, 1));
            float left = shakeUntil - Time.unscaledTime;
            face.style.translate = new Translate(left > 0 ? Mathf.Sin(left * 60) * 26 * left : 0, 0);
            if (!Mathf.Approximately(before, flood)) face.MarkDirtyRepaint();
            if (Mathf.Approximately(flood, goal) && squash <= 0 && left <= 0) motion.Pause();
        }

        static float Snip(Rect r) => Mathf.Clamp(r.height * .24f, 8, 20);

        void DrawLip(MeshGenerationContext context) {
            var r = new Rect(0, 0, layout.width, layout.height);
            if (!(r.width > 8 && r.height > Lip * 2)) return;
            var pen = context.painter2D;
            float cut = Snip(r);
            pen.fillColor = Brown;
            StreetInk.Cut(pen, new Rect(-2, Lip - 4, r.width + 4, r.height - Lip + 7), cut, 5, cut, 5);
            pen.Fill();
            pen.fillColor = lip;
            StreetInk.Cut(pen, new Rect(0, Lip, r.width, r.height - Lip), cut, 4, cut, 4);
            pen.Fill();
        }

        void DrawFace(MeshGenerationContext context) {
            var r = new Rect(0, 0, face.layout.width, face.layout.height);
            if (!(r.width > 8 && r.height > 8)) return;
            var pen = context.painter2D;
            float cut = Snip(r), line = primary ? 4 : 2.5f;
            pen.fillColor = Color.Lerp(color, Shade(color, .14f), flood);
            StreetInk.Cut(pen, r, cut, 4, cut, 4);
            pen.Fill();
            var dots = primary ? new Color32(255, 158, 0, 255) : (Color32)Shade(color, .24f);
            StreetInk.Halftone(pen, new Rect(r.width * .3f, line, r.width * .7f - cut, r.height - line * 2), 9,
                .42f + .5f * flood, dots);
            // A slanted shine along the top left, like the logo lettering.
            pen.fillColor = primary ? new Color(1, 1, .86f, .75f) : new Color(edge.r, edge.g, edge.b, .8f);
            float shine = Mathf.Min(r.width * .22f, 64);
            StreetInk.Polygon(pen, new Vector2(cut + 5, 7), new Vector2(cut + shine, 7), new Vector2(cut + shine - 7, 10.5f), new Vector2(cut + 1, 10.5f));
            pen.Fill();
            pen.strokeColor = Color.Lerp(edge, Color.white, flood);
            pen.lineWidth = line;
            pen.lineJoin = LineJoin.Miter;
            StreetInk.Cut(pen, new Rect(line / 2, line / 2, r.width - line, r.height - line), cut, 3, cut, 3);
            pen.Stroke();
        }
    }

    /// <summary>A strip of tape with words running along it.</summary>
    internal sealed class StreetTape : VisualElement
    {
        readonly VisualElement track = new() { pickingMode = PickingMode.Ignore, usageHints = UsageHints.DynamicTransform };
        readonly Label first;
        readonly float speed;

        public StreetTape(string words, float width, float height, Color paper, Color ink, float speed) {
            this.speed = speed;
            pickingMode = PickingMode.Ignore;
            style.position = Position.Absolute;
            style.width = width;
            style.height = height;
            style.overflow = Overflow.Hidden;
            style.backgroundColor = paper;
            style.borderTopWidth = style.borderBottomWidth = 3;
            style.borderTopColor = style.borderBottomColor = Brown;
            track.style.position = Position.Absolute;
            track.style.top = track.style.bottom = 0;
            track.style.flexDirection = FlexDirection.Row;
            Add(track);
            // Enough copies to cover the strip plus one that scrolls in.
            int copies = Mathf.CeilToInt(width / Mathf.Max(60, words.Length * height * .22f)) + 2;
            for (int i = 0; i < copies; i++) {
                var label = new Label(words) { pickingMode = PickingMode.Ignore, enableRichText = false };
                Marker(label);
                label.style.fontSize = height * .52f;
                label.style.color = ink;
                label.style.whiteSpace = WhiteSpace.Pre;
                label.style.flexShrink = 0;
                label.style.marginLeft = label.style.marginRight = label.style.marginTop = label.style.marginBottom = 0;
                label.style.paddingLeft = label.style.paddingRight = label.style.paddingTop = label.style.paddingBottom = 0;
                label.style.unityTextAlign = TextAnchor.MiddleLeft;
                track.Add(label);
                first ??= label;
            }
            schedule.Execute(Run).Every(16);
        }

        void Run() {
            float period = first.layout.width;
            if (!(period > 1) || !Access.Motion) return;
            float x = Mathf.Repeat(Time.unscaledTime * Mathf.Abs(speed), period);
            track.style.translate = new Translate(speed > 0 ? -x : x - period, 0);
        }
    }

    /// <summary>Full-window backdrop. The lobby art gets printed over by StreetFx.shader.</summary>
    internal sealed class VaultSky : VisualElement
    {
        public enum Scene { Home, Page, Win, Bust, Rival }

        readonly Image screen = new() { pickingMode = PickingMode.Ignore, scaleMode = ScaleMode.StretchToFill };
        readonly Texture2D lobby = Resources.Load<Texture2D>("VaultLobby");
        readonly MaterialPropertyBlock paint = new();
        UnityEngine.Rendering.CommandBuffer commands;
        RenderTexture target;
        Material fx;
        public Scene Look;
        (Scene, int, int) still;

        public VaultSky() {
            name = "VaultSky";
            pickingMode = PickingMode.Ignore;
            Inset(this, 0, 0, 0, 0);
            // The plain lobby stays as the fallback when the shader can't run.
            style.backgroundColor = Navy;
            style.backgroundImage = lobby;
            style.backgroundSize = new BackgroundSize(BackgroundSizeType.Cover);
            style.backgroundPositionX = new BackgroundPosition(BackgroundPositionKeyword.Center);
            style.backgroundPositionY = new BackgroundPosition(BackgroundPositionKeyword.Center);
            Inset(screen, 0, 0, 0, 0);
            Add(screen);
            RegisterCallback<DetachFromPanelEvent>(_ => Release());
            schedule.Execute(Render).Every(33);
        }

        void Release() {
            screen.image = null;
            commands?.Release();
            commands = null;
            if (fx) UnityEngine.Object.Destroy(fx);
            if (target) UnityEngine.Object.Destroy(target);
            fx = null;
            target = null;
        }

        void Render() {
            float w = layout.width, h = layout.height;
            if (panel == null || !(w > 1 && h > 1) || resolvedStyle.display == DisplayStyle.None) return;
            if (!fx && !(fx = StreetFx.Material())) return;
            // The backdrop is soft art behind the frame, so phones print it smaller.
            int height = Mathf.Clamp(Screen.height, 480, Application.isMobilePlatform ? 960 : 1080);
            int width = Mathf.Clamp(Mathf.RoundToInt(height * w / h), 64, 2560);
            if (!target || target.width != width || target.height != height) {
                screen.image = null;
                if (target) UnityEngine.Object.Destroy(target);
                target = new RenderTexture(width, height, 0) { name = "Street backdrop" };
                target.Create();
                screen.image = target;
            }
            // Without animation the print only changes with the page or the window.
            var now = (Look, width, height);
            if (!Access.Motion && commands != null && still == now) return;
            still = now;
            commands ??= new UnityEngine.Rendering.CommandBuffer { name = "Street backdrop" };
            static (Color, Color, Vector2) Inks(Color32 a, Color32 b, float focus) => (a, b, new Vector2(0, focus));
            var (first, second, focus) = Look switch {
                Scene.Home => Inks(new(140, 8, 72, 255), new(0, 92, 108, 255), .26f),
                Scene.Win => Inks(new(178, 104, 0, 255), new(120, 40, 0, 255), .24f),
                Scene.Bust => Inks(new(170, 14, 24, 255), new(170, 14, 24, 255), .2f),
                Scene.Rival => Inks(new(150, 8, 76, 255), new(0, 104, 122, 255), 0),
                _ => Inks(new(24, 66, 84, 255), new(24, 66, 84, 255), 0)
            };
            StreetFx.Canvas(paint, target);
            paint.SetTexture(StreetFx.Id.Lobby, lobby);
            paint.SetFloat(StreetFx.Id.Mode, (int)Look);
            paint.SetVector(StreetFx.Id.Focus, focus);
            paint.SetColor(StreetFx.Id.Key0, first);
            paint.SetColor(StreetFx.Id.Key1, second);
            paint.SetColor(StreetFx.Id.Key2, Cream);
            commands.Clear();
            commands.SetRenderTarget(target);
            commands.DrawMesh(StreetFx.Quad, Matrix4x4.identity, fx, 0, StreetFx.Backdrop, paint);
            Graphics.ExecuteCommandBuffer(commands);
        }
    }
}
