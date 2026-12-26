using System;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UIElements;
using static Suika.UI.VaultTheme;
using Random = UnityEngine.Random;

namespace Suika.UI
{
    // Every change of view goes through Go. Pages use a quick shutter. Modes and the game itself
    // close the vault doors, play a short scene on them, then open onto the new view.
    internal sealed partial class VaultView
    {
        enum Cut { Page, Back, Doors, Alarm }
        enum CutPhase { None, Cover, Hold, Reveal, Stay }

        /// <summary>Builds a scene on the closed doors and returns its animation, driven by elapsed seconds.</summary>
        delegate Action<float> CutScene(VisualElement stage);

        const int Slats = 8;
        const float StayLimit = 6;
        readonly VisualElement curtain = new() { name = "VaultCurtain" };
        readonly VisualElement cutStage = new() { pickingMode = PickingMode.Ignore };
        readonly VisualElement[] slats = new VisualElement[Slats];
        VisualElement leftDoor, rightDoor, alarm;
        VaultWheel wheel;
        Cut cut;
        CutPhase cutPhase;
        float cutStart, cutHold;
        bool cutStays;
        Action cutSwap;
        Action<float> cutScene;

        void BuildCurtain() {
            Inset(curtain, 0, 0, 0, 0);
            curtain.style.overflow = Overflow.Hidden;
            for (int i = 0; i < Slats; i++) {
                var slat = slats[i] = Shape(Navy, 0);
                slat.style.position = Position.Absolute;
                slat.style.left = slat.style.right = 0;
                slat.style.top = Length.Percent(100f * i / Slats);
                slat.style.height = Length.Percent(100f / Slats + .3f);
                slat.style.borderBottomWidth = 3;
                slat.style.borderBottomColor = Brass;
                slat.usageHints = UsageHints.DynamicTransform;
                curtain.Add(slat);
            }
            leftDoor = Door(true);
            rightDoor = Door(false);
            alarm = Shape(Danger, 0);
            Inset(alarm, 0, 0, 0, 0);
            curtain.Add(alarm);
            curtain.Add(cutStage);
            Box(cutStage, 0, 0, Width, Height);
            // The curtain swallows clicks for the whole change, so a page can never be pressed twice.
            curtain.RegisterCallback<PointerDownEvent>(e => {
                SkipCut();
                e.StopPropagation();
            });
            curtain.style.display = DisplayStyle.None;
            Root.Add(curtain);
        }

        VisualElement Door(bool left) {
            var door = Shape(Steel, 0);
            door.style.position = Position.Absolute;
            door.style.top = door.style.bottom = 0;
            door.style.width = Length.Percent(50.1f);
            if (left) door.style.left = 0; else door.style.right = 0;
            door.style.overflow = Overflow.Hidden;
            door.usageHints = UsageHints.DynamicTransform;
            for (int i = 0; i < 4; i++) {
                var panel = Shape(Shade(Steel, -.28f), 6);
                panel.style.position = Position.Absolute;
                panel.style.left = left ? 24 : 46;
                panel.style.right = left ? 46 : 24;
                panel.style.top = Length.Percent(2 + 24.5f * i);
                panel.style.height = Length.Percent(22.5f);
                Border(panel, 3, Shade(Steel, .13f));
                door.Add(panel);
            }
            var edge = Shape(Brown, 0);
            edge.style.position = Position.Absolute;
            edge.style.top = edge.style.bottom = 0;
            edge.style.width = 30;
            if (left) edge.style.right = 0; else edge.style.left = 0;
            if (left) edge.style.borderRightWidth = 4; else edge.style.borderLeftWidth = 4;
            edge.style.borderRightColor = edge.style.borderLeftColor = Spray;
            door.Add(edge);
            for (int i = 0; i < 9; i++) {
                var rivet = Shape(Brass, 7);
                rivet.style.position = Position.Absolute;
                rivet.style.top = Length.Percent(4 + 11.3f * i);
                rivet.style.width = rivet.style.height = 14;
                if (left) rivet.style.right = 11; else rivet.style.left = 11;
                Border(rivet, 2, Shade(Brass, -.4f));
                door.Add(rivet);
            }
            curtain.Add(door);
            return door;
        }

        /// <summary>
        /// Covers the screen, runs the swap while nothing is visible, then reveals the result.
        /// Refused while another change is still covering, so its swap cannot be lost or doubled.
        /// </summary>
        bool Go(Cut kind, Action swap, CutScene scene = null, float hold = 0, bool stay = false) {
            if (cutPhase is CutPhase.Cover or CutPhase.Hold or CutPhase.Stay) return false;
            cut = kind;
            cutSwap = swap;
            cutHold = hold;
            cutStays = stay;
            bool doors = kind is Cut.Doors or Cut.Alarm;
            foreach (var slat in slats) slat.visible = !doors;
            leftDoor.visible = rightDoor.visible = doors;
            alarm.style.opacity = 0;
            cutStage.Clear();
            cutStage.visible = false;
            cutScene = null;
            wheel = null;
            if (doors) {
                wheel = new VaultWheel();
                Box(wheel, 120, 330, 300, 300);
                cutStage.Add(wheel);
                cutScene = scene?.Invoke(cutStage);
            }
            curtain.style.display = DisplayStyle.Flex;
            curtain.BringToFront();
            SetPhase(CutPhase.Cover);
            Cover(0);
            return true;
        }

        void Turn(Action page) => Go(Cut.Page, page);
        void Back(Action page) => Go(Cut.Back, page);

        /// <summary>Opens the doors on the lobby. Starts already closed, so there is no flash of the page.</summary>
        void EnterGame() {
            Go(Cut.Doors, () => { }, EnterScene, 1.35f);
            Cover(1);
            cutStage.visible = true;
            SetPhase(CutPhase.Hold);
        }

        void SetPhase(CutPhase phase) {
            cutPhase = phase;
            cutStart = -1;
        }

        void SkipCut() {
            // Keys pressed while still playing must not skip a scene that has only just started.
            if (cutPhase == CutPhase.Hold) cutHold = Mathf.Min(cutHold, .4f);
        }

        void AdvanceCut() {
            if (cutPhase == CutPhase.None) return;
            // Start each phase on its first drawn frame, so a slow page build cannot eat the reveal.
            if (cutStart < 0) cutStart = Time.unscaledTime;
            float elapsed = Time.unscaledTime - cutStart;
            bool doors = cut is Cut.Doors or Cut.Alarm;
            switch (cutPhase) {
                case CutPhase.Cover: {
                    float t = Mathf.Clamp01(elapsed / (doors ? .26f : .13f));
                    Cover(doors ? t * t * t : t);
                    if (cut == Cut.Alarm) alarm.style.opacity = .45f * Mathf.Sin(t * Mathf.PI);
                    if (t < 1) return;
                    cutStage.visible = true;
                    SetPhase(CutPhase.Hold);
                    // A plain page has nothing to hold for.
                    if (!doors) goto case CutPhase.Hold;
                    return;
                }
                case CutPhase.Hold: {
                    if (doors) {
                        float jolt = Mathf.Max(0, 1 - elapsed / .16f) * 7;
                        curtain.style.translate = new Translate(0, jolt * Mathf.Sin(elapsed * 90));
                        if (Keyboard.current?.anyKey.wasPressedThisFrame == true) SkipCut();
                        cutScene?.Invoke(elapsed);
                        if (cut == Cut.Alarm) alarm.style.opacity = .16f + .16f * Mathf.Sin(elapsed * 15);
                        if (elapsed < cutHold) return;
                    }
                    curtain.style.translate = new Translate(0, 0);
                    var swap = cutSwap;
                    cutSwap = null;
                    SetPhase(cutStays ? CutPhase.Stay : CutPhase.Reveal);
                    swap();
                    return;
                }
                case CutPhase.Stay:
                    // Loading a scene or quitting destroys this view. If that failed, let the player back in.
                    if (elapsed > StayLimit) SetPhase(CutPhase.Reveal);
                    return;
                case CutPhase.Reveal: {
                    float t = Mathf.Clamp01(elapsed / (doors ? .5f : .18f));
                    if (doors) {
                        // Spin the wheel to release the bolts, then part the doors.
                        cutStage.style.opacity = Mathf.Clamp01(1 - t * 3.4f);
                        wheel.Turn += Time.unscaledDeltaTime * 620;
                        alarm.style.opacity = 0;
                        Cover(1 - Mathf.SmoothStep(0, 1, (t - .22f) / .78f));
                    }
                    else Cover(1 - t);
                    if (t < 1) return;
                    cutPhase = CutPhase.None;
                    cutScene = null;
                    cutStage.Clear();
                    cutStage.style.opacity = 1;
                    curtain.style.display = DisplayStyle.None;
                    return;
                }
            }
        }

        void Cover(float amount) {
            if (cut is Cut.Doors or Cut.Alarm) {
                float shift = 101 * (1 - amount);
                leftDoor.style.translate = new Translate(Length.Percent(-shift), 0);
                rightDoor.style.translate = new Translate(Length.Percent(shift), 0);
                return;
            }
            // The shutter rolls down into a page and back up out of it.
            bool down = cut == Cut.Page, covering = cutPhase == CutPhase.Cover;
            for (int i = 0; i < Slats; i++) {
                float order = (down == covering ? i : Slats - 1 - i) / (Slats - 1f);
                float t = Mathf.Clamp01(amount * 1.8f - (covering ? order : 1 - order) * .8f);
                slats[i].style.transformOrigin = new TransformOrigin(Length.Percent(50), Length.Percent(down ? 0 : 100));
                slats[i].style.scale = new Scale(new Vector3(1, t, 1));
            }
        }

        static Label Sign(VisualElement stage, string value, float y, float size, Color color) {
            var label = new Label(value) { pickingMode = PickingMode.Ignore, enableRichText = false };
            Box(label, 10, y, 520, size * 1.5f);
            label.style.fontSize = Mathf.Min(size, 860f / Mathf.Max(1, value.Length));
            label.style.color = color;
            label.style.unityTextAlign = TextAnchor.MiddleCenter;
            label.style.unityFontStyleAndWeight = FontStyle.Bold;
            label.style.whiteSpace = WhiteSpace.NoWrap;
            label.usageHints = UsageHints.DynamicTransform;
            Outline(label, Mathf.Clamp(size / 16, 1, 4), Brown);
            stage.Add(label);
            return label;
        }

        static void PopIn(VisualElement item, float t) {
            item.visible = t > 0;
            float zoom = Mathf.Max(0, Overshoot(t));
            item.style.scale = new Scale(new Vector3(zoom, zoom, 1));
        }

        static Image[] Bills(VisualElement stage, int count) {
            var texture = Resources.Load<Texture2D>("CashBill");
            var bills = new Image[count];
            for (int i = 0; i < count; i++) {
                bills[i] = new Image {
                    image = texture, pickingMode = PickingMode.Ignore, usageHints = UsageHints.DynamicTransform
                };
                Box(bills[i], -75, -38, 150, 75);
                bills[i].style.translate = new Translate(-400, -400);
                stage.Add(bills[i]);
            }
            return bills;
        }

        // Entering the game: the dial is worked left and right, then the sign lights up.
        Action<float> EnterScene(VisualElement stage) {
            var logo = new Image {
                image = Resources.Load<Texture2D>("MoneyWazoo"), scaleMode = ScaleMode.ScaleToFit,
                pickingMode = PickingMode.Ignore
            };
            Box(logo, 45, 60, 450, 270);
            stage.Add(logo);
            return t => {
                wheel.Turn = t < .45f ? 200 * Mathf.SmoothStep(0, 1, t / .45f)
                    : 200 - 330 * Mathf.SmoothStep(0, 1, (t - .45f) / .5f);
                PopIn(logo, (t - .1f) / .4f);
            };
        }

        // Leaving the game: the wheel locks and the lamps go out.
        CutScene LockScene(string line) => stage => {
            var sign = Sign(stage, line, 210, 46, Gold);
            return t => {
                wheel.Turn = -360 * (1 - Mathf.Pow(1 - Mathf.Clamp01(t / .6f), 3));
                PopIn(sign, t / .25f);
                sign.style.opacity = Mathf.Clamp01((1.05f - t) * 5);
            };
        };

        CutScene EndlessScene(int round, string perk = null) => stage => {
            var bills = Bills(stage, round == 1 ? 14 : 7);
            var seeds = new Vector3[bills.Length];
            for (int i = 0; i < seeds.Length; i++)
                seeds[i] = new Vector3(Random.Range(20f, 520f), Random.Range(0f, .55f), Random.Range(-1f, 1f));
            var title = Sign(stage, round == 1 ? "ENDLESS" : $"ROUND {round}", 175, 78, Gold);
            var line = Sign(stage, perk ?? "Cash out before it overflows", 660, 27, Spray);
            return t => {
                wheel.Turn = 260 * t;
                PopIn(title, t / .28f);
                PopIn(line, (t - .22f) / .28f);
                for (int i = 0; i < bills.Length; i++) {
                    float fall = t - seeds[i].y;
                    bills[i].style.translate = new Translate(
                        seeds[i].x + 40 * Mathf.Sin(fall * 5 + i), -90 + fall * 1500);
                    bills[i].style.rotate = new Rotate(seeds[i].z * (60 + fall * 220));
                }
            };
        };

        CutScene SeededScene(string rival, int target) => stage => {
            VisualElement Card(string name, int score, bool left) {
                int tier = ScoreTier.Of(score);
                var card = Plate(left ? Berry : Ocean, 9);
                Box(card, left ? 24 : 126, left ? 150 : 620, 390, 160);
                card.usageHints = UsageHints.DynamicTransform;
                Token(card, tier, left ? 78 : 312, 75, 108);
                Sign(card, name, 24, 30, Cream);
                Sign(card, score < 0 ? "?" : score.ToString("N0"), 66, 42, ScoreTier.All[tier].Ink);
                foreach (var label in card.Query<Label>().ToList()) Box(label, left ? 132 : 14, label.style.top.value.value, 240, 60);
                stage.Add(card);
                return card;
            }
            bool duel = target >= 0;
            var you = Card("YOU", profile.best, true);
            var them = Card(duel ? rival : "FRESH SEED", target, false);
            var stamp = Sign(stage, duel ? "VS" : "SET IT", 412, duel ? 110 : 70, Gold);
            return t => {
                float slide = Mathf.Clamp01(t / .3f);
                slide = 1 - (1 - slide) * (1 - slide) * (1 - slide);
                you.style.translate = new Translate(-520 * (1 - slide), 0);
                them.style.translate = new Translate(520 * (1 - slide), 0);
                wheel.Turn = 120 * t;
                stamp.visible = t > .38f;
                float drop = Mathf.Clamp01((t - .38f) / .14f);
                stamp.style.scale = new Scale(Vector3.one * Mathf.Lerp(2.6f, 1, drop));
                stamp.style.rotate = new Rotate(-9);
            };
        };

        CutScene AlarmScene(string line) => stage => {
            var title = Sign(stage, line, 190, 74, Danger);
            var loot = new VaultToken[12];
            var paths = new Vector3[loot.Length];
            for (int i = 0; i < loot.Length; i++) {
                loot[i] = Token(stage, i % 6, -200, -200, 84);
                paths[i] = new Vector3(Random.Range(-330f, 330f), Random.Range(500f, 1000f), Random.Range(-500f, 500f));
            }
            return t => {
                wheel.Turn = 14 * Mathf.Sin(t * 40) * Mathf.Clamp01(1 - t);
                PopIn(title, t / .2f);
                for (int i = 0; i < loot.Length; i++)
                    loot[i].Place(270 + paths[i].x * t, 480 - paths[i].y * t + 1300 * t * t, paths[i].z * t);
            };
        };

        CutScene BankScene(long amount) => stage => {
            var slot = Shape(Color.black, 8);
            Box(slot, 135, 690, 270, 22);
            Border(slot, 4, Brass);
            stage.Add(slot);
            var bills = Bills(stage, 8);
            var title = Sign(stage, "BANKED", 150, 74, Gold);
            var sum = Sign(stage, "+" + Cash(amount), 740, 56, Spray);
            return t => {
                wheel.Turn = 420 * t;
                PopIn(title, (t - .5f) / .25f);
                PopIn(sum, (t - .3f) / .25f);
                for (int i = 0; i < bills.Length; i++) {
                    float drop = Mathf.Clamp01((t - i * .06f) / .3f);
                    bills[i].visible = drop > 0 && drop < 1;
                    bills[i].style.translate = new Translate(270 + (i % 2 == 0 ? -60 : 60) * (1 - drop), 250 + 450 * drop * drop);
                    // Fold the bill flat as it goes through the slot.
                    bills[i].style.scale = new Scale(new Vector3(1, Mathf.Clamp01((1 - drop) * 4), 1));
                }
            };
        };

        /// <summary>Called when the player abandons a run. The board is already cleared.</summary>
        public void LeaveRun() => Go(Cut.Doors, Home, LockScene("RUN ABANDONED"), .55f);

        void OpenAccount(Suika.Scripts.Core.GameManagerUGS manager) =>
            Go(Cut.Doors, () => _ = manager.RequestLoadMainMenu(), LockScene("CHANGING THE GUARD"), .6f, true);

        void QuitGame() => Go(Cut.Doors, () => {
#if UNITY_EDITOR
            UnityEditor.EditorApplication.ExitPlaymode();
#else
            Application.Quit();
#endif
        }, LockScene("VAULT LOCKED"), 1.05f, true);
    }

    /// <summary>The brass vault wheel. Set Turn in degrees.</summary>
    internal sealed class VaultWheel : VisualElement
    {
        float turn;
        public float Turn {
            get => turn;
            set { turn = value; style.rotate = new Rotate(value); }
        }

        public VaultWheel() {
            pickingMode = PickingMode.Ignore;
            usageHints = UsageHints.DynamicTransform;
            generateVisualContent += Draw;
        }

        void Draw(MeshGenerationContext context) {
            var pen = context.painter2D;
            var middle = contentRect.center;
            float radius = contentRect.width / 2;
            void Ring(float r, float width, Color color) {
                pen.lineWidth = width;
                pen.strokeColor = color;
                pen.BeginPath();
                pen.Arc(middle, r, 0, 360);
                pen.Stroke();
            }
            void Spokes(float width, Color color) {
                pen.lineWidth = width;
                pen.strokeColor = color;
                for (int i = 0; i < 6; i++) {
                    float a = i * Mathf.PI / 3;
                    pen.BeginPath();
                    pen.MoveTo(middle);
                    pen.LineTo(middle + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * radius * .8f);
                    pen.Stroke();
                }
            }
            Spokes(radius * .19f, VaultTheme.Brown);
            Ring(radius * .84f, radius * .25f, VaultTheme.Brown);
            Spokes(radius * .11f, VaultTheme.Brass);
            Ring(radius * .84f, radius * .17f, VaultTheme.Brass);
            Ring(radius * .88f, radius * .035f, VaultTheme.Shade(VaultTheme.Brass, .45f));
            void Hub(float r, Color color) {
                pen.fillColor = color;
                pen.BeginPath();
                pen.Arc(middle, r, 0, 360);
                pen.Fill();
            }
            Hub(radius * .29f, VaultTheme.Brown);
            Hub(radius * .23f, VaultTheme.Shade(VaultTheme.Brass, -.25f));
            Hub(radius * .13f, VaultTheme.Shade(VaultTheme.Brass, .25f));
        }
    }
}
