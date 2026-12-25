using System;
using System.Collections.Generic;
using Code.InputHandling;
using SuikaScripts;
using UnityEngine;
using UnityEngine.UIElements;
using UnityEngine.InputSystem;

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
        readonly List<Image> tokens = new();
        readonly float[] sizes = new float[6];
        static readonly Color Cream = (Color)new Color32(255, 230, 182, 255);
        static readonly Color Gold = (Color)new Color32(255, 182, 65, 255);
        static readonly Color Teal = (Color)new Color32(95, 222, 213, 255);
        static readonly Color Ink = (Color)new Color32(12, 23, 42, 255);
        const float Width = 540, Height = 960;
        const float Unit = 78, Floor = 870;
        Label scoreText, info, alert, nextLabel;
        VisualElement field, guide;
        Image next;
        int used, page, previousScore = -1, previousCombos = -1;
        int previousBest;
        float scale, messageUntil;
        string message;
        uint practiceSeed;

        public VaultView(VisualElement root, VaultProfile data, SuikaGameConfig config) {
            Root = root;
            profile = data;
            rules = config;
            root.Clear();
            root.style.flexGrow = 1;
            root.style.backgroundColor = (Color)new Color32(5, 11, 22, 255);
            root.Add(frame);
            Box(frame, 0, 0, Width, Height);
            frame.style.backgroundImage = Resources.Load<Texture2D>("NightVault");
            frame.style.unityFontStyleAndWeight = FontStyle.Bold;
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

        public void Resize() {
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

        static void Box(VisualElement element, float x, float y, float w, float h) {
            element.style.position = Position.Absolute;
            element.style.left = x;
            element.style.top = y;
            element.style.width = w;
            element.style.height = h;
        }

        static void Round(VisualElement element, float radius) {
            var style = element.style;
            style.borderTopLeftRadius = style.borderTopRightRadius =
                style.borderBottomLeftRadius = style.borderBottomRightRadius = radius;
        }

        Label Text(string value, float y, int size = 24, Color? color = null, float height = 48) {
            var label = new Label(value) { pickingMode = PickingMode.Ignore };
            Box(label, 24, y, 492, height);
            label.style.fontSize = size;
            label.style.color = color ?? Cream;
            label.style.unityTextAlign = TextAnchor.MiddleCenter;
            label.style.whiteSpace = WhiteSpace.Normal;
            frame.Add(label);
            return label;
        }

        Button ActionButton(string title, float y, Action action, bool primary = false) {
            var button = new Button(action) { text = title };
            Box(button, 60, y, 420, 64);
            button.style.backgroundColor = primary ? Gold : (Color)new Color32(32, 54, 77, 255);
            button.style.color = primary ? Ink : Cream;
            button.style.fontSize = 23;
            Round(button, 15);
            button.RegisterCallback<PointerEnterEvent>(_ => button.style.opacity = 0.83f);
            button.RegisterCallback<PointerLeaveEvent>(_ => button.style.opacity = 1);
            frame.Add(button);
            return button;
        }

        void Clear() {
            page++;
            frame.Clear();
            tokens.Clear();
            used = 0;
        }

        public void Home() {
            Clear();
            Text("N I G H T   V A U L T", 87, 20, Teal);
            Text("MONEY WAZOO", 145, 55, Gold, 80);
            for (int i = 0; i < 6; i++)
                Token(frame, i, 85 + i * 74, 290, 64);
            Text($"BEST   {profile.best:N0}      •      BANK   {profile.balance:N0}", 350, 22);
            Text($"{profile.shards} credit shards" + (profile.badge ? "   /   Wombo Combo" : ""), 396, 20, Teal);
            ActionButton("Play casual", 476, Casual, true);
            ActionButton("Duels", 556, Duels);
            ActionButton("Leaderboard", 636, () => Rankings(0));
            ActionButton("Upgrades & controls", 716, Settings);
            Text(profile.Online ? "Online" : "Offline play", 806, 18, Teal);
        }

        void Casual() {
            Start = new Request { seed = practiceSeed == 0 ? (uint)UnityEngine.Random.Range(1, int.MaxValue) : practiceSeed };
        }

        void ApplyControls() {
            GameInput.Motion = profile.motion;
            GameInput.ApplyAccelerometerSettings(0.1f, profile.sensitivity, 0.55f, profile.invert);
        }

        void Settings() {
            Clear();
            Text("Upgrades & controls", 58, 34, Gold);
            Text($"CASUAL   /   {profile.shards} credit shards", 128, 21, Teal);
            Upgrade("Preview next coin", 190, rules.PreviewCost, profile.preview, () => profile.preview = true);
            if (profile.fast)
                ActionButton(profile.fastEnabled ? "Fast drops   /   On" : "Fast drops   /   Off", 268, () => {
                    profile.fastEnabled = !profile.fastEnabled;
                    StoreSettings();
                });
            else
                Upgrade("Fast drops", 268, rules.FastDropCost, false, () => {
                    profile.fast = profile.fastEnabled = true;
                });
            Text("Duels always use preview and standard speed.", 344, 18);
            ActionButton(profile.motion ? "Tilt and shake   /   On" : "Tilt and shake   /   Off", 406, () => {
                profile.motion = !profile.motion;
                StoreSettings();
            });
            ActionButton(profile.invert ? "Tilt   /   Inverted" : "Tilt   /   Normal", 484, () => {
                profile.invert = !profile.invert;
                StoreSettings();
            });
            ActionButton("Tilt range   /   " + profile.sensitivity.ToString("0.0"), 562, () => {
                profile.sensitivity = profile.sensitivity >= 0.9f ? 0.3f : profile.sensitivity + 0.2f;
                StoreSettings();
            });
            var seed = new TextField("Casual seed") { value = practiceSeed.ToString(), maxLength = 10 };
            seed.style.fontSize = 21;
            seed.style.color = Cream;
            Box(seed, 64, 665, 412, 50);
            seed.RegisterValueChangedCallback(e => uint.TryParse(e.newValue, out practiceSeed));
            frame.Add(seed);
            Text("0 selects a new sequence each run.", 720, 18, Teal);
            ActionButton("Back", 800, Home);
        }

        void StoreSettings() {
            profile.Save();
            ApplyControls();
            Settings();
        }

        void Upgrade(string name, int y, int cost, bool owned, Action buy) {
            var button = ActionButton(name + (owned ? "   /   Owned" : $"   /   {cost} shards"), y, () => {
                if (profile.shards < cost) return;
                profile.shards -= cost;
                buy();
                StoreSettings();
            });
            button.SetEnabled(!owned && profile.shards >= cost);
        }

        static readonly Vector2[] Centers = {
            new(262, 249), new(766, 249), new(1272, 249),
            new(260, 758), new(764, 758), new(1271, 758)
        };

        void Face(Image image, int tier) {
            var center = Centers[tier];
            float radius = tier < 3 ? 231 : 239;
            image.uv = new Rect((center.x - radius) / 1536, 1 - (center.y + radius) / 1024,
                radius * 2 / 1536, radius * 2 / 1024);
        }

        Image Token(VisualElement parent, int tier, float x, float y, float size) {
            var image = new Image { image = atlas, scaleMode = ScaleMode.StretchToFill, pickingMode = PickingMode.Ignore };
            Face(image, tier);
            Box(image, x - size / 2, y - size / 2, size, size);
            Round(image, size / 2);
            image.style.overflow = Overflow.Hidden;
            parent.Add(image);
            return image;
        }

        public void Play() {
            Clear();
            previousScore = previousCombos = -1;
            message = "";
            scoreText = Text("", 37, 23, Gold);
            Box(scoreText, 10, 37, 415, 45);
            info = Text("", 83, 17, Cream);
            Box(info, 10, 82, 415, 38);
            next = Token(frame, 0, 455, 78, 54);
            nextLabel = Text("NEXT", 0, 14, Teal);
            Box(nextLabel, 410, 24, 90, 25);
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
            guide = new VisualElement { pickingMode = PickingMode.Ignore };
            field.Add(guide);
            for (int i = 0; i < 30; i++) {
                var dot = new VisualElement { pickingMode = PickingMode.Ignore };
                Box(dot, 0, 23 * i, 4, 6);
                dot.style.backgroundColor = Teal;
                Round(dot, 2);
                guide.Add(dot);
            }
            for (int i = 0; i < 16; i++) {
                var dash = new VisualElement { pickingMode = PickingMode.Ignore };
                Box(dash, 95 + 22 * i, Floor - 6.4f * Unit, 13, 4);
                dash.style.backgroundColor = (Color)new Color32(233, 88, 69, 255);
                field.Add(dash);
            }
            foreach (float x in new[] { 89f, 446f }) {
                var edge = new VisualElement { pickingMode = PickingMode.Ignore };
                Box(edge, x, 320, 5, 553);
                edge.style.backgroundColor = Gold;
                field.Add(edge);
            }
            var floor = new VisualElement { pickingMode = PickingMode.Ignore };
            Box(floor, 89, Floor, 362, 5);
            floor.style.backgroundColor = Gold;
            field.Add(floor);
            alert = Text("", 235, 18, Gold);
            var quit = ActionButton("Leave", 892, () => Leave = true);
            Box(quit, 38, 892, 125, 48);
            quit.focusable = false;
            var calibrate = ActionButton("Center", 892, GameInput.Calibrate);
            Box(calibrate, 372, 892, 125, 48);
            calibrate.focusable = false;
        }

        public void SetSize(byte tier, float size) => sizes[tier] = size;

        public void BeginFrame(SuikaGameConfig config, VaultRun run, int score, float x, bool ready) {
            used = 0;
            playedSeed = config.Seed;
            if (previousScore != score || previousCombos != run.Combos || previousBest != profile.best) {
                scoreText.text = $"SCORE  {score:N0}     BEST  {profile.best:N0}";
                info.text = (run.Competitive ? (run.Target >= 0 ? $"Target {run.Target}" : "Duel") : "Casual") +
                    $"    /    {run.Combos} combos    /    {run.Drops} drops";
                if (previousCombos >= 0 && run.Combos > previousCombos) {
                    message = $"Combo!   +{rules.ShardsPerCombo} shard";
                    messageUntil = Time.unscaledTime + 1.5f;
                }
                previousBest = profile.best;
                previousScore = score;
                previousCombos = run.Combos;
            }
            if (run.Drops == 0)
                alert.text = Application.isMobilePlatform ?
                    (profile.motion ? "Tilt or drag · shake or release" : "Drag to aim · release to drop") :
                    "A / D + Space   or   point + click";
            else alert.text = Time.unscaledTime < messageUntil ? message : "";
            next.visible = run.Preview;
            nextLabel.text = run.Preview ? "NEXT" : "";
            Face(next, DropperSpawnSequenceService.GetTier(config.Seed, config.NextSpawnIndex + 1, config.SpawnTierCount));
            guide.visible = ready;
            Box(guide, Width / 2 + x * Unit - 2, 210, 4, 650);
            if (ready) {
                byte tier = DropperSpawnSequenceService.GetTier(config.Seed, config.NextSpawnIndex, config.SpawnTierCount);
                Piece(tier, x, 9.5f, sizes[tier], false);
            }
            if (Keyboard.current?.escapeKey.wasPressedThisFrame == true) Leave = true;
        }

        public void Piece(byte tier, float x, float y, float diameter, bool warning) {
            float size = diameter * Unit;
            if (used == tokens.Count) tokens.Add(Token(field, tier, 0, 0, size));
            var token = tokens[used++];
            token.visible = true;
            Face(token, tier);
            Box(token, Width / 2 + x * Unit - size / 2, Floor - (y - 0.5f) * Unit - size / 2, size, size);
            Round(token, size / 2);
            token.tintColor = warning && Mathf.Sin(Time.time * 16) > 0 ? Color.red : Color.white;
        }

        public void EndFrame(float countdown) {
            if (countdown < float.PositiveInfinity)
                alert.text = $"Overflow in {Mathf.Max(1, Mathf.CeilToInt(countdown))} s";
            for (int i = used; i < tokens.Count; i++) tokens[i].visible = false;
        }

        public void Results(VaultRun run, int score, string matchId) {
            Clear();
            Text("VAULT FULL", 99, 38, Gold);
            Text(score.ToString("N0"), 175, 68, Cream, 92);
            Text($"Best   {profile.best:N0}      /      Bank   {profile.balance:N0}", 280, 22, Teal);
            Text($"{run.Drops} drops   +   {run.Merges} merges     {score - run.CashOut}", 365);
            Text($"Cash-out     +{run.CashOut}", 422);
            Text($"{run.Combos} combos     +{run.Combos * rules.ShardsPerCombo} shards", 480);
            if (run.Combos >= rules.BadgeCombos) Text("WOMBO COMBO", 534, 24, Gold);
            Text(!string.IsNullOrEmpty(matchId) ? "Check Duels for settlement" :
                run.Competitive ? score > run.Target ? "Target beaten!" : score == run.Target ? "Tie" : "Below target" :
                run.FastDrop ? "Fast drop · local score" : "Seed   " + playedSeed, 610, 22, Teal);
            ActionButton("Play casual", 708, Casual, true);
            ActionButton("Main menu", 790, Home);
        }

        uint playedSeed;
    }
}
