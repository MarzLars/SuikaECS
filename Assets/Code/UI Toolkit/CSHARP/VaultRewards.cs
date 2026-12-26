using System;
using UnityEngine;
using UnityEngine.UIElements;
using static Suika.UI.VaultTheme;

namespace Suika.UI
{
    internal sealed partial class VaultView
    {
        Label targetHint;
        bool beatTarget;

        void Pulse(VisualElement item) {
            tickers.Add(() => {
                if (!item.enabledSelf) return;
                float scale = 1 + .026f * Mathf.Sin(Time.unscaledTime * 4);
                item.style.scale = new Scale(new Vector3(scale, scale, 1));
            });
        }

        void MailButton() {
            var button = new VaultButton(() => Turn(PostBox), "PostBox", Ocean, 17);
            Box(button, 243, 23, 145, 60);
            frame.Add(button);
            Inset(button.Caption, 40, 0, 0, 0);
            var icon = new Image { image = Resources.Load<Texture2D>("PostBox"), pickingMode = PickingMode.Ignore };
            Box(icon, 5, 8, 39, 33);
            button.Caption.parent.Add(icon);
            var badge = Shape(Hot, 16);
            Box(badge, 358, 9, 36, 31);
            Border(badge, 2, Cream);
            frame.Add(badge);
            var count = new Label { pickingMode = PickingMode.Ignore };
            Inset(count, 0, 0, 0, 0);
            count.style.unityTextAlign = TextAnchor.MiddleCenter;
            count.style.fontSize = 16;
            count.style.color = Color.white;
            badge.Add(count);
            float checkAt = -1;
            int shown = -1;
            void UpdateMail() {
                if (profile.Online && Time.unscaledTime >= checkAt) {
                    checkAt = Time.unscaledTime + 45;
                    _ = profile.RefreshMail(rules.RulesVersion);
                }
                int n = profile.mail.Length;
                if (shown != n) {
                    shown = n;
                    badge.visible = n > 0;
                    count.text = n > 99 ? "99+" : n.ToString();
                }
                icon.style.rotate = new Rotate(n > 0 ? 10 * Mathf.Sin(Time.unscaledTime * 6) : 0);
            }
            UpdateMail();
            tickers.Add(UpdateMail);
            Pulse(badge);
        }

        async void PostBox() {
            if (!OnlinePage("PostBox", VaultSky.Scene.Page)) return;
            int ticket = page;
            var status = Text("Checking your defenses…", 128, 20, Soft, 60);
            ActionButton("Refresh", 733, () => Turn(PostBox));
            await profile.RefreshMail(rules.RulesVersion);
            if (ticket != page) return;
            if (profile.mailUnavailable) {
                status.text = "Could not sync. Refresh to retry.";
                return;
            }
            if (profile.mail.Length == 0) {
                status.text = "You're all caught up!";
                var icon = new Image { image = Resources.Load<Texture2D>("PostBox"), pickingMode = PickingMode.Ignore };
                Box(icon, 186, 225, 168, 140);
                frame.Add(icon);
                Text("When another player loses to your published score, collect 1.5x that score here, plus its tier bonus.", 390, 22, Cream, 145);
                Pulse(ActionButton("FIND A RIVAL", 578, () => Turn(Duels), true));
                return;
            }
            status.text = "You held the lead! Tap a reward to collect.";
            var list = ListArea(204, 500);
            foreach (var letter in profile.mail) {
                var row = new VaultButton(() => Turn(() => Collect(letter)),
                    $"{letter.mine:N0} vs {letter.theirs:N0}    •    {ScoreTier.All[ScoreTier.Of(letter.mine)].Name}\nCLAIM   +{Cash(letter.bonus)}", Primary, 21);
                row.style.height = 94;
                row.style.marginBottom = 12;
                row.style.flexShrink = 0;
                list.Add(row);
            }
        }

        async void Collect(VaultMatch letter) {
            Page("PostBox");
            int ticket = page;
            var status = Text("Collecting reward…", 400, 23, Cream, 90);
            try {
                long paid = await profile.Claim(letter.id, rules.RulesVersion);
                if (ticket != page) return;
                if (paid > 0) {
                    sky.Look = VaultSky.Scene.Win;
                    status.text = "CASH ADDED";
                    status.style.color = Spray;
                    var bill = new Image { image = Resources.Load<Texture2D>("CashBill"), pickingMode = PickingMode.Ignore };
                    Box(bill, 150, 166, 240, 120);
                    frame.Add(bill);
                    Pulse(bill);
                    Heading("+" + Cash(paid), 309, 58, 85);
                    Text("Wallet   " + Cash(profile.balance), 499, 23);
                    BuildEffects();
                    Celebrate();
                } else status.text = "Already collected.";
            }
            catch (Exception ex) {
                Debug.LogWarning(ex.Message);
                if (ticket != page) return;
                status.text = "Collection pending. Reopen PostBox to retry.";
            }
            ActionButton("POSTBOX", 640, () => Turn(PostBox), true);
            ActionButton("Home", 740, () => Back(Home));
        }

        void TargetCue(int target, int score) {
            if (beatTarget || target < 0 || score <= target) return;
            beatTarget = true;
            targetHint.text = "2x CASH LOCKED IN";
            targetHint.style.color = Gold;
            Pulse(targetHint);
            Burst(new Vector2(270, 137), 20, 160);
        }

        void SeededResults(int score, int target, string matchId, int seconds) {
            bool won = target >= 0 && score > target;
            Text(target < 0 ? "FRESH SEED" : won ? "TARGET BEATEN!" :
                score == target ? "TIED SCORE" : "ROUND COMPLETE", 148, 22, Spray);
            sky.Look = won ? VaultSky.Scene.Win : VaultSky.Scene.Rival;
            var points = Heading(score.ToString("N0"), 195, 66, 92);
            points.style.fontSize = Mathf.Min(66, 550 / points.text.Length);
            var tier = ScoreTier.All[ScoreTier.Of(score)];
            float shownAt = Time.time;
            Text($"Score   •   Survived {seconds / 60}:{seconds % 60:00}", 291, 19, Soft);
            Text($"{tier.Name} TIER   •   {tier.Bonus}", 324, 20, tier.Ink, 36);
            var prize = Heading(Cash(ScoreTier.Payout(score, won)), 362, 39, 72);
            var info = Text("Saving your score…", 439, 20, Cream, 82);
            var wallet = Text("", 539, 20, Spray);
            bool shown = false;
            tickers.Add(() => {
                if (shown) return;
                if (profile.lastRound != matchId) {
                    if (Time.time - shownAt > 3)
                        info.text = "Payout pending. Reopen the deposit boxes to retry.";
                    return;
                }
                shown = true;
                if (profile.lastExpired) {
                    prize.text = "ROUND EXPIRED";
                    info.text = "Choose a new seed to play again.";
                    return;
                }
                prize.text = (won ? "2x WIN    +" : "+") + Cash(profile.lastPayout);
                info.text = "Score published! Defend your box for 1.5x.";
                wallet.text = "Wallet   " + Cash(profile.balance);
                Pulse(prize);
                if (profile.lastPayout > 0) Celebrate();
            });
            ActionButton("DEPOSIT BOXES", 643, () => Turn(Duels), true);
            BuildEffects();
        }
    }
}
