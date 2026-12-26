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
                if (!item.enabledSelf || !Access.Motion) return;
                float scale = 1 + .026f * Mathf.Sin(Time.unscaledTime * 4);
                item.style.scale = new Scale(new Vector3(scale, scale, 1));
            });
        }

        void MailButton() {
            var button = new VaultButton(() => Turn(PostBox), L.T("post.title"), Ocean, 17);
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
            Access.Size(count, 16);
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
                icon.style.rotate = new Rotate(n > 0 && Access.Motion ? 10 * Mathf.Sin(Time.unscaledTime * 6) : 0);
            }
            UpdateMail();
            tickers.Add(UpdateMail);
            Pulse(badge);
        }

        async void PostBox() {
            if (!OnlinePage(L.T("post.title"), VaultSky.Scene.Page)) return;
            int ticket = page;
            var status = Text(L.T("post.checking"), 128, 20, Soft, 60);
            ActionButton(L.T("post.refresh"), 733, () => Turn(PostBox));
            await profile.RefreshMail(rules.RulesVersion);
            if (ticket != page) return;
            if (profile.mailUnavailable) {
                status.text = L.T("post.failed");
                return;
            }
            if (profile.mail.Length == 0) {
                status.text = L.T("post.caughtUp");
                var icon = new Image { image = Resources.Load<Texture2D>("PostBox"), pickingMode = PickingMode.Ignore };
                Box(icon, 186, 225, 168, 140);
                frame.Add(icon);
                Text(L.T("post.explain"), 390, 22, Cream, 145);
                Pulse(ActionButton(L.T("post.find"), 578, () => Turn(Duels), true));
                return;
            }
            status.text = L.T("post.held");
            var list = ListArea(204, 500);
            foreach (var letter in profile.mail) {
                var row = new VaultButton(() => Turn(() => Collect(letter)),
                    L.F("post.letter", letter.mine.ToString("N0"), letter.theirs.ToString("N0"),
                        ScoreTier.All[ScoreTier.Of(letter.mine)].Name, Cash(letter.bonus)), Primary, 21);
                row.style.height = 94;
                row.style.marginBottom = 12;
                row.style.flexShrink = 0;
                list.Add(row);
            }
        }

        async void Collect(VaultMatch letter) {
            Page(L.T("post.title"));
            int ticket = page;
            var status = Text(L.T("post.collecting"), 400, 23, Cream, 90);
            try {
                long paid = await profile.Claim(letter.id, rules.RulesVersion);
                if (ticket != page) return;
                if (paid > 0) {
                    sky.Look = VaultSky.Scene.Win;
                    status.text = L.T("post.added");
                    status.style.color = Spray;
                    var bill = new Image { image = Resources.Load<Texture2D>("CashBill"), pickingMode = PickingMode.Ignore };
                    Box(bill, 150, 166, 240, 120);
                    frame.Add(bill);
                    Pulse(bill);
                    Heading("+" + Cash(paid), 309, 58, 85);
                    Text(L.F("common.wallet", Cash(profile.balance)), 499, 23);
                    BuildEffects();
                    Celebrate();
                } else status.text = L.T("post.already");
            }
            catch (Exception ex) {
                Debug.LogWarning(ex.Message);
                if (ticket != page) return;
                status.text = L.T("post.pending");
            }
            ActionButton(L.T("post.button"), 640, () => Turn(PostBox), true);
            ActionButton(L.T("common.home"), 740, () => Back(Home));
        }

        void TargetCue(int target, int score) {
            if (beatTarget || target < 0 || score <= target) return;
            beatTarget = true;
            targetHint.text = L.T("play.locked");
            Haptics.Medium();
            targetHint.style.color = Gold;
            Pulse(targetHint);
            Burst(new Vector2(270, 137), 20, 160);
        }

        void SeededResults(int score, int target, string matchId, int seconds) {
            bool won = target >= 0 && score > target;
            Text(L.T(target < 0 ? "results.fresh" : won ? "results.beaten" :
                score == target ? "results.tied" : "results.complete"), 148, 22, Spray);
            sky.Look = won ? VaultSky.Scene.Win : VaultSky.Scene.Rival;
            var points = Heading(score.ToString("N0"), 195, 66, 92);
            Access.Size(points, Mathf.Min(66, 550 / points.text.Length));
            var tier = ScoreTier.All[ScoreTier.Of(score)];
            float shownAt = Time.time;
            Text(L.F("results.survived", $"{seconds / 60}:{seconds % 60:00}"), 291, 19, Soft);
            Text(L.F("results.tier", tier.Name, tier.Bonus), 324, 20, tier.Ink, 36);
            var prize = Heading(Cash(ScoreTier.Payout(score, won)), 362, 39, 72);
            var info = Text(L.T("results.saving"), 439, 20, Cream, 82);
            var wallet = Text("", 539, 20, Spray);
            bool shown = false;
            tickers.Add(() => {
                if (shown) return;
                if (profile.lastRound != matchId) {
                    if (Time.time - shownAt > 3)
                        info.text = L.T("results.pending");
                    return;
                }
                shown = true;
                if (profile.lastExpired) {
                    prize.text = L.T("results.expired");
                    info.text = L.T("results.newSeed");
                    return;
                }
                prize.text = won ? L.F("results.win", Cash(profile.lastPayout)) : "+" + Cash(profile.lastPayout);
                info.text = L.T("results.published");
                wallet.text = L.F("common.wallet", Cash(profile.balance));
                if (won) GooglePlay.GoodRun();
                Pulse(prize);
                if (profile.lastPayout > 0) Celebrate();
            });
            ActionButton(L.T("results.boxes"), 643, () => Turn(Duels), true);
            BuildEffects();
        }
    }
}
