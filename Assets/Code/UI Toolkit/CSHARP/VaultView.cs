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
            public EndlessRun continuation;
        }

        public VisualElement Root { get; }
        public Request Start;
        public bool Leave;

        readonly VaultSky sky = new();
        readonly VisualElement frame = new();
        readonly VaultProfile profile;
        readonly SuikaGameConfig rules;
        readonly Texture2D atlas = Resources.Load<Texture2D>("VaultTokens");
        DockStage stage;
        readonly List<Action> tickers = new();
        readonly Dictionary<Entity, float> births = new();
        readonly float[] sizes = new float[6];
        static readonly Color Soft = new Color32(178, 209, 219, 255);
        const float Width = 540, Height = 960;
        const float Unit = 78, Floor = 870;
        internal const float LossLine = Floor - 6.4f * Unit, CaseFloor = Floor;
        const float HeldHeight = 9.5f;
        Label scoreText, alert;
        string hint = "", alertText = "";
        int alertKey;
        VisualElement field, guide;
        VaultToken next;
        int page;
        long shownScore;
        float scale, scoreChanged, aimX, landing, startedAt;
        public bool CashRequested;
        Button cashButton;
        readonly ScreenReader reader = new();

        public VaultView(VisualElement root, VaultProfile data, SuikaGameConfig config) {
            Root = root;
            profile = data;
            rules = config;
            root.Clear();
            root.style.flexGrow = 1;
            root.Add(sky);
            root.Add(frame);
            BuildCurtain();
            ads = RewardedAds.Create(root);
            Access.Apply(root);
            Store.Start(profile);
            GooglePlay.CheckForUpdate();
            frame.RegisterCallback<DetachFromPanelEvent>(_ => { stage?.Dispose(); stage = null; });
            Box(frame, 0, 0, Width, Height);
            ApplyControls();
            Resize();
            Home();
            EnterGame();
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
            AdvanceCut();
            ads?.Tick();
            reader.Update(Root);
            for (int i = 0; i < tickers.Count; i++) tickers[i]();
            var bounds = Root.contentRect;
            if (!(bounds.width > 0 && bounds.height > 0)) return;
            var safe = Screen.safeArea;
            float factor = Mathf.Min(bounds.width * safe.width / Screen.width / Width,
                bounds.height * safe.height / Screen.height / Height);
            if (factor <= 0) return;
            if (!Mathf.Approximately(scale, factor)) {
                scale = factor;
                frame.style.scale = cutStage.style.scale = new Scale(new Vector3(scale, scale, 1));
            }
            frame.style.left = cutStage.style.left = bounds.width * safe.center.x / Screen.width - Width / 2;
            frame.style.top = cutStage.style.top = bounds.height * (1 - safe.center.y / Screen.height) - Height / 2;
        }

        Label Text(string value, float y, int size = 24, Color? color = null, float height = 48) {
            var label = new Label(value) { pickingMode = PickingMode.Ignore };
            Box(label, 48, y, 444, height);
            Access.Size(label, size);
            label.style.color = color ?? Cream;
            label.style.unityTextAlign = TextAnchor.MiddleCenter;
            label.style.whiteSpace = WhiteSpace.Normal;
            frame.Add(label);
            return label;
        }

        Label Heading(string value, float y, int size, float height) {
            var label = Text(value, y, size, Gold, height);
            Marker(label);
            Outline(label, size / 24f, Brown);
            return label;
        }

        static string Cash(long amount) => L.Money(amount);

        Button ActionButton(string title, float y, Action action, bool primary = false) {
            var button = new VaultButton(action, title, primary ? Primary : Ocean, primary ? 26 : 22);
            Box(button, 60, y, 420, 72);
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
            CashRequested = false;
            cashButton = null;
            payoutPieces.Clear();
            frame.Clear();
            stage?.Dispose();
            stage = null;
            tickers.Clear();
            births.Clear();
            ResetEffects();

        }

        /// <summary>Clears the frame and draws the shared card and ribbon behind a sub page.</summary>
        void Page(string title, VaultSky.Scene look = VaultSky.Scene.Page) {
            Clear();
            Arrive(title, look);
            var card = new StreetPanel(StreetPanel.Style.Bill, Navy, Teal);
            Box(card, 18, 76, 504, 830);
            frame.Add(card);
            var ribbon = new StreetPanel(StreetPanel.Style.Brush, Berry, Hot);
            Box(ribbon, 48, 40, 444, 72);
            ribbon.style.rotate = new Rotate(-1.5f);
            frame.Add(ribbon);
            var heading = Heading(title.ToUpper(), 46, Mathf.Min(38, 620 / title.Length), 56);
            heading.style.color = Cream;
            heading.style.rotate = new Rotate(-1.5f);
        }

        public void Home() {
            Clear();
            Arrive("Home", VaultSky.Scene.Home);
            var wallet = new StreetPanel(StreetPanel.Style.Sticker, Navy, Gold);
            Box(wallet, 15, 23, 215, 60);
            frame.Add(wallet);
            var cash = Text("", 26, 23, Gold, 46);
            Box(cash, 18, 29, 209, 46);
            Marker(cash);
            long shown = -1;
            void UpdateWallet() {
                if (shown == profile.balance) return;
                shown = profile.balance;
                cash.text = L.F("home.cash", Cash(shown));
                Access.Size(cash, Mathf.Min(22, 279 / cash.text.Length));
            }
            UpdateWallet();
            tickers.Add(UpdateWallet);
            MailButton();
            if (GameSystemLocator.TryGet<GameManagerUGS>(out var manager)) {
                var account = new VaultButton(() => OpenAccount(manager), L.T("home.account"), Berry, 19);
                Box(account, 398, 21, 122, 64);
                frame.Add(account);
            }

            var logo = new Image {
                image = Resources.Load<Texture2D>("MoneyWazoo"),
                scaleMode = ScaleMode.ScaleToFit, pickingMode = PickingMode.Ignore
            };
            Box(logo, 22, 82, 496, 298);
            frame.Add(logo);

            var endless = ActionButton(L.T("home.endless"), 408, StartEndless, true);
            Box(endless, 46, 408, 448, 94);
            Outline(Text(L.T("home.endlessHint"), 501, 19), 1, Brown);
            var seeded = ActionButton(L.T("home.seeded"), 573, () => Turn(Duels));
            Box(seeded, 46, 573, 448, 90);
            Pulse(seeded);
            Outline(Text(L.T("home.seededHint"), 664, 19), 1, Brown);
            Tape(frame, L.T("home.tape"), 723, 30, -2, Gold, Brown, 46);
            Box(ActionButton(L.T("home.upgrades"), 0, () => Turn(Settings)), 46, 775, 216, 66);
            Box(ActionButton(L.T("home.leaderboard"), 0, () => Turn(() => Rankings(0))), 278, 775, 216, 66);
            var shop = new VaultButton(() => Turn(ShopPage), L.T("home.shop"), Ocean, 18);
            Box(shop, 24, 852, 138, 72);
            frame.Add(shop);
            var access = new VaultButton(() => Turn(AccessibilityPage), L.T("home.access"), Ocean, 18);
            Box(access, 172, 852, 236, 72);
            frame.Add(access);
            var status = Text(L.T(profile.Online ? "common.online" : "common.offline"), 928, 16, Soft, 28);
            Outline(status, 1, Brown);
            if (!Application.isMobilePlatform) {
                var exit = new VaultButton(QuitGame, L.T("home.exit"), Ocean, 18);
                Box(exit, 418, 852, 98, 72);
                frame.Add(exit);
            }
        }

        void StartEndless() => Go(Cut.Doors, Endless, EndlessScene(1), 1.15f);

        void Endless() {
            Start = new Request { seed = (uint)UnityEngine.Random.Range(1, int.MaxValue) };
        }

        void ApplyControls() {
            GameInput.Motion = profile.motion;
            GameInput.ApplyAccelerometerSettings(0.1f, profile.sensitivity, 0.55f, profile.invert);
        }

        void Settings() {
            Page(L.T("settings.title"));
            Text(L.F("common.available", Cash(profile.balance)), 130, 22, Spray);
            Upgrade(L.T("settings.preview"), 190, rules.PreviewCost, profile.preview, () => profile.preview = true);
            if (profile.fast)
                ActionButton(L.T(profile.fastEnabled ? "settings.fastOn" : "settings.fastOff"), 268, () => {
                    profile.fastEnabled = !profile.fastEnabled;
                    StoreSettings();
                });
            else
                Upgrade(L.T("settings.fast"), 268, rules.FastDropCost, false, () => {
                    profile.fast = profile.fastEnabled = true;
                });
            Text(L.T("settings.seededNote"), 340, 18, Soft);
            ActionButton(L.T(profile.motion ? "settings.tiltOn" : "settings.tiltOff"), 406, () => {
                profile.motion = !profile.motion;
                StoreSettings();
            });
            ActionButton(L.T(profile.invert ? "settings.tiltInverted" : "settings.tiltNormal"), 484, () => {
                profile.invert = !profile.invert;
                StoreSettings();
            });
            ActionButton(L.F("settings.tiltRange", profile.sensitivity.ToString("0.0")), 562, () => {
                profile.sensitivity = profile.sensitivity >= 0.9f ? 0.3f : profile.sensitivity + 0.2f;
                StoreSettings();
            });
            ActionButton(L.T(profile.calm ? "settings.printCalm" : "settings.printFull"), 640, () => {
                profile.calm = !profile.calm;
                StoreSettings();
            });
            Text(L.T("settings.note"), 716, 18, Soft, 60);
            ActionButton(L.T("common.back"), 800, () => Back(Home));
        }

        void StoreSettings() {
            profile.Save();
            ApplyControls();
            Settings();
        }

        void Upgrade(string name, int y, int cost, bool owned, Action buy) {
            VaultButton button = null;
            button = (VaultButton)ActionButton(owned ? L.F("settings.owned", name) : L.F("settings.price", name, Cash(cost)), y, () => {
                if (profile.balance < cost) {
                    button.Deny(L.F("settings.need", Cash(cost - profile.balance)));
                    return;
                }
                profile.balance -= cost;
                buy();
                StoreSettings();
                BuildEffects();
                Burst(new Vector2(Width / 2, y + 32), 36, 420);
                Shout(L.T("settings.copped"), y + 32, Gold);
                Haptics.Medium();
            }, !owned && profile.balance >= cost);
            button.SetEnabled(!owned);
        }

        public void Play(VaultRun run, EndlessRun endless) {
            Clear();
            Arrive("Play", VaultSky.Scene.Page);
            stage = new DockStage(frame) { Calm = profile.calm || !Access.Flashing };
            if (!run.Competitive) ads?.Load();
            startedAt = Time.time;
            shownScore = -1;
            scoreChanged = -1;
            scoreText = Heading("0", 10, 100, 126);
            scoreText.name = "TotalScore";
            scoreText.style.whiteSpace = WhiteSpace.NoWrap;
            Outline(scoreText, 5, Brown);
            beatTarget = false;
            if (run.Competitive) {
                targetHint = Text(run.Target >= 0 ? L.F("play.beat", run.Target.ToString("N0")) : L.T("play.fresh"), 126, 19, Spray, 36);
                Outline(targetHint, 1.5f, Brown);
            }
            else {
                var status = Text(L.F("play.round", endless.Round), 126, 18, Spray, 36);
                Outline(status, 1.5f, Brown);
            }
            BuildGain();
            next = null;
            if (run.Preview) {
                next = Token(frame, 0, 480, 66, 52);
                var caption = Text(L.T("play.next"), 96, 14, Cream, 22);
                Box(caption, 433, 96, 94, 22);
                Outline(caption, 1, Brown);
            }

            field = new VisualElement();
            Box(field, 0, 0, Width, Height);
            frame.Add(field);
            field.RegisterCallback<PointerMoveEvent>(e => {
                if (e.pressedButtons != 0 || e.pointerType == UnityEngine.UIElements.PointerType.mouse)
                    GameInput.Point((e.localPosition.x - Width / 2) / (4 * Unit) + 0.5f, false);
            });
            field.RegisterCallback<PointerUpEvent>(e => {
                if (e.button != 0) return;
                Haptics.Light();
                GameInput.Point((e.localPosition.x - Width / 2) / (4 * Unit) + 0.5f, true);
            });
            Case();
            AimGuide();

            alert = Text("", 226, 21, Cream, 60);
            Outline(alert, 1, Brown);
            BuildEffects();

            var quit = new VaultButton(() => Leave = true, L.T(run.Competitive ? "play.leave" : "play.forfeit"), Ocean, 18) { focusable = false };
            Box(quit, 24, 880, 110, 72);
            frame.Add(quit);
            if (!run.Competitive) {
                cashButton = new VaultButton(() => CashRequested = true, L.T("play.cashOut"), Primary, 25) { focusable = false };
                Box(cashButton, 150, 880, 240, 74);
                cashButton.SetEnabled(false);
                frame.Add(cashButton);
                if (endless.Round > 1) AnnounceUpgrade(endless);
            }
            if (profile.motion && Application.isMobilePlatform) {
                var calibrate = new VaultButton(GameInput.Calibrate, L.T("play.center"), Ocean, 18) { focusable = false };
                Box(calibrate, 406, 880, 110, 72);
                frame.Add(calibrate);
            }
        }

        VisualElement laserGlow;
        void Case() {
            // The beam and the two 3D emitters share the exact overflow height.
            void Beam(float height, Color color) {
                var strip = Shape(color, 0);
                strip.pickingMode = PickingMode.Ignore;
                Box(strip, 94, LossLine - height/2, 352, height);
                field.Add(strip);
                laserGlow ??= strip;
            }
            laserGlow = null;
            Beam(12, new Color(1,.025f,.1f,.32f));
            Beam(4, new Color(1,.025f,.16f,.78f));
            Beam(1.5f, new Color(1,.82f,.82f,1));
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

        public void BeginFrame(SuikaGameConfig config, VaultRun run, float x, bool ready) {
            landing = Floor;
            aimX = Width / 2 + x * Unit;
            payoutPieces.Clear();
            sprayLeft = run.SprayLeft;
            hint = run.Drops != 0 ? "" : L.T(!Application.isMobilePlatform ? "play.hintDesktop" :
                profile.motion ? "play.hintTilt" : "play.hintDrag");
            next?.Face(DropperSpawnSequenceService.GetTier(config.Seed, config.NextSpawnIndex + 1, config.SpawnTierCount), 52);
            stage.Begin(aimX);
            guide.visible = ready;
            if (ready) {
                byte tier = DropperSpawnSequenceService.GetTier(config.Seed, config.NextSpawnIndex, config.SpawnTierCount);
                var spot = ToFrame(x, HeldHeight);
                stage.Piece(tier, spot, sizes[tier] * Unit, 0, false, 0, Color.white, true);
            }
            if (Keyboard.current?.escapeKey.wasPressedThisFrame == true) Leave = true;
        }

        // Show the actual total immediately. Only the lettering pulses.
        void ShowScore(long score) {
            if (shownScore != score) {
                if (shownScore >= 0) scoreChanged = Time.unscaledTime;
                if (shownScore >= 0 && score > shownScore) Gain(score - shownScore);
                shownScore = score;
                scoreText.text = cashButton == null ? score.ToString("N0") : Cash(score);
                Access.Size(scoreText, Mathf.Min(100, 540 / scoreText.text.Length));
            }
            float t = Mathf.Clamp01((Time.unscaledTime - scoreChanged) / .24f);
            float hit = Access.Motion && Access.Flashing ? Mathf.Sin(t * Mathf.PI) : 0;
            float pulse = 1 + .13f * hit;
            scoreText.style.scale = new Scale(new Vector3(pulse, pulse, 1));
            scoreText.style.rotate = new Rotate(-3 * hit);
            scoreText.style.color = Color.Lerp(Gold, Color.white, hit);
            AdvanceGain();
        }

        public void Piece(Entity entity, SuikaItem item, float x, float y, float diameter, float degrees, bool warning, bool capture) {
            // Invalid transforms can otherwise poison the aim guide and the payout animation.
            if (!float.IsFinite(x) || !float.IsFinite(y) || !float.IsFinite(diameter)) return;
            if (!float.IsFinite(degrees)) degrees = 0;
            float size = diameter * Unit;
            // Give each non-mergeable burst piece a stable face as the UI pool cycles.
            int face = item.CanMerge != 0 ? item.Tier : (entity.Index % 5 == 0 ? 2 : 5);
            // Only merged coins pop in, so a dropped coin never appears to change size.
            float zoom = 1;
            if (item.ChainDepth != 0) {
                if (!births.TryGetValue(entity, out float born)) births[entity] = born = Time.unscaledTime;
                zoom = 0.6f + 0.4f * Overshoot((Time.unscaledTime - born) / 0.28f);
            }
            var spot = ToFrame(x, y);
            if (capture) payoutPieces.Add(new PayoutPiece(face, spot, size, degrees, item.CanMerge == 0, item.ChainDepth));
            var tint = warning && (!Access.Flashing || Mathf.Sin(Time.time * 16) > 0) ? Danger : Color.white;
            stage.Piece(face, spot, size * Mathf.Min(1, zoom), degrees, item.CanMerge == 0,
                item.ChainDepth, tint);

            float side = Mathf.Abs(spot.x - aimX), radius = size / 2;
            if (item.CanMerge != 0 && side < radius) landing = Mathf.Min(landing, spot.y - Mathf.Sqrt(radius * radius - side * side));
        }

        public void EndFrame(float countdown, long total, VaultRun run, EndlessRun endless) {
            if (run.Competitive) TargetCue(run.Target, (int)total);
            ShowScore(total);
            if (cashButton != null && cashButton.enabledSelf != endless.CanStop(total))
                cashButton.SetEnabled(endless.CanStop(total));
            // The printed well behind the board pulses, so it stays off without flashing.
            stage.Danger = Access.Flashing && countdown < float.PositiveInfinity;
            stage.Spraying = Access.Flashing && sprayLeft > 0;
            laserGlow.style.opacity = countdown >= float.PositiveInfinity ? .24f
                : Access.Flashing ? .62f + .38f * Mathf.Sin(Time.unscaledTime * 17) : 1;
            alert.style.translate = new Translate(countdown < float.PositiveInfinity && Access.Shake
                ? 4 * Mathf.Sin(Time.unscaledTime * 38) : 0, 0);
            Alert(countdown);
            stage.End();
            guide.style.translate = new Translate(aimX - 3, 0);
            guide.style.height = Mathf.Max(0, landing - 212);
        }

        // Format only when the shown number changes, so an active warning doesn't allocate every frame.
        void Alert(float countdown) {
            bool overflow = countdown < float.PositiveInfinity, combo = !overflow && sprayLeft > 0;
            int key = overflow ? -Mathf.Max(1, Mathf.CeilToInt(countdown)) : combo ? Mathf.CeilToInt(sprayLeft * 10) : 0;
            if (key != alertKey) {
                alertKey = key;
                if (overflow) Haptics.Medium();
                alertText = overflow ? L.F("play.overflowIn", -key)
                    : combo ? L.F("play.womboTimer", (key / 10f).ToString("0.0")) : "";
            }
            alert.text = key == 0 ? hint : alertText;
            alert.style.color = overflow ? Danger : combo ? Gold : Cream;
            Access.Size(alert, key == 0 ? 21 : 34);
        }

        public void Results(VaultRun run, int score, string matchId, EndlessRun salvage) {
            // The clock stops when the coin overflows, not when the doors reopen.
            int seconds = Mathf.Max(0, Mathf.FloorToInt(Time.time - startedAt));
            Haptics.Heavy();
            Go(Cut.Alarm, () => {
                    if (salvage != null) OfferSalvage(salvage, () => ShowResults(run, score, matchId, seconds));
                    else ShowResults(run, score, matchId, seconds);
                },
                AlarmScene(L.T(run.Competitive ? "results.timeUp" : "results.overflow")), .95f);
        }

        void ShowResults(VaultRun run, int score, string matchId, int seconds) {
            Page(L.T(run.Competitive ? "results.matchOver" : "results.overflowTitle"), VaultSky.Scene.Bust);
            if (run.Competitive) {
                SeededResults(score, run.Target, matchId, seconds);
            } else {
                Heading(Cash(0), 230, 92, 120);
                Text(L.T("results.collected"), 356, 20, Soft);
                Text(L.T("results.over"), 433, 22, Cream, 100);
                ActionButton(L.T("results.again"), 653, StartEndless, true);
                BuildEffects();
                Stamp(L.T("results.busted"), 146, Danger);
            }
            ActionButton(L.T("common.home"), 757, () => Back(Home));
        }
    }
}
