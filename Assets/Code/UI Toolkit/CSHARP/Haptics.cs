using UnityEngine;

namespace Suika.UI
{
    /// <summary>Short vibrations for touches, merges and warnings. Off when the player turns vibration off.</summary>
    internal static class Haptics
    {
        static float last;
#if UNITY_ANDROID && !UNITY_EDITOR
        static AndroidJavaObject vibrator;
        static int sdk;
#endif

        public static void Light() => Buzz(12, 60);
        public static void Medium() => Buzz(28, 140);
        public static void Heavy() => Buzz(70, 255);

        static void Buzz(long milliseconds, int strength) {
            if (!Access.Vibration || Time.unscaledTime - last < .06f) return;
            last = Time.unscaledTime;
#if UNITY_ANDROID && !UNITY_EDITOR
            try {
                if (vibrator == null) {
                    using var player = new AndroidJavaClass("com.unity3d.player.UnityPlayer");
                    using var activity = player.GetStatic<AndroidJavaObject>("currentActivity");
                    vibrator = activity.Call<AndroidJavaObject>("getSystemService", "vibrator");
                    using var version = new AndroidJavaClass("android.os.Build$VERSION");
                    sdk = version.GetStatic<int>("SDK_INT");
                }
                if (sdk < 26) {
                    vibrator.Call("vibrate", milliseconds);
                    return;
                }
                using var effects = new AndroidJavaClass("android.os.VibrationEffect");
                using var effect = effects.CallStatic<AndroidJavaObject>("createOneShot", milliseconds, strength);
                vibrator.Call("vibrate", effect);
            }
            catch (AndroidJavaException) {
                // Referencing Vibrate also makes Unity request the VIBRATE permission.
                Handheld.Vibrate();
            }
#elif UNITY_IOS && !UNITY_EDITOR
            // iOS offers only one long buzz here, so keep it for the big moments.
            if (strength > 100) Handheld.Vibrate();
#endif
        }
    }
}
