using UnityEngine;
using UnityEngine.UIElements;
using static Suika.UI.VaultTheme;

namespace Suika.UI
{
    /// <summary>
    /// The steel, brass and paper of the box room and the vault doors, inked like StreetPanel.
    /// Cabinet: riveted frame. Recess: the dark inside. Plaque: engraved brass. Rail: shelf label.
    /// Locker: one box door. Slip: torn deposit slip. LeftDoor and RightDoor: halves of the round vault door.
    /// </summary>
    internal sealed class VaultPanel : VisualElement
    {
        public enum Style { Cabinet, Recess, Plaque, Rail, Locker, Slip, LeftDoor, RightDoor }

        readonly Style look;
        Color ink;
        bool lit;

        public VaultPanel(Style look, Color ink = default) {
            this.look = look;
            this.ink = ink;
            pickingMode = PickingMode.Ignore;
            generateVisualContent += Draw;
        }

        /// <summary>Lights a locker under the pointer or the dial.</summary>
        public bool Lit {
            set {
                if (lit == value) return;
                lit = value;
                MarkDirtyRepaint();
            }
        }

        void Draw(MeshGenerationContext context) {
            var r = new Rect(0, 0, layout.width, layout.height);
            if (!(r.width > 8 && r.height > 8)) return;
            var pen = context.painter2D;
            pen.lineJoin = LineJoin.Miter;
            switch (look) {
                case Style.Cabinet: Cabinet(pen, r); break;
                case Style.Recess: Recess(pen, r); break;
                case Style.Plaque: Plaque(pen, r); break;
                case Style.Rail: Rail(pen, r); break;
                case Style.Locker: Locker(pen, r); break;
                case Style.Slip: Slip(pen, r); break;
                default: Door(pen, r, look == Style.LeftDoor); break;
            }
        }

        static Rect Shrink(Rect r, float by) => new(r.x + by, r.y + by, r.width - by * 2, r.height - by * 2);

        static void Fill(Painter2D pen, Rect r, float cut, Color color) {
            pen.fillColor = color;
            StreetInk.Cut(pen, r, cut, cut, cut, cut);
            pen.Fill();
        }

        static void Line(Painter2D pen, Vector2 from, Vector2 to, float width, Color color) {
            pen.strokeColor = color;
            pen.lineWidth = width;
            pen.BeginPath();
            pen.MoveTo(from);
            pen.LineTo(to);
            pen.Stroke();
        }

        static void Disc(Painter2D pen, Vector2 at, float radius, Color color) {
            pen.fillColor = color;
            pen.BeginPath();
            pen.Arc(at, radius, 0, 360);
            pen.Fill();
        }

        /// <summary>A slotted brass screw. Each one stops at its own angle.</summary>
        static void Screw(Painter2D pen, Vector2 at, float radius, int seed) {
            Disc(pen, at + new Vector2(0, radius * .22f), radius * 1.28f, Brown);
            Disc(pen, at, radius, Shade(Brass, .12f));
            float a = StreetInk.Jitter(seed) * Mathf.PI;
            var slot = new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * radius * .66f;
            Line(pen, at - slot, at + slot, radius * .36f, Brown);
        }

        /// <summary>Black and amber warning stripes, as on the floor of the case.</summary>
        static void Hazard(Painter2D pen, Rect r, float pitch, bool upright) {
            pen.fillColor = Brown;
            StreetInk.Cut(pen, r, 0, 0, 0, 0);
            pen.Fill();
            pen.fillColor = Brass;
            float length = upright ? r.height : r.width, depth = upright ? r.width : r.height;
            for (float d = 0; d + pitch * .5f + depth <= length; d += pitch) {
                Vector2 At(float along, float across) => upright
                    ? new Vector2(r.x + across, r.y + along) : new Vector2(r.x + along, r.y + across);
                StreetInk.Polygon(pen, At(d + depth, 0), At(d + depth + pitch * .5f, 0), At(d + pitch * .5f, depth), At(d, depth));
                pen.Fill();
            }
        }

        static void Cabinet(Painter2D pen, Rect r) {
            Fill(pen, new Rect(r.x + 5, r.y + 9, r.width, r.height), 24, Hot);
            Fill(pen, r, 24, Brown);
            Fill(pen, Shrink(r, 5), 21, Shade(Steel, .22f));
            // Light falls from the top left, so the lower face starts a little in.
            Fill(pen, new Rect(r.x + 9, r.y + 10, r.width - 14, r.height - 15), 20, Steel);
            StreetInk.Halftone(pen, new Rect(r.width * .45f, 12, r.width * .5f, 72), 9, .5f, Shade(Steel, .16f));
            pen.strokeColor = Brass;
            pen.lineWidth = 2.5f;
            StreetInk.Cut(pen, Shrink(r, 13), 17, 17, 17, 17);
            pen.Stroke();
            for (int i = 0; i < 4; i++)
                Screw(pen, new Vector2(i % 2 == 0 ? 27 : r.width - 27, i < 2 ? 27 : r.height - 27), 7, i + 3);
        }

        static void Recess(Painter2D pen, Rect r) {
            Fill(pen, r, 12, Brown);
            Fill(pen, Shrink(r, 3), 10, new Color32(9, 12, 24, 255));
            // Hatching in the corner shadows sells the depth.
            var shade = new Color(1, 1, 1, .035f);
            for (int i = 0; i < 16; i++) {
                float d = 16 + i * 14;
                Line(pen, new Vector2(4, d), new Vector2(d, 4), 3, shade);
                Line(pen, new Vector2(r.width - 4, r.height - d), new Vector2(r.width - d, r.height - 4), 3, shade);
            }
            Line(pen, new Vector2(12, r.height - 2), new Vector2(r.width - 12, r.height - 2), 3, Shade(Steel, .3f));
        }

        static void Plaque(Painter2D pen, Rect r) {
            bool small = r.height < 40;
            float cut = small ? 5 : 13, rim = small ? 2 : 4;
            Fill(pen, new Rect(r.x, r.y + rim, r.width, r.height), cut, Brown);
            Fill(pen, r, cut, Shade(Brass, -.42f));
            Fill(pen, Shrink(r, rim), cut - 1, Brass);
            // One hard glint across the metal.
            pen.fillColor = Shade(Brass, .3f);
            float x = r.width * .14f, lean = r.height * .5f;
            StreetInk.Polygon(pen, new Vector2(x + lean, rim), new Vector2(x + lean + r.width * .09f, rim),
                new Vector2(x + r.width * .09f, r.height - rim), new Vector2(x, r.height - rim));
            pen.Fill();
            if (small) return;
            pen.strokeColor = Shade(Brass, -.5f);
            pen.lineWidth = 1.5f;
            StreetInk.Cut(pen, Shrink(r, 9), 9, 9, 9, 9);
            pen.Stroke();
            Screw(pen, new Vector2(24, r.center.y), 6, 11);
            Screw(pen, new Vector2(r.width - 24, r.center.y), 6, 17);
        }

        void Rail(Painter2D pen, Rect r) {
            pen.fillColor = Brown;
            StreetInk.Polygon(pen, new Vector2(0, 0), new Vector2(r.width, 0), new Vector2(r.width - 12, r.height), new Vector2(0, r.height));
            pen.Fill();
            pen.fillColor = ink;
            StreetInk.Polygon(pen, new Vector2(0, 0), new Vector2(11, 0), new Vector2(5, r.height), new Vector2(0, r.height));
            pen.Fill();
            var dots = ink;
            dots.a = .3f;
            StreetInk.Halftone(pen, new Rect(r.width * .5f, 3, r.width * .5f - 14, r.height - 8), 8, .55f, dots);
            Line(pen, new Vector2(3, r.height - 1.5f), new Vector2(r.width - 12, r.height - 1.5f), 3, ink);
        }

        void Locker(Painter2D pen, Rect r) {
            var steel = lit ? Shade(Steel, .2f) : Steel;
            Fill(pen, r, 11, Brown);
            Fill(pen, Shrink(r, 2), 10, lit ? Color.white : ink);
            Fill(pen, Shrink(r, lit ? 6 : 5), 8, steel);
            StreetInk.Halftone(pen, new Rect(r.width * .4f, r.height * .5f, r.width * .52f, r.height * .42f), 8,
                lit ? .85f : .45f, Shade(steel, .14f));
            // Hinges on the left, where the door swings.
            for (int i = 0; i < 2; i++) {
                float y = i == 0 ? r.height * .4f : r.height * .74f;
                pen.fillColor = Brown;
                StreetInk.Cut(pen, new Rect(1, y, 13, 21), 2, 2, 2, 2);
                pen.Fill();
                pen.fillColor = Brass;
                StreetInk.Cut(pen, new Rect(3, y + 2, 8, 17), 1, 1, 1, 1);
                pen.Fill();
                Line(pen, new Vector2(3, y + 10.5f), new Vector2(11, y + 10.5f), 2, Brown);
            }
        }

        static void Slip(Painter2D pen, Rect r) {
            // Torn along the bottom, straight everywhere else.
            const int teeth = 26;
            void Sheet(float dx, float dy, Color color) {
                pen.fillColor = color;
                pen.BeginPath();
                pen.MoveTo(new Vector2(dx, dy));
                pen.LineTo(new Vector2(r.width + dx, dy));
                for (int i = 0; i <= teeth; i++)
                    pen.LineTo(new Vector2(r.width * (1 - (float)i / teeth) + dx,
                        r.height - (i % 2 == 0 ? 2 : 11) - 5 * StreetInk.Jitter(i + 40) + dy));
                pen.ClosePath();
                pen.Fill();
            }
            Sheet(7, 9, Hot);
            Sheet(2, 4, Brown);
            Sheet(0, 0, Paper);
            var engraving = Shade(Brass, -.15f);
            engraving.a = .17f;
            pen.strokeColor = engraving;
            pen.lineWidth = 1.2f;
            float reach = Mathf.Min(r.width, r.height) * .42f;
            for (int i = 0; i < 6; i++)
                StreetInk.Rosette(pen, r.center, reach * (1 - i * .12f), 14, .14f, i * .5f);
            engraving.a = .75f;
            pen.strokeColor = engraving;
            pen.lineWidth = 2;
            StreetInk.Cut(pen, new Rect(13, 13, r.width - 26, r.height - 42), 14, 14, 14, 14);
            pen.Stroke();
            // Punched holes along the top, from the pad it was torn off.
            for (float x = 30; x < r.width - 20; x += 27) Disc(pen, new Vector2(x, 6.5f), 2.6f, Shade(Paper, -.5f));
        }

        static void Door(Painter2D pen, Rect r, bool left) {
            // Both halves share a centre on the seam, so the closed doors make one round vault door.
            float u = r.height / 960, seam = left ? r.width : 0, way = left ? -1 : 1;
            var centre = new Vector2(seam, r.height / 2);
            pen.fillColor = Shade(Steel, -.5f);
            StreetInk.Cut(pen, r, 0, 0, 0, 0);
            pen.Fill();
            for (int i = 0; i < 12; i++) {
                float y = r.height * i / 12;
                Line(pen, new Vector2(0, y), new Vector2(r.width, y), 5 * u, Shade(Steel, -.72f));
                Line(pen, new Vector2(0, y + 4 * u), new Vector2(r.width, y + 4 * u), 2 * u, Shade(Steel, -.22f));
            }
            void Half(float radius, Color color) {
                pen.fillColor = color;
                pen.BeginPath();
                pen.Arc(centre, radius * u, left ? 90 : -90, left ? 270 : 90);
                pen.ClosePath();
                pen.Fill();
            }
            Half(452, Brown);
            Half(440, Shade(Steel, .2f));
            Half(430, Steel);
            Half(364, Brown);
            Half(356, Brass);
            Half(348, Brown);
            Half(340, Shade(Steel, -.25f));
            Half(236, Shade(Steel, -.6f));
            Half(228, Shade(Steel, -.42f));
            for (int i = 0; i < 12; i++) {
                float a = (i + .5f) * Mathf.PI / 12;
                var out_ = new Vector2(way * Mathf.Sin(a), -Mathf.Cos(a));
                Screw(pen, centre + out_ * 397 * u, 12 * u, i + (left ? 0 : 12));
                bool major = i % 3 == 1;
                Line(pen, centre + out_ * (major ? 262 : 288) * u, centre + out_ * 324 * u, (major ? 9 : 5) * u,
                    Shade(Steel, major ? .5f : .22f));
            }
            Hazard(pen, new Rect(left ? r.width - 24 * u : 0, 0, 24 * u, r.height), 48 * u, true);
            Line(pen, new Vector2(seam + way * 26 * u, 0), new Vector2(seam + way * 26 * u, r.height), 4 * u, Brown);
            Line(pen, new Vector2(seam + way * 1.5f * u, 0), new Vector2(seam + way * 1.5f * u, r.height), 3 * u, Teal);
        }
    }
}
