using System;
using UnityEngine;
using static Suika.UI.VaultTheme;

namespace Suika.UI
{
    // The accessibility page and the shop page.
    internal sealed partial class VaultView
    {
        void AccessibilityPage() {
            Page(L.T("access.title"));
            int count = 0;
            void Option(string key, string value, Action change) {
                var button = new VaultButton(() => {
                    change();
                    Access.Apply(Root);
                    AccessibilityPage();
                }, L.F(key, value), Ocean, 18);
                Box(button, 46 + count % 2 * 232, 132 + count / 2 * 86, 216, 78);
                frame.Add(button);
                count++;
            }
            string Switch(bool on) => L.T(on ? "access.on" : "access.off");

            Option("access.textSize", L.T("access.size" + Access.TextSize), () => Access.TextSize++);
            Option("access.font", Switch(Access.DyslexiaFont), () => Access.DyslexiaFont = !Access.DyslexiaFont);
            Option("access.vision", L.T("access.vision" + (int)Access.ColorVision), () => Access.ColorVision++);
            Option("access.contrast", Switch(Access.HighContrast), () => Access.HighContrast = !Access.HighContrast);
            Option("access.shake", Switch(Access.Shake), () => Access.Shake = !Access.Shake);
            Option("access.flash", Switch(Access.Flashing), () => Access.Flashing = !Access.Flashing);
            Option("access.motion", L.T(Access.Motion ? "access.motionFull" : "access.motionReduced"),
                () => Access.Motion = !Access.Motion);
            Option("access.particles", L.T("access.particles" + (int)Access.ParticleLevel), () => Access.ParticleLevel++);
            Option("access.print", L.T(profile.calm ? "access.calm" : "access.full"), () => {
                profile.calm = !profile.calm;
                profile.Save();
            });
            Option("access.haptics", Switch(Access.Vibration), () => {
                Access.Vibration = !Access.Vibration;
                Haptics.Medium();
            });
            Option("access.language", L.LanguageName, L.NextLanguage);

            ActionButton(L.T("access.reduceAll"), 656, () => {
                Access.Shake = Access.Flashing = Access.Motion = false;
                Access.ParticleLevel = Access.Particles.Few;
                profile.calm = true;
                profile.Save();
                AccessibilityPage();
            });
            Text(L.T("access.note"), 734, 18, Soft, 48);
            ActionButton(L.T("common.back"), 800, () => Back(Home));
        }

        void ShopPage() {
            Page(L.T("store.title"));
            var wallet = Text("", 130, 22, Spray);
            var status = Text("", 640, 18, Soft, 60);
            var buttons = new System.Collections.Generic.List<(VaultButton button, string id, int cash)>();
            void Product(string id, int cash, float y) {
                var button = (VaultButton)ActionButton("", y, () => Store.Buy(id), cash == 0);
                buttons.Add((button, id, cash));
            }
            Product(Store.Catalog.removeAds, 0, 196);
            Text(L.T("store.passNote"), 272, 17, Soft, 44);
            for (int i = 0; i < Store.Catalog.packs.Length && i < 3; i++)
                Product(Store.Catalog.packs[i].id, Store.Catalog.packs[i].cash, 336 + i * 86);
            ActionButton(L.T("store.restore"), 710, Store.Restore);
            ActionButton(L.T("common.back"), 800, () => Back(Home));

            int shown = -1;
            long balance = -1;
            void Refresh() {
                if (shown == Store.Version && balance == profile.balance) return;
                shown = Store.Version;
                balance = profile.balance;
                wallet.text = L.F("common.wallet", L.Money(balance));
                status.text = L.T(Store.Supported ? Store.Status : "store.unavailable");
                foreach (var (button, id, cash) in buttons) {
                    bool owned = cash == 0 && Store.AdFree;
                    string price = Store.Price(id) ?? "…";
                    button.Caption.text = owned ? L.T("store.passOwned")
                        : cash == 0 ? L.F("store.pass", price) : L.F("store.pack", L.Money(cash), price);
                    button.SetEnabled(!owned && Store.Price(id) != null);
                }
            }
            Refresh();
            tickers.Add(Refresh);
        }
    }
}
