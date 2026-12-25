using System;
using System.Collections.Generic;
using Code.InputHandling;
using Suika.Scripts.Core;
using SuikaScripts;
using Unity.Entities;
using UnityEngine;
using UnityEngine.UIElements;
using UnityEngine.InputSystem;
using static Suika.UI.VaultTheme;

namespace Suika.UI
{
    internal sealed partial class VaultView
    {
        public sealed class Request
        {
            public uint seed;
            public bool competitive;
            public int target;
            public string id;
        }

        public VisualElement Root { get; }
        public Request Start;
        public bool Leave;

        readonly VisualElement frame = new();
        readonly VaultProfile profile;
        readonly SuikaGameConfig rules;
        readonly Texture2D atlas = Resources.Load<Texture2D>("VaultTokens");
        readonly List<VaultToken> tokens = new();
        readonly List<Action> tickers = new();
        readonly Dictionary<Entity, float> births = new();
        readonly float[] sizes = new float[6];
        static readonly Color Soft = new Color32(214, 200, 246, 255);
        const float Width = 540, Height = 960;
        const float Unit = 78, Floor = 870, LossLine = Floor - 6.4f * Unit;
        const float HeldHeight = 9.5f;
        Label scoreText, bestText, comboText, alert;
        VisualElement field, guide, comboFill;
        VaultToken next, held;
        int used, page, shownScore = -1, previousCombos = -1, previousBest;
        float scale, messageUntil, scoreRoll, aimX, landing;
        string message;
        uint practiceSeed, playedSeed;

        public VaultView(VisualElement root, VaultProfile data, SuikaGameConfig config) {
            Root = root;
            profile = data;
            rules = config;
            root.Clear();
            root.style.flexGrow = 1;
            root.Add(new VaultSky());
            root.Add(frame);
            Box(frame, 0, 0, Width, Height);
            ApplyControls();
            Resize();
            Home();
            _ = profile.Sync();
            RefreshBest();
        }

        async void RefreshBest() {
            int ticket = page;
            int old = profile.best;
            await profile.RefreshBest();
            if (page == ticket && old != profile.best) Home();
        }

        /// <summary>Fits the portrait frame to the safe area and advances page animations.</summary>
        public void Resize() {
            for (int i = 0; i < tickers.Count; i++) tickers[i]();
            var bounds = Root.contentRect;
            if (!(bounds.width > 0 && bounds.height > 0)) return;
            var safe = Screen.safeArea;
            float factor = Mathf.Min(bounds.width * safe.width / Screen.width / Width,
                bounds.height * safe.height / Screen.height / Height);
            if (factor <= 0) return;
            if (!Mathf.Approximately(scale, factor)) {
                scale = factor;
                frame.style.scale = new Scale(new Vector3(scale, scale, 1));
            }
            frame.style.left = bounds.width * safe.center.x / Screen.width - Width / 2;
            frame.style.top = bounds.height * (1 - safe.center.y / Screen.height) - Height / 2;
        }

        Label Text(string value, float y, int size = 24, Color? color = null, float height = 48) {
            var label = new Label(value) { pickingMode = PickingMode.Ignore };
            Box(label, 34, y, 472, height);
            label.style.fontSize = size;
            label.style.color = color ?? Cream;
            label.style.unityTextAlign = TextAnchor.MiddleCenter;
            label.style.whiteSpace = WhiteSpace.Normal;
            frame.Add(label);
            return label;
        }

        Label Heading(string value, float y, int size, float height) {
            var label = Text(value, y, size, Gold, height);
            Outline(label, size / 24f, Brown);
            return label;
        }

        static string Shards(int count) => count == 1 ? "1 shard" : $"{count} shards";

        Button ActionButton(string title, float y, Action action, bool primary = false) {
            var button = new VaultButton(action, title, primary ? Green : Blue, primary ? 26 : 22);
            Box(button, 60, y, 420, 64);
            frame.Add(button);
            return button;
        }

        VaultToken Token(VisualElement parent, int tier, float x, float y, float size) {
            var token = new VaultToken(atlas);
            token.Face(tier, size);
            token.Place(x, y);
            parent.Add(token);
            return token;
        }

        void Clear() {
            page++;
            frame.Clear();
            tokens.Clear();
            tickers.Clear();
            births.Clear();
            ResetEffects();
            used = 0;
        }

        /// <summary>Clears the frame and draws the shared card and ribbon behind a sub page.</summary>
        void Page(string title) {
            Clear();
            var card = Plate(Navy, 34);
            Box(card, 18, 76, 504, 830);
            frame.Add(card);
            var ribbon = Plate(Violet, 24);
            Box(ribbon, 54, 38, 432, 78);
            frame.Add(ribbon);
            Heading(title, 46, 32, 56);
        }

        void Pill(float x, float width, int tier, string value) {
            var pill = Plate(Navy, 25);
            Box(pill, x, 26, width, 54);
            frame.Add(pill);
            Token(frame, tier, x + 25, 51, 54);
            var label = Text(value, 26, 22, Cream, 48);
            Box(label, x + 50, 26, width - 58, 48);
        }

        void Tile(string title, int tier, Color color, float x, Action action) {
            var tile = new VaultButton(action, title, color, 19);
            Box(tile, x, 736, 156, 124);
            Inset(tile.Caption, 2, 72, 2, 4);
            Token(tile.Caption.parent, tier, 75, 42, 66);
            frame.Add(tile);
        }

        public void Home() {
            Clear();
            Pill(20, 214, 2, profile.balance.ToString("N0"));
            Pill(246, 122, 3, profile.shards.ToString("N0"));
            if (GameSystemLocator.TryGet<GameManagerUGS>(out var manager)) {
                var account = new VaultButton(() => _ = manager.RequestLoadMainMenu(), "Account", Violet, 19);
                Box(account, 398, 24, 122, 56);
                frame.Add(account);
            }

            Heading("MONEY", 100, 82, 96).style.rotate = new Rotate(-4);
            Heading("WAZOO", 178, 104, 118).style.rotate = new Rotate(-4);
            var ribbon = Plate(Violet, 18);
            Box(ribbon, 140, 304, 260, 52);
            frame.Add(ribbon);
            Outline(Text("NIGHT VAULT", 304, 22, Cream, 46), 1, Brown);

            Showcase();

            Outline(Text($"BEST  {profile.best:N0}" + (profile.badge ? "   •   WOMBO COMBO" : ""), 534, 24), 1, Brown);
            var play = new VaultButton(Casual, "PLAY", Green, 54);
            Box(play, 90, 592, 360, 118);
            frame.Add(play);
            tickers.Add(() => {
                float pulse = 1 + 0.025f * Mathf.Sin(Time.unscaledTime * 4);
                play.style.scale = new Scale(new Vector3(pulse, pulse, 1));
            });
            Tile("Duels", 5, Violet, 24, Duels);
            Tile("Leaderboard", 4, Blue, 192, () => Rankings(0));
            Tile("Upgrades", 3, Amber, 360, Settings);
            Outline(Text(profile.Online ? "Online" : "Playing offline", 880, 18), 1, Brown);
        }

        void Showcase() {
            var layout = new (int tier, float x, float y, float size)[] {
                (0, 82, 474, 76), (1, 458, 474, 76), (2, 148, 440, 98), (3, 392, 440, 98), (4, 212, 470, 104), (5, 316, 452, 134)
            };
            foreach (var (tier, x, y, size) in layout) {
                var token = Token(frame, tier, x, y, size);
                tickers.Add(() => {
                    float phase = Time.unscaledTime * 1.8f + tier * 1.1f;
                    token.Place(x, y + Mathf.Sin(phase) * 7, Mathf.Sin(phase * 0.7f) * 6);
                });
            }
        }

        void Casual() {
            Start = new Request { seed = practiceSeed == 0 ? (uint)UnityEngine.Random.Range(1, int.MaxValue) : practiceSeed };
        }

        void ApplyControls() {
            GameInput.Motion = profile.motion;
            GameInput.ApplyAccelerometerSettings(0.1f, profile.sensitivity, 0.55f, profile.invert);
        }

        void Settings() {
            Page("Upgrades & controls");
            Text($"{profile.shards} credit {(profile.shards == 1 ? "shard" : "shards")}", 130, 22, Soft);
            Upgrade("Preview next coin", 190, rules.PreviewCost, profile.preview, () => profile.preview = true);
            if (profile.fast)
                ActionButton(profile.fastEnabled ? "Fast drops: On" : "Fast drops: Off", 268, () => {
                    profile.fastEnabled = !profile.fastEnabled;
                    StoreSettings();
                });
            else
                Upgrade("Fast drops", 268, rules.FastDropCost, false, () => {
                    profile.fast = profile.fastEnabled = true;
                });
            Text("Duels always use preview and standard speed.", 340, 18, Soft);
            ActionButton(profile.motion ? "Tilt and shake: On" : "Tilt and shake: Off", 406, () => {
                profile.motion = !profile.motion;
                StoreSettings();
            });
            ActionButton(profile.invert ? "Tilt: Inverted" : "Tilt: Normal", 484, () => {
                profile.invert = !profile.invert;
                StoreSettings();
            });
            ActionButton("Tilt range: " + profile.sensitivity.ToString("0.0"), 562, () => {
                profile.sensitivity = profile.sensitivity >= 0.9f ? 0.3f : profile.sensitivity + 0.2f;
                StoreSettings();
            });
            var seed = new TextField("Casual seed") { value = practiceSeed.ToString(), maxLength = 10 };
            seed.style.fontSize = 21;
            seed.labelElement.style.color = Cream;
            Box(seed, 64, 658, 412, 50);
            seed.RegisterValueChangedCallback(e => uint.TryParse(e.newValue, out practiceSeed));
            frame.Add(seed);
            Text("0 selects a new sequence each run.", 712, 18, Soft);
            ActionButton("Back", 800, Home);
        }

        void StoreSettings() {
            profile.Save();
            ApplyControls();
            Settings();
        }

        void Upgrade(string name, int y, int cost, bool owned, Action buy) {
            var button = ActionButton(name + (owned ? ": Owned" : $": {Shards(cost)}"), y, () => {
                if (profile.shards < cost) return;
                profile.shards -= cost;
                buy();
                StoreSettings();
            }, !owned);
            button.SetEnabled(!owned && profile.shards >= cost);
        }

        Label Stat(string title, float x, float width) {
            var plate = Plate(Navy, 20);
            Box(plate, x, 20, width, 82);
            frame.Add(plate);
            var caption = Text(title, 0, 15, Soft);
            Box(caption, x, 27, width, 20);
            var value = Text("", 0, 32);
            Box(value, x, 46, width, 42);
            return value;
        }

        public void Play(VaultRun run) {
            Clear();
            shownScore = previousCombos = -1;
            scoreRoll = 0;
            message = "";
            scoreText = Stat("SCORE", 22, 204);
            scoreText.style.color = Gold;
            bestText = Stat(run.Competitive ? run.Target >= 0 ? "TARGET" : "DUEL" : "BEST", 236, 152);
            var locked = Stat("NEXT", 398, 120);
            locked.text = run.Preview ? "" : "Locked";
            locked.style.fontSize = 20;
            locked.style.color = Soft;
            next = Token(frame, 0, 458, 69, 44);
            next.visible = run.Preview;
            ComboMeter();

            field = new VisualElement();
            Box(field, 0, 0, Width, Height);
            frame.Add(field);
            field.RegisterCallback<PointerMoveEvent>(e => {
                if (e.pressedButtons != 0 || e.pointerType == UnityEngine.UIElements.PointerType.mouse)
                    GameInput.Point((e.localPosition.x - Width / 2) / (4 * Unit) + 0.5f, false);
            });
            field.RegisterCallback<PointerUpEvent>(e => {
                if (e.button == 0) GameInput.Point((e.localPosition.x - Width / 2) / (4 * Unit) + 0.5f, true);
            });
            Case();
            AimGuide();
            held = Token(field, 0, 0, 0, 40);
            alert = Text("", 226, 21, Cream, 60);
            Outline(alert, 1, Brown);
            BuildEffects();

            var quit = new VaultButton(() => Leave = true, "Leave", Blue, 18) { focusable = false };
            Box(quit, 40, 890, 122, 50);
            frame.Add(quit);
            var calibrate = new VaultButton(GameInput.Calibrate, "Center", Blue, 18) { focusable = false };
            Box(calibrate, 378, 890, 122, 50);
            frame.Add(calibrate);
        }

        void ComboMeter() {
            var track = Shape(Brown, 13);
            Box(track, 22, 106, 496, 26);
            frame.Add(track);
            var groove = Shape(Well, 10);
            Inset(groove, 3, 3, 3, 3);
            groove.style.overflow = Overflow.Hidden;
            track.Add(groove);
            comboFill = Shape(Amber, 10);
            Inset(comboFill, 0, 0, 0, 0);
            comboFill.style.right = StyleKeyword.Auto;
            comboFill.style.width = Length.Percent(0);
            groove.Add(comboFill);
            comboText = Text("", 104, 16, Cream, 28);
            Outline(comboText, 1, Brown);
        }

        void Case() {
            const float rim = 14, left = 94, right = 446;
            var shell = Shape(Brown, 26);
            Box(shell, left - rim - 4, LossLine - 72, right - left + rim * 2 + 8, Floor - LossLine + 72 + rim + 4);
            field.Add(shell);
            var gold = Shape(Gold, 22);
            Inset(gold, 4, 4, 4, 4);
            shell.Add(gold);
            var well = Shape(Well, 10);
            Box(well, left, LossLine - 72, right - left, Floor - LossLine + 72);
            field.Add(well);

            var line = new VisualElement { pickingMode = PickingMode.Ignore };
            Box(line, left, LossLine, right - left, 4);
            field.Add(line);
            for (int i = 0; i < 16; i++) {
                var dash = Shape(Danger, 2);
                Box(dash, 4 + 22 * i, 0, 13, 4);
                line.Add(dash);
            }
        }

        void AimGuide() {
            guide = new VisualElement { pickingMode = PickingMode.Ignore, usageHints = UsageHints.DynamicTransform };
            guide.style.overflow = Overflow.Hidden;
            Box(guide, 0, 212, 6, 0);
            field.Add(guide);
            for (int i = 0; i < 30; i++) {
                var dot = Shape(Aim, 3);
                Box(dot, 0, 22 * i, 6, 9);
                guide.Add(dot);
            }
        }

        public void SetSize(byte tier, float size) => sizes[tier] = size;

        static Vector2 ToFrame(float x, float y) => new(Width / 2 + x * Unit, Floor - (y - 0.5f) * Unit);

        public void BeginFrame(SuikaGameConfig config, VaultRun run, int score, float x, bool ready) {
            used = 0;
            playedSeed = config.Seed;
            landing = Floor;
            aimX = Width / 2 + x * Unit;
            RollScore(score);
            if (previousCombos != run.Combos || previousBest != profile.best) {
                bestText.text = run.Competitive ? run.Target >= 0 ? run.Target.ToString("N0") : "—" : profile.best.ToString("N0");
                comboText.text = run.Combos >= rules.BadgeCombos ? "WOMBO COMBO" : $"Combos  {run.Combos} / {rules.BadgeCombos}";
                comboFill.style.width = Length.Percent(100f * Mathf.Min(run.Combos, rules.BadgeCombos) / rules.BadgeCombos);
                if (previousCombos >= 0 && run.Combos > previousCombos) {
                    message = $"Combo!  +{rules.ShardsPerCombo} shard";
                    messageUntil = Time.unscaledTime + 1.5f;
                }
                previousBest = profile.best;
                previousCombos = run.Combos;
            }
            alert.style.color = Cream;
            alert.style.fontSize = 21;
            if (run.Drops == 0)
                alert.text = Application.isMobilePlatform ?
                    profile.motion ? "Tilt or drag, then shake or release" : "Drag to aim, release to drop" :
                    "A / D + Space, or point and click";
            else alert.text = Time.unscaledTime < messageUntil ? message : "";
            next.Face(DropperSpawnSequenceService.GetTier(config.Seed, config.NextSpawnIndex + 1, config.SpawnTierCount), 44);
            guide.visible = held.visible = ready;
            if (ready) {
                byte tier = DropperSpawnSequenceService.GetTier(config.Seed, config.NextSpawnIndex, config.SpawnTierCount);
                var spot = ToFrame(x, HeldHeight);
                held.Face(tier, sizes[tier] * Unit);
                held.Place(spot.x, spot.y, 0, 1 + 0.05f * Mathf.Sin(Time.unscaledTime * 6));
            }
            if (Keyboard.current?.escapeKey.wasPressedThisFrame == true) Leave = true;
        }

        void RollScore(int score) {
            scoreRoll = Mathf.MoveTowards(scoreRoll, score, Mathf.Max(12, (score - scoreRoll) * 8) * Time.unscaledDeltaTime);
            int value = Mathf.FloorToInt(scoreRoll + 0.001f);
            if (value == shownScore) return;
            shownScore = value;
            scoreText.text = value.ToString("N0");
        }

        public void Piece(Entity entity, SuikaItem item, float x, float y, float diameter, float degrees, bool warning) {
            float size = diameter * Unit;
            if (used == tokens.Count) {
                var created = new VaultToken(atlas);
                field.Insert(field.IndexOf(guide), created);
                tokens.Add(created);
            }
            var token = tokens[used++];
            token.visible = true;
            // Give each non-mergeable burst piece a stable face as the UI pool cycles.
            int face = item.CanMerge != 0 ? item.Tier : (entity.Index % 5 == 0 ? 2 : 5);
            token.Face(face, size);
            if (!births.TryGetValue(entity, out float born)) births[entity] = born = Time.unscaledTime;
            // Only merged coins pop in, so a dropped coin never appears to change size.
            float zoom = item.ChainDepth == 0 ? 1 : 0.6f + 0.4f * Overshoot((Time.unscaledTime - born) / 0.28f);
            var spot = ToFrame(x, y);
            token.Place(spot.x, spot.y, degrees, zoom);
            token.style.unityBackgroundImageTintColor = warning && Mathf.Sin(Time.time * 16) > 0 ? Danger : Color.white;

            float side = Mathf.Abs(spot.x - aimX), radius = size / 2;
            if (side < radius) landing = Mathf.Min(landing, spot.y - Mathf.Sqrt(radius * radius - side * side));
        }

        public void EndFrame(float countdown) {
            if (countdown < float.PositiveInfinity) {
                alert.text = $"Overflow in {Mathf.Max(1, Mathf.CeilToInt(countdown))}";
                alert.style.color = Danger;
                alert.style.fontSize = 34;
            }
            for (int i = used; i < tokens.Count; i++) tokens[i].visible = false;
            guide.style.translate = new Translate(aimX - 3, 0);
            guide.style.height = Mathf.Max(0, landing - 212);
        }

        public void Results(VaultRun run, int score, string matchId, bool record) {
            Page(record ? "NEW BEST!" : "VAULT FULL");
            var total = Heading("0", 150, 84, 104);
            float began = Time.unscaledTime;
            int shown = -1;
            tickers.Add(() => {
                float t = Mathf.Clamp01((Time.unscaledTime - began) / 1.1f);
                int value = Mathf.RoundToInt(score * (1 - (1 - t) * (1 - t)));
                if (value == shown) return;
                shown = value;
                total.text = value.ToString("N0");
            });
            Text($"Best {profile.best:N0}   •   Bank {profile.balance:N0}", 262, 22, Soft);
            Line(326, 2, $"{run.Drops} drops, {run.Merges} merges", $"+{score - run.CashOut:N0}");
            Line(396, 5, "Cash-out", $"+{run.CashOut:N0}");
            Line(466, 3, $"{run.Combos} combos", $"+{Shards(run.Combos * rules.ShardsPerCombo)}");
            if (run.Combos >= rules.BadgeCombos) Heading("WOMBO COMBO", 540, 30, 50);
            Text(!string.IsNullOrEmpty(matchId) ? "Check Duels for settlement" :
                run.Competitive ? score > run.Target ? "Target beaten!" : score == run.Target ? "Tie" : "Below target" :
                run.FastDrop ? "Fast drop, local score" : "Seed " + playedSeed, 598, 21, Soft);
            var again = ActionButton("PLAY AGAIN", 676, Casual, true);
            Box(again, 60, 672, 420, 88);
            ActionButton("Home", 790, Home);
            BuildEffects();
            if (record) Celebrate();
        }

        void Line(float y, int tier, string title, string value) {
            var row = Shape(Well, 18);
            Box(row, 46, y, 448, 60);
            frame.Add(row);
            Token(frame, tier, 78, y + 30, 46);
            var name = Text(title, y, 21, Cream, 60);
            Box(name, 112, y, 230, 60);
            name.style.unityTextAlign = TextAnchor.MiddleLeft;
            var amount = Text(value, y, 23, Gold, 60);
            Box(amount, 330, y, 148, 60);
            amount.style.unityTextAlign = TextAnchor.MiddleRight;
        }
    }
}
