using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;

/// <summary>
/// Builds the Android App Bundle for Google Play. The upload key stays outside the project:
/// set ANDROID_KEYSTORE, ANDROID_KEYSTORE_PASS, ANDROID_KEY_ALIAS and ANDROID_KEY_PASS first.
/// </summary>
public static class AndroidRelease
{
    const string Output = "Builds/Android/MoneyWazoo.aab";

    [MenuItem("Build/Android App Bundle (Google Play)")]
    public static void Build() {
        if (!BuildPipeline.IsBuildTargetSupported(BuildTargetGroup.Android, BuildTarget.Android))
            throw new InvalidOperationException("Install Android Build Support for this editor in Unity Hub.");
        string keystore = Setting("ANDROID_KEYSTORE");
        if (!File.Exists(keystore)) throw new FileNotFoundException("No keystore at ANDROID_KEYSTORE.", keystore);

        PlayerSettings.Android.useCustomKeystore = true;
        PlayerSettings.Android.keystoreName = keystore;
        PlayerSettings.Android.keystorePass = Setting("ANDROID_KEYSTORE_PASS");
        PlayerSettings.Android.keyaliasName = Setting("ANDROID_KEY_ALIAS");
        PlayerSettings.Android.keyaliasPass = Setting("ANDROID_KEY_PASS");
        bool bundle = EditorUserBuildSettings.buildAppBundle;
        EditorUserBuildSettings.buildAppBundle = true;
        // Play refuses a version code it has seen before.
        PlayerSettings.Android.bundleVersionCode++;
        try {
            Directory.CreateDirectory(Path.GetDirectoryName(Output));
            var report = BuildPipeline.BuildPlayer(new BuildPlayerOptions {
                scenes = EditorBuildSettings.scenes.Where(s => s.enabled).Select(s => s.path).ToArray(),
                locationPathName = Output,
                target = BuildTarget.Android,
                targetGroup = BuildTargetGroup.Android
            });
            if (report.summary.result != BuildResult.Succeeded)
                throw new InvalidOperationException("Android build " + report.summary.result);
            Debug.Log($"Built {Output}, version code {PlayerSettings.Android.bundleVersionCode}.");
        }
        finally {
            EditorUserBuildSettings.buildAppBundle = bundle;
            // Never leave key details in the saved project settings.
            PlayerSettings.Android.useCustomKeystore = false;
            PlayerSettings.Android.keystoreName = PlayerSettings.Android.keystorePass = "";
            PlayerSettings.Android.keyaliasName = PlayerSettings.Android.keyaliasPass = "";
        }
    }

    static string Setting(string name) =>
        Environment.GetEnvironmentVariable(name) is { Length: > 0 } value
            ? value : throw new InvalidOperationException("Set the " + name + " environment variable.");
}
