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
            Page("Risk it again?");
            var pot = Heading(Cash(run.Stash), 124, 50, 70);
            pot.style.fontSize = Mathf.Min(50, 520 / pot.text.Length);
            Text($"Unbanked   •   Choose one for round {run.Round + 1}", 194, 20, Spray, 40);
            Text("Upgrades stack until you bank or lose.", 232, 18, Soft, 39);

            var cards = new VaultButton[3];
            var summary = Text("Select an upgrade to see your remaining cash.", 623, 18, Cream, 52);
            int selected = -1;
            var go = (VaultButton)ActionButton("CHOOSE AN UPGRADE", 694, () => {
                if (selected < 0) return;
                var perk = run.Offer(selected);
                // Pay behind the closed doors, so a refused change can never charge the pot.
                Go(Cut.Doors, () => {
                    if (!run.Buy(perk)) return;
                    Start = new Request {
                        seed = (uint)Random.Range(1, int.MaxValue), continuation = run
                    };
                }, EndlessScene(run.Round + 1, PerkInfo(perk).effect), .85f);
            }, true);
            go.SetEnabled(false);
            ActionButton("Bank & finish", 783, () => BankRun(run));

            void Select(int index) {
                selected = index;
                for (int i = 0; i < cards.Length; i++) {
                    bool active = i == selected;
                    cards[i].style.scale = new Scale(Vector3.one * (active ? 1.035f : 1));
                    cards[i].Caption.style.color = active ? Gold : Cream;
                    cards[i].style.opacity = active ? 1 : .76f;
                }
                long cost = run.Price(run.Offer(index));
                summary.text = $"{Cash(cost)} spent   •   {Cash(run.Stash - cost)} at risk next round";
                go.Caption.text = $"SPEND {Cash(cost)} & PLAY";
                go.SetEnabled(true);
            }

            for (int i = 0; i < cards.Length; i++) {
                int index = i;
                var perk = run.Offer(i);
                var info = PerkInfo(perk);
                var card = new VaultButton(() => Select(index),
                    $"{info.name}   Lv. {run.Level(perk) + 1}\n{info.effect}", Ocean, 18);
                cards[i] = card;
                Box(card, 50, 282 + i * 112, 440, 101);
                Inset(card.Caption, 78, 0, 78, 0);
                card.Caption.style.unityTextAlign = TextAnchor.MiddleLeft;
                Token(card.Caption.parent, info.icon, 39, 44, 54);
                var price = new Label(Cash(run.Price(perk))) { pickingMode = PickingMode.Ignore };
                Box(price, 334, 19, 82, 54);
                price.style.fontSize = Mathf.Min(22, 102 / price.text.Length);
                Marker(price);
                price.style.color = Gold;
                price.style.unityTextAlign = TextAnchor.MiddleRight;
                card.Caption.parent.Add(price);
                frame.Add(card);
            }
        }

        void AnnounceUpgrade(EndlessRun run) {
            var perk = PerkInfo(run.LastPick);
            var banner = Text($"{perk.name} Lv. {run.Level(run.LastPick)}   •   {perk.effect}",
                287, 18, Gold, 48);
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
            Page("Cash banked", VaultSky.Scene.Win);
            var bills = new Image { image = Resources.Load<Texture2D>("CashBill"), pickingMode = PickingMode.Ignore };
            Box(bills, 143, 180, 254, 127);
            frame.Add(bills);
            Pulse(bills);
            var reward = Heading("+" + Cash(paid), 331, 64, 96);
            reward.style.fontSize = Mathf.Min(64, 530 / reward.text.Length);
            Text($"Wallet   {Cash(profile.balance)}", 438, 23, Spray);
            Text(run.Round == 1 ? "1 round completed" : $"{run.Round} rounds completed", 509, 21, Soft);
            ActionButton("NEW ENDLESS RUN", 645, StartEndless, true);
            ActionButton("Home", 746, () => Back(Home));
            BuildEffects();
            Stamp("STACKED", 564, Spray);
            Celebrate();
        }
    }
}
