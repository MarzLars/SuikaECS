using UnityEngine;
using UnityEngine.UIElements;
using static Suika.UI.VaultTheme;
using Perk = Suika.UI.EndlessRun.Perk;

namespace Suika.UI
{
    internal sealed partial class VaultView
    {
        static (string name, string effect, int icon) PerkInfo(Perk perk) => perk switch {
            Perk.Drop => (L.T("perk.drop"), L.T("perk.dropEffect"), 0),
            Perk.Merge => (L.T("perk.merge"), L.T("perk.mergeEffect"), 1),
            Perk.Combo => (L.T("perk.combo"), L.T("perk.comboEffect"), 3),
            Perk.Board => (L.T("perk.board"), L.T("perk.boardEffect"), 4),
            _ => (L.T("perk.roller"), L.T("perk.rollerEffect"), 5)
        };

        void ChooseUpgrade(EndlessRun run) {
            Page(L.T("shop.title"));
            var pot = Heading("", 119, 48, 66);
            Text(L.T("shop.tap"), 184, 19, Spray, 36);
            Text(L.T("shop.lasts"), 218, 17, Soft, 34);
            var cards = new VaultButton[3];
            var prices = new Label[3];
            var summary = Text("", 578, 22, Gold, 45);
            var rule = Text(L.F("shop.rule", run.BlockBonus.ToString("#,0.#"), Cash(run.BlockSize)), 623, 18, Cream, 44);
            Access.Size(rule, Mathf.Min(18, 740 / rule.text.Length));
            ActionButton(L.F("shop.playRound", run.Round + 1), 684, () => Go(Cut.Doors, () => {
                if (Start != null || !run.Continue()) return;
                Start = new Request {
                    seed = (uint)Random.Range(1, int.MaxValue), continuation = run
                };
            }, EndlessScene(run.Round + 1, L.F("shop.earnings", run.NextMultiplier.ToString("#,0.#"))), .85f), true);
            var bank = (VaultButton)ActionButton(L.T("shop.bank"), 768, () => BankRun(run));
            Text(LossWarning, 844, 17, Soft, 40);

            void Refresh() {
                pot.text = Cash(run.Stash);
                Access.Size(pot, Mathf.Min(48, 540 / pot.text.Length));
                summary.text = L.F("shop.next", run.NextMultiplier.ToString("#,0.#"));
                Access.Size(summary, Mathf.Min(22, 770 / summary.text.Length));
                bank.SetEnabled(run.Stash > 0);
                bank.Caption.text = L.T(run.Stash > 0 ? "shop.bank" : "shop.noCash");
                for (int i = 0; i < cards.Length; i++) {
                    var perk = run.Offer(i);
                    var info = PerkInfo(perk);
                    long cost = run.Price(perk);
                    cards[i].Caption.text = L.F("shop.level", info.name, run.Level(perk), info.effect);
                    prices[i].text = cost > 0 ? Cash(cost) : "-";
                    Access.Size(prices[i], Mathf.Min(22, 105 / prices[i].text.Length));
                    cards[i].SetEnabled(cost > 0 && cost <= run.Stash);
                }
            }

            for (int i = 0; i < cards.Length; i++) {
                var perk = run.Offer(i);
                var info = PerkInfo(perk);
                var card = new VaultButton(() => {
                    if (Start != null || !run.Buy(perk)) return;
                    Refresh();
                }, "", Ocean, 18);
                cards[i] = card;
                Box(card, 50, 258 + i * 106, 440, 97);
                Inset(card.Caption, 74, 0, 83, 0);
                card.Caption.style.unityTextAlign = TextAnchor.MiddleLeft;
                Token(card.Caption.parent, info.icon, 39, 44, 54);
                var price = prices[i] = new Label { pickingMode = PickingMode.Ignore };
                Box(price, 334, 19, 82, 54);
                Marker(price);
                price.style.color = Gold;
                price.style.unityTextAlign = TextAnchor.MiddleRight;
                card.Caption.parent.Add(price);
                frame.Add(card);
            }
            Refresh();
        }

        void AnnounceUpgrade(EndlessRun run) {
            string message = run.Purchases == 0 ? L.T("shop.carried") :
                run.Purchases == 1 ? L.T("shop.one") : L.F("shop.many", run.Purchases);
            var banner = Text(message, 287, 18, Gold, 48);
            Outline(banner, 1.5f, Brown);
            float start = Time.unscaledTime;
            tickers.Add(() => {
                float t = Time.unscaledTime - start;
                if (!banner.visible) return;
                banner.style.translate = new Translate(0, -7 * t);
                banner.style.opacity = Mathf.Clamp01(3 - t);
                if (t >= 3) banner.visible = false;
            });
        }

        void BankRun(EndlessRun run) => Go(Cut.Doors, () => ShowBanked(run), BankScene(run.Stash), 1.1f);

        void ShowBanked(EndlessRun run) {
            long paid = profile.BankEndless(run, rules.BadgeCombos);
            if (paid <= 0) return;
            ShowPaid(L.T("shop.banked"), paid,
                run.Round == 1 ? L.T("shop.oneRound") : L.F("shop.rounds", run.Round));
            GooglePlay.GoodRun();
        }

        void ShowPaid(string title, long paid, string detail) {
            Page(title, VaultSky.Scene.Win);
            var bills = new Image { image = Resources.Load<Texture2D>("CashBill"), pickingMode = PickingMode.Ignore };
            Box(bills, 143, 180, 254, 127);
            frame.Add(bills);
            Pulse(bills);
            var reward = Heading("+" + Cash(paid), 331, 64, 96);
            Access.Size(reward, Mathf.Min(64, 530 / reward.text.Length));
            Text(L.F("common.wallet", Cash(profile.balance)), 438, 23, Spray);
            Text(detail, 509, 21, Soft);
            ActionButton(L.T("shop.newRun"), 645, StartEndless, true);
            ActionButton(L.T("common.home"), 746, () => Back(Home));
            BuildEffects();
            Stamp(L.T("shop.stacked"), 564, Spray);
            Celebrate();
        }
    }
}
