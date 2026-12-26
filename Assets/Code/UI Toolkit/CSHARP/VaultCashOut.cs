using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;
using static Suika.UI.VaultTheme;

namespace Suika.UI
{
    internal sealed partial class VaultView
    {
        readonly struct PayoutPiece
        {
            public readonly int Face;
            public readonly Vector2 Point;
            public readonly float Size, Angle;
            public readonly bool Chip;
            public readonly byte Depth;

            public PayoutPiece(int face, Vector2 point, float size, float angle, bool chip, byte depth) {
                Face = face;
                Point = point;
                Size = size;
                Angle = angle;
                Chip = chip;
                Depth = depth;
            }
        }

        readonly List<PayoutPiece> payoutPieces = new();
        const float Sweep = 1.35f, Flight = 1.05f, Pop = .22f;

        Image PayoutSprite(Texture texture, float w, float h) {
            var image = new Image {
                image = texture, pickingMode = PickingMode.Ignore,
                usageHints = UsageHints.DynamicTransform, visible = false
            };
            Box(image, -w/2, -h/2, w, h);
            frame.Add(image);
            return image;
        }

        public void PlayCashOut(EndlessRun run) {
            long amount = run.Stash;
            // Retain the rendered stage underneath, with no clickable play controls.
            while (frame.childCount > 1) frame.RemoveAt(frame.childCount - 1);
            tickers.Clear();
            ResetEffects();
            field = null;
            stage.Danger = stage.Spraying = false;
            shownPage = "Cash out";
            payoutPieces.Sort((a, b) => a.Point.y.CompareTo(b.Point.y));
            // A board-clearing merge can leave points but no remaining bodies.
            if (payoutPieces.Count == 0)
                payoutPieces.Add(new PayoutPiece(2, new Vector2(270, 470), 0, 0, false, 0));

            var shade = Shape(new Color(0.015f, .024f, .07f, .62f), 0);
            Inset(shade, 0, 0, 0, 0);
            frame.Add(shade);
            var smokeTexture = Resources.Load<Texture2D>("CashSmoke");
            var noteTexture = Resources.Load<Texture2D>("CashBill");
            // For a large spray, nearby pieces pop together into a bundle.
            int count = Mathf.Min(36, payoutPieces.Count);
            var smoke = new Image[count];
            var notes = new Image[count];
            var origins = new Vector2[count];
            for (int i = 0; i < count; i++) {
                var piece = payoutPieces[i * payoutPieces.Count / count];
                origins[i] = piece.Point;
                float size = Mathf.Clamp(piece.Size * 1.25f, 64, 210);
                smoke[i] = PayoutSprite(smokeTexture, size, size);
                notes[i] = PayoutSprite(noteTexture, 230, 115);
            }
            var caption = Heading($"ROUND {run.Round}   •   UNBANKED", 175, 25, 50);
            caption.style.color = Spray;
            var counter = Heading("$0", 227, 84, 110);
            counter.name = "CollectedCash";
            counter.style.whiteSpace = WhiteSpace.NoWrap;
            var bank = ActionButton("BANK & FINISH", 701, () => BankRun(run), true);
            var risk = ActionButton("UPGRADE & CONTINUE", 784, () => Turn(() => ChooseUpgrade(run)));
            var hint = Text("Overflow loses all unbanked cash.", 862, 18, Cream);
            bank.visible = risk.visible = hint.visible = false;

            int last = -1;
            float start = Time.unscaledTime;
            void Animate() {
                float elapsed = Time.unscaledTime - start;
                float spacing = Sweep / Mathf.Max(1, count - 1);
                float tail = spacing * (count - 1);
                shade.style.opacity = Mathf.SmoothStep(0, 1, elapsed / (tail + .52f));
                stage.Begin(aimX, Mathf.Clamp01((elapsed - tail - Pop) / Flight));
                for (int i = 0; i < payoutPieces.Count; i++) {
                    var piece = payoutPieces[i];
                    int group = ((i + 1) * count - 1) / payoutPieces.Count;
                    float t = (elapsed - group * spacing) / Pop;
                    if (t >= 1 || piece.Size == 0) continue;
                    float scale = t < 0 ? 1 : 1 + .22f * Mathf.Sin(t * Mathf.PI) - Mathf.Pow(t, 4);
                    stage.Piece(piece.Face, piece.Point, piece.Size * scale, piece.Angle, piece.Chip,
                        piece.Depth, Color.white);
                }
                stage.End();

                int landed = 0;
                for (int i = 0; i < count; i++) {
                    float age = elapsed - i * spacing - Pop;
                    if (age < -.09f) break;
                    var origin = origins[i];
                    float puff = Mathf.Clamp01((age + .09f) / .72f);
                    var cloud = smoke[i];
                    cloud.visible = puff < 1;
                    if (cloud.visible) {
                        cloud.style.translate = new Translate(origin.x, origin.y - 106 * puff);
                        cloud.style.scale = new Scale(Vector3.one * (.32f + 1.04f * Mathf.Sqrt(puff)));
                        cloud.style.rotate = new Rotate(puff * (i % 2 == 0 ? 36 : -36));
                        cloud.style.opacity = 1 - puff * puff;
                    }
                    if (age < 0) continue;
                    float t = Mathf.Clamp01(age / Flight);
                    if (t >= 1) landed++;
                    var note = notes[i];
                    note.visible = true;
                    float arc = Mathf.Sin(Mathf.PI * t);
                    float side = i % 2 == 0 ? -1 : 1;
                    // Rise out of the smoke, bank sideways, then settle in alternating layers.
                    float stackY = 614 - i * Mathf.Min(12, 174f / count);
                    float x = Mathf.Lerp(origin.x, 270 + side * 10, t) + side * 74 * arc;
                    float y = Mathf.Lerp(origin.y, stackY, t) - Mathf.Min(290, origin.y * .72f) * arc;
                    note.style.translate = new Translate(x, y);
                    note.style.rotate = new Rotate(side * (4 + 32 * arc * Mathf.Cos(t * 5)));
                    float scale = Mathf.SmoothStep(.12f, 1, t * 1.45f);
                    note.style.scale = new Scale(new Vector3(scale, scale * (1 - .48f * arc), 1));
                }
                if (last != landed) {
                    last = landed;
                    counter.text = Cash((long)amount * landed / count);
                    counter.style.fontSize = Mathf.Min(84, 530 / counter.text.Length);
                }
                if (elapsed < tail + Pop + Flight + .2f) return;
                bank.visible = risk.visible = hint.visible = true;
                tickers.Clear();
                Pulse(risk);
            }
            tickers.Add(Animate);
            Animate();
        }
    }
}
