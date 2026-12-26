using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Purchasing;

namespace Suika.UI
{
    /// <summary>
    /// In-app purchases through Unity IAP (Play Billing on Android). Product IDs come from
    /// Resources/StoreConfig.json and must match the ones created in Play Console.
    /// Purchases are granted on the device; there is no server receipt check.
    /// </summary>
    internal static class Store
    {
        [Serializable]
        public sealed class Pack
        {
            public string id;
            public int cash;
        }

        [Serializable]
        public sealed class Config
        {
            public string removeAds;
            public Pack[] packs = Array.Empty<Pack>();
        }

        const string PassKey = "NightVault.adFree", GrantedKey = "NightVault.granted";
        static StoreController controller;
        static Config config;
        static VaultProfile wallet;
        static readonly List<PendingOrder> waiting = new();

        public static Config Catalog => config ??=
            JsonUtility.FromJson<Config>(Resources.Load<TextAsset>("StoreConfig")?.text ?? "{}");
        public static bool Supported => Application.isMobilePlatform || Application.isEditor;
        public static bool Ready { get; private set; }
        public static bool AdFree => PlayerPrefs.GetInt(PassKey, 0) == 1;
        /// <summary>The latest outcome to tell the player, as a text key.</summary>
        public static string Status { get; private set; } = "store.connecting";
        /// <summary>Changes whenever prices, ownership or status do.</summary>
        public static int Version { get; private set; }

        /// <summary>Connects once, and credits cash packs to the signed-in player's wallet.</summary>
        public static async void Start(VaultProfile profile) {
            wallet = profile;
            foreach (var order in waiting.ToArray()) Grant(order);
            if (!Supported || controller != null) return;
            try {
                controller = UnityIAPServices.StoreController();
                controller.OnPurchasePending += Grant;
                controller.OnPurchaseFailed += _ => Say("store.failed");
                controller.OnStoreDisconnected += _ => { Ready = false; Say("store.unavailable"); };
                controller.OnProductsFetchFailed += _ => Say("store.unavailable");
                controller.OnProductsFetched += _ => {
                    Ready = true;
                    Say("store.ready");
                    controller.FetchPurchases();
                };
                controller.OnPurchasesFetched += orders => {
                    // The store is the record of the pass, so a refund also takes it away.
                    bool owned = false;
                    foreach (var order in orders.ConfirmedOrders)
                        foreach (var item in order.CartOrdered.Items())
                            owned |= item.Product.definition.id == Catalog.removeAds;
                    SetAdFree(owned);
                };
                await controller.Connect();
                var products = new List<ProductDefinition> { new(Catalog.removeAds, ProductType.NonConsumable) };
                foreach (var pack in Catalog.packs)
                    products.Add(new ProductDefinition(pack.id, ProductType.Consumable));
                controller.FetchProducts(products);
            }
            catch (Exception ex) {
                Debug.LogWarning("Store unavailable: " + ex.Message);
                controller = null;
                Say("store.unavailable");
            }
        }

        public static string Price(string id) =>
            Ready ? controller.GetProductById(id)?.metadata.localizedPriceString : null;

        public static void Buy(string id) {
            var product = Ready ? controller.GetProductById(id) : null;
            if (product != null) controller.PurchaseProduct(product);
        }

        public static void Restore() => controller?.RestoreTransactions((done, _) => {
            if (done) controller.FetchPurchases();
            Say(done ? "store.restored" : "store.unavailable");
        });

        static void Grant(PendingOrder order) {
            // Cash needs a wallet. Keep the order until a profile has loaded.
            if (wallet == null) {
                if (!waiting.Contains(order)) waiting.Add(order);
                return;
            }
            waiting.Remove(order);
            string transaction = order.Info.TransactionID;
            string granted = PlayerPrefs.GetString(GrantedKey, "");
            // An order stays pending until confirmed, so it can arrive again after a crash.
            if (!granted.Contains(transaction + ";")) {
                foreach (var item in order.CartOrdered.Items()) {
                    string id = item.Product.definition.id;
                    if (id == Catalog.removeAds) SetAdFree(true);
                    foreach (var pack in Catalog.packs)
                        if (pack.id == id) wallet.balance += pack.cash;
                }
                granted += transaction + ";";
                if (granted.Length > 4000) granted = granted.Substring(granted.IndexOf(';', 2000) + 1);
                PlayerPrefs.SetString(GrantedKey, granted);
                wallet.Save();
            }
            controller.ConfirmPurchase(order);
            Haptics.Medium();
            Say("store.bought");
        }

        static void SetAdFree(bool owned) {
            if (AdFree == owned) return;
            PlayerPrefs.SetInt(PassKey, owned ? 1 : 0);
            PlayerPrefs.Save();
            Version++;
        }

        static void Say(string key) {
            Status = key;
            Version++;
        }
    }
}
