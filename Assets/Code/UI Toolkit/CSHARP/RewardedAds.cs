using System;
using Unity.Services.LevelPlay;
using UnityEngine;
using UnityEngine.UIElements;
using static Suika.UI.VaultTheme;

namespace Suika.UI
{
    /// <summary>One rewarded video slot. Show reports once whether the reward was earned.</summary>
    internal interface IRewardedAd
    {
        bool Ready { get; }
        /// <summary>Safe to call every frame.</summary>
        void Load();
        void Show(Action<bool> done);
        void Tick();
    }

    internal static class RewardedAds
    {
        // Fill in Assets/Resources/AdConfig.json from the LevelPlay dashboard.
        [Serializable]
        sealed class Config
        {
            public string androidAppKey, androidAdUnit, iosAppKey, iosAdUnit;
        }

        static LevelPlayAd live;

        /// <summary>Null when this build has no way to show an ad, so no offer is made.</summary>
        public static IRewardedAd Create(VisualElement root) {
            if (live != null) return live;
            var file = Resources.Load<TextAsset>("AdConfig");
            var config = file ? JsonUtility.FromJson<Config>(file.text) : new Config();
            bool android = Application.platform == RuntimePlatform.Android;
            if (android || Application.platform == RuntimePlatform.IPhonePlayer) {
                string key = android ? config.androidAppKey : config.iosAppKey;
                string unit = android ? config.androidAdUnit : config.iosAdUnit;
                if (!string.IsNullOrEmpty(key) && !string.IsNullOrEmpty(unit)) return live = new LevelPlayAd(key, unit);
            }
            // The stand-in gives the reward for free, so release builds never get it.
            return Application.isEditor || Debug.isDebugBuild ? new TestAd(root) : null;
        }
    }

    internal sealed class LevelPlayAd : IRewardedAd
    {
        // The reward and the close can arrive in either order.
        const float RewardGrace = 5, Retry = 8;
        readonly string key, unit;
        LevelPlayRewardedAd ad;
        Action<bool> done;
        bool initializing, earned;
        float closedAt = -1, nextTry;

        public LevelPlayAd(string appKey, string adUnit) {
            key = appKey;
            unit = adUnit;
            LevelPlay.OnInitSuccess += _ => Initialized();
            LevelPlay.OnInitFailed += error => {
                initializing = false;
                Debug.LogWarning("Ads failed to start: " + error);
            };
            Load();
        }

        void Initialized() {
            initializing = false;
            if (ad != null) return;
            ad = new LevelPlayRewardedAd(unit);
            ad.OnAdRewarded += (_, _) => {
                earned = true;
                if (closedAt >= 0) Finish();
            };
            ad.OnAdClosed += _ => {
                closedAt = Time.unscaledTime;
                if (earned) Finish();
            };
            ad.OnAdDisplayFailed += (_, _) => Finish();
            ad.OnAdLoadFailed += error => Debug.LogWarning("Ad failed to load: " + error);
            nextTry = 0;
            Load();
        }

        public bool Ready => ad != null && ad.IsAdReady();

        public void Load() {
            if (Time.unscaledTime < nextTry || Ready) return;
            nextTry = Time.unscaledTime + Retry;
            if (ad != null) ad.LoadAd();
            else if (!initializing) {
                initializing = true;
                LevelPlay.Init(key);
            }
        }

        public void Show(Action<bool> callback) {
            done = callback;
            earned = false;
            closedAt = -1;
            ad.ShowAd();
        }

        public void Tick() {
            if (closedAt >= 0 && Time.unscaledTime - closedAt > RewardGrace) Finish();
        }

        void Finish() {
            var callback = done;
            done = null;
            closedAt = -1;
            callback?.Invoke(earned);
            earned = false;
            nextTry = 0;
            Load();
        }
    }

    /// <summary>A three second placeholder for the Editor and development builds.</summary>
    internal sealed class TestAd : IRewardedAd
    {
        const float Duration = 3;
        readonly VisualElement root;
        VisualElement screen;
        Label clock;
        Action<bool> done;
        float start;

        public TestAd(VisualElement root) => this.root = root;
        public bool Ready => screen == null;
        public void Load() { }

        public void Show(Action<bool> callback) {
            done = callback;
            start = Time.unscaledTime;
            screen = new VisualElement();
            Inset(screen, 0, 0, 0, 0);
            screen.style.backgroundColor = Color.black;
            screen.style.alignItems = Align.Center;
            screen.style.justifyContent = Justify.Center;
            clock = new Label();
            clock.style.color = Cream;
            clock.style.fontSize = 28;
            clock.style.marginBottom = 24;
            screen.Add(clock);
            var close = new Button(Close) { text = "Close ad" };
            close.style.fontSize = 22;
            screen.Add(close);
            root.Add(screen);
        }

        public void Tick() {
            if (screen == null) return;
            float left = Duration - (Time.unscaledTime - start);
            string text = left > 0 ? $"TEST AD  •  reward in {Mathf.CeilToInt(left)}" : "TEST AD  •  reward earned";
            if (clock.text != text) clock.text = text;
        }

        void Close() {
            screen.RemoveFromHierarchy();
            screen = null;
            done?.Invoke(Time.unscaledTime - start >= Duration);
        }
    }
}
