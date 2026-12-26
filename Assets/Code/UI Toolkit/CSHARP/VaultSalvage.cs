using System;
using UnityEngine;
using static Suika.UI.VaultTheme;

namespace Suika.UI
{
    // After an Endless overflow the player picks: watch a rewarded ad to bank the pot, or lose it.
    internal sealed partial class VaultView
    {
        readonly IRewardedAd ads;

        public bool CanSalvage => ads != null;

        string LossWarning => CanSalvage
            ? "Overflow loses unbanked cash unless an ad saves it."
            : "Overflow loses all unbanked cash.";

        void OfferSalvage(EndlessRun run, Action lose) {
            Page("Overflow", VaultSky.Scene.Bust);
            var pot = Heading(Cash(run.Stash), 220, 84, 110);
            pot.style.fontSize = Mathf.Min(84, 530 / pot.text.Length);
            Text("ABOUT TO BE LOST", 350, 24, Danger);
            Text("Watch a short ad to save it to your wallet, or skip and lose it. The run ends either way.",
                420, 22, Cream, 100);
            var status = Text("", 560, 18, Soft, 44);
            bool watching = false;
            VaultButton watch = null, skip = null;
            int ticket = page;
            watch = (VaultButton)ActionButton("WATCH AD & SAVE", 620, () => {
                if (watching || !ads.Ready) return;
                watching = true;
                status.text = "";
                ads.Show(earned => {
                    watching = false;
                    if (!earned) {
                        if (page == ticket) status.text = "No reward. Watch to the end to save your cash.";
                        return;
                    }
                    // Credit at once, so closing the game during the scene cannot lose it.
                    long paid = profile.BankEndless(run, rules.BadgeCombos);
                    if (paid > 0 && page == ticket)
                        Go(Cut.Doors, () => ShowPaid("Cash saved", paid, $"Rescued from round {run.Round}"),
                            BankScene(paid), 1.1f);
                });
            }, true);
            skip = (VaultButton)ActionButton("Skip and lose it", 720, () => {
                if (watching || run.Stash <= 0) return;
                run.Close();
                Turn(lose);
            });
            void Refresh() {
                bool ready = ads.Ready;
                watch.SetEnabled(ready && !watching && run.Stash > 0);
                skip.SetEnabled(!watching && run.Stash > 0);
                string caption = watching ? "Playing ad..." : ready ? "WATCH AD & SAVE" : "Loading ad...";
                if (watch.Caption.text != caption) watch.Caption.text = caption;
                if (!ready && !watching) ads.Load();
            }
            tickers.Add(Refresh);
            Refresh();
        }
    }
}
