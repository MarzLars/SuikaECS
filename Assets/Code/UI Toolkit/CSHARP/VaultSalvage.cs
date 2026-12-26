using System;
using UnityEngine;
using static Suika.UI.VaultTheme;

namespace Suika.UI
{
    // After an Endless overflow the player picks: watch a rewarded ad to bank the pot, or lose it.
    internal sealed partial class VaultView
    {
        readonly IRewardedAd ads;

        public bool CanSalvage => ads != null || Store.AdFree;

        string LossWarning => L.T(CanSalvage ? "salvage.warnAd" : "salvage.warn");

        void OfferSalvage(EndlessRun run, Action lose) {
            Page(L.T("results.overflowTitle"), VaultSky.Scene.Bust);
            var pot = Heading(Cash(run.Stash), 220, 84, 110);
            Access.Size(pot, Mathf.Min(84, 530 / pot.text.Length));
            Text(L.T("salvage.about"), 350, 24, Danger);
            Text(L.T(Store.AdFree ? "salvage.explainFree" : "salvage.explain"),
                420, 22, Cream, 100);
            var status = Text("", 560, 18, Soft, 44);
            bool watching = false;
            VaultButton watch = null, skip = null;
            int ticket = page;
            // Credit at once, so closing the game during the scene cannot lose it.
            void Rescue() {
                long paid = profile.BankEndless(run, rules.BadgeCombos);
                if (paid > 0 && page == ticket)
                    Go(Cut.Doors, () => ShowPaid(L.T("salvage.saved"), paid, L.F("salvage.rescued", run.Round)),
                        BankScene(paid), 1.1f);
            }
            watch = (VaultButton)ActionButton("", 620, () => {
                if (watching) return;
                if (Store.AdFree) { Rescue(); return; }
                if (!ads.Ready) return;
                watching = true;
                status.text = "";
                ads.Show(earned => {
                    watching = false;
                    if (earned) Rescue();
                    else if (page == ticket) status.text = L.T("salvage.noReward");
                });
            }, true);
            skip = (VaultButton)ActionButton(L.T("salvage.skip"), 720, () => {
                if (watching || run.Stash <= 0) return;
                run.Close();
                Turn(lose);
            });
            void Refresh() {
                bool ready = Store.AdFree || ads.Ready;
                watch.SetEnabled(ready && !watching && run.Stash > 0);
                skip.SetEnabled(!watching && run.Stash > 0);
                string caption = L.T(Store.AdFree ? "salvage.save" : watching ? "salvage.playing"
                    : ready ? "salvage.watch" : "salvage.loading");
                if (watch.Caption.text != caption) watch.Caption.text = caption;
                if (!ready && !watching) ads.Load();
            }
            tickers.Add(Refresh);
            Refresh();
        }
    }
}
