using UnityEngine;
using UnityEngine.UIElements;
using static Suika.UI.VaultTheme;
using Perk = Suika.UI.EndlessRun.Perk;

namespace Suika.UI
{
    internal sealed partial class VaultView
    {
        static (string name, string effect, int icon) PerkInfo(Perk perk) => perk switch {
            Perk.Drop => ("Loose change", "+$1 per drop", 0),
            Perk.Merge => ("Double act", "+$3 per merge", 1),
            Perk.Combo => ("Chain reaction", "+$12 per combo", 3),
            Perk.Board => ("Treasure hoard", "+50% remaining coin value", 4),
            _ => ("High roller", "+25% round score", 5)
        };

        void ChooseUpgrade(EndlessRun run) {
            Page("Upgrade shop");
            var pot = Heading("", 119, 48, 66);
            Text("Tap to buy • Repeat to stack levels", 184, 19, Spray, 36);
            Text("Upgrades last until you bank or overflow.", 218, 17, Soft, 34);
            var cards = new VaultButton[3];
            var prices = new Label[3];
            var summary = Text("", 578, 22, Gold, 45);
            var rule = Text($"+{run.BlockBonus:#,0.#}x per {Cash(run.BlockSize)} left unspent", 623, 18, Cream, 44);
            rule.style.fontSize = Mathf.Min(18, 740 / rule.text.Length);
            ActionButton($"PLAY ROUND {run.Round + 1}", 684, () => Go(Cut.Doors, () => {
                if (Start != null || !run.Continue()) return;
                Start = new Request {
                    seed = (uint)Random.Range(1, int.MaxValue), continuation = run
                };
            }, EndlessScene(run.Round + 1, $"{run.NextMultiplier:#,0.#}x earnings"), .85f), true);
            var bank = (VaultButton)ActionButton("Bank & finish", 768, () => BankRun(run));
            Text(LossWarning, 836, 17, Soft, 40);

            void Refresh() {
                pot.text = Cash(run.Stash);
                pot.style.fontSize = Mathf.Min(48, 540 / pot.text.Length);
                summary.text = $"Next round earnings   {run.NextMultiplier:#,0.#}x";
                summary.style.fontSize = Mathf.Min(22, 770 / summary.text.Length);
                bank.SetEnabled(run.Stash > 0);
                bank.Caption.text = run.Stash > 0 ? "Bank & finish" : "No cash left to bank";
                for (int i = 0; i < cards.Length; i++) {
                    var perk = run.Offer(i);
                    var info = PerkInfo(perk);
                    long cost = run.Price(perk);
                    cards[i].Caption.text = $"{info.name}   Lv. {run.Level(perk)}\n{info.effect}";
                    prices[i].text = cost > 0 ? Cash(cost) : "-";
                    prices[i].style.fontSize = Mathf.Min(22, 105 / prices[i].text.Length);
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
            string message = run.Purchases == 0 ? "Cash carried forward" :
                run.Purchases == 1 ? "1 upgrade purchased" : $"{run.Purchases} upgrades purchased";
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
            ShowPaid("Cash banked", paid,
                run.Round == 1 ? "1 round completed" : $"{run.Round} rounds completed");
        }

        void ShowPaid(string title, long paid, string detail) {
            Page(title, VaultSky.Scene.Win);
            var bills = new Image { image = Resources.Load<Texture2D>("CashBill"), pickingMode = PickingMode.Ignore };
            Box(bills, 143, 180, 254, 127);
            frame.Add(bills);
            Pulse(bills);
            var reward = Heading("+" + Cash(paid), 331, 64, 96);
            reward.style.fontSize = Mathf.Min(64, 530 / reward.text.Length);
            Text($"Wallet   {Cash(profile.balance)}", 438, 23, Spray);
            Text(detail, 509, 21, Soft);
            ActionButton("NEW ENDLESS RUN", 645, StartEndless, true);
            ActionButton("Home", 746, () => Back(Home));
            BuildEffects();
            Stamp("STACKED", 564, Spray);
            Celebrate();
        }
    }
}
