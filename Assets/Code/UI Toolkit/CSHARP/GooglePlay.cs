using System;
using System.Collections;
using System.Threading.Tasks;
using Unity.Services.Authentication;
using UnityEngine;
#if UNITY_ANDROID || UNITY_EDITOR
using Google.Play.AppUpdate;
using Google.Play.Review;
#endif
#if UNITY_ANDROID
// The Play Games plugin only has an API in Android builds.
using GooglePlayGames;
using GooglePlayGames.BasicApi;
#endif

namespace Suika.UI
{
    /// <summary>Google Play Games sign-in, the rating prompt and in-app updates. Does nothing off Android.</summary>
    public static class GooglePlay
    {
        const string RunsKey = "NightVault.goodRuns", AskedKey = "NightVault.reviewAsked";
        static bool checkedUpdate;

        public static bool Available => Application.platform == RuntimePlatform.Android;

        /// <summary>Signs in with Play Games and signs in to, or links, the Unity account.</summary>
        public static async Task<bool> SignIn(bool link) {
#if UNITY_ANDROID
            if (!Available) return false;
            try {
                string code = await ServerCode();
                if (string.IsNullOrEmpty(code)) return false;
                if (link && AuthenticationService.Instance.IsSignedIn)
                    await AuthenticationService.Instance.LinkWithGooglePlayGamesAsync(code);
                else
                    await AuthenticationService.Instance.SignInWithGooglePlayGamesAsync(code);
                return true;
            }
            catch (Exception ex) {
                Debug.LogWarning("Play Games sign-in failed: " + ex.Message);
            }
#else
            await Task.CompletedTask;
#endif
            return false;
        }

        /// <summary>
        /// Call after a run the player should feel good about. Google decides whether a prompt really
        /// shows, so this only limits how often we ask.
        /// </summary>
        public static void GoodRun() {
            if (!Available) return;
            int runs = PlayerPrefs.GetInt(RunsKey, 0) + 1;
            PlayerPrefs.SetInt(RunsKey, runs);
            var today = (int)(DateTime.UtcNow - DateTime.UnixEpoch).TotalDays;
            if (runs < 5 || today - PlayerPrefs.GetInt(AskedKey, 0) < 60) return;
            PlayerPrefs.SetInt(AskedKey, today);
#if UNITY_ANDROID || UNITY_EDITOR
            Host.Run(Review());
#endif
        }

        /// <summary>Once per launch, downloads a newer version in the background and then installs it.</summary>
        public static void CheckForUpdate() {
            if (checkedUpdate || !Available) return;
            checkedUpdate = true;
#if UNITY_ANDROID || UNITY_EDITOR
            Host.Run(Update());
#endif
        }

#if UNITY_ANDROID
        static Task<string> ServerCode() {
            var result = new TaskCompletionSource<string>();
            PlayGamesPlatform.Activate();
            var games = PlayGamesPlatform.Instance;
            void Request(SignInStatus status) {
                if (status != SignInStatus.Success) result.TrySetResult(null);
                else games.RequestServerSideAccess(true, code => result.TrySetResult(code));
            }
            games.Authenticate(status => {
                if (status == SignInStatus.Success) Request(status);
                else games.ManuallyAuthenticate(Request);
            });
            return result.Task;
        }
#endif

#if UNITY_ANDROID || UNITY_EDITOR
        static IEnumerator Review() {
            var manager = new ReviewManager();
            var request = manager.RequestReviewFlow();
            yield return request;
            if (request.Error != ReviewErrorCode.NoError) yield break;
            yield return manager.LaunchReviewFlow(request.GetResult());
        }

        static IEnumerator Update() {
            var manager = new AppUpdateManager();
            var request = manager.GetAppUpdateInfo();
            yield return request;
            if (!request.IsSuccessful) yield break;
            var info = request.GetResult();
            var options = AppUpdateOptions.FlexibleAppUpdateOptions();
            if (info.AppUpdateStatus != AppUpdateStatus.Downloaded) {
                if (info.UpdateAvailability != UpdateAvailability.UpdateAvailable ||
                    !info.IsUpdateTypeAllowed(options)) yield break;
                var update = manager.StartUpdate(info, options);
                while (!update.IsDone) {
                    if (update.Status == AppUpdateStatus.Downloaded) break;
                    yield return null;
                }
                if (update.Status != AppUpdateStatus.Downloaded) yield break;
            }
            yield return manager.CompleteUpdate();
        }

        sealed class Host : MonoBehaviour
        {
            static Host instance;

            public static void Run(IEnumerator routine) {
                if (!instance) {
                    var owner = new GameObject("GooglePlay");
                    DontDestroyOnLoad(owner);
                    instance = owner.AddComponent<Host>();
                }
                instance.StartCoroutine(routine);
            }
        }
#endif
    }
}
