using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;

// Menu: Kola > Android Ayarla / Kola > APK Derle
// Komut satiri:  Unity -batchmode -quit -projectPath . -executeMethod KolaAndroidBuild.BuildApk
public static class KolaAndroidBuild
{
    [MenuItem("Kola/1) Android Ayarlarini Uygula")]
    public static void Configure()
    {
        PlayerSettings.productName = "KOLA CIKOLATA";
        PlayerSettings.companyName = "Kisisel";
        PlayerSettings.SetApplicationIdentifier(BuildTargetGroup.Android, "com.kisisel.kolacikolata");
        PlayerSettings.bundleVersion = "1.0";
        PlayerSettings.Android.bundleVersionCode = 1;

        PlayerSettings.defaultInterfaceOrientation = UIOrientation.AutoRotation;
        PlayerSettings.allowedAutorotateToLandscapeLeft = true;
        PlayerSettings.allowedAutorotateToLandscapeRight = true;
        PlayerSettings.allowedAutorotateToPortrait = false;
        PlayerSettings.allowedAutorotateToPortraitUpsideDown = false;

        PlayerSettings.SetScriptingBackend(BuildTargetGroup.Android, ScriptingImplementation.IL2CPP);
        PlayerSettings.Android.targetArchitectures = AndroidArchitecture.ARM64;
        PlayerSettings.Android.minSdkVersion = AndroidSdkVersions.AndroidApiLevel24;
        PlayerSettings.Android.targetSdkVersion = AndroidSdkVersions.AndroidApiLevelAuto;
        PlayerSettings.SetApiCompatibilityLevel(BuildTargetGroup.Android, ApiCompatibilityLevel.NET_Standard);
        PlayerSettings.Android.forceInternetPermission = false;
        PlayerSettings.Android.startInFullscreen = true;
        PlayerSettings.Android.renderOutsideSafeArea = true;
        PlayerSettings.gpuSkinning = true;
        PlayerSettings.Android.useCustomKeystore = false; // debug keystore (sadece kisisel kullanim)
        EditorUserBuildSettings.androidBuildSystem = AndroidBuildSystem.Gradle;
        EditorUserBuildSettings.androidBuildType = AndroidBuildType.Release;
        EditorUserBuildSettings.buildAppBundle = false; // APK
        EditorUserBuildSettings.SwitchActiveBuildTarget(BuildTargetGroup.Android, BuildTarget.Android);

        // Mobilde performans: orta kalite
        QualitySettings.SetQualityLevel(Mathf.Min(1, QualitySettings.names.Length - 1), true);
        AssetDatabase.SaveAssets();
        Debug.Log("[Kola] Android ayarlari uygulandi.");
    }

    [MenuItem("Kola/2) APK Derle")]
    public static void BuildApk()
    {
        Configure();
        var scenes = EditorBuildSettings.scenes.Where(s => s.enabled).Select(s => s.path).ToArray();
        if (scenes.Length == 0)
        {
            // Build Settings bos ise tum sahneleri sirayla ekle (level0..level21 -> Assets/Scenes)
            scenes = Directory.GetFiles("Assets", "*.unity", SearchOption.AllDirectories)
                              .OrderBy(p => p, new NaturalComparer()).ToArray();
        }
        Directory.CreateDirectory("Build");
        var report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
        {
            scenes = scenes,
            locationPathName = "Build/KolaCikolata.apk",
            target = BuildTarget.Android,
            options = BuildOptions.None
        });
        Debug.Log("[Kola] Sonuc: " + report.summary.result + " -> Build/KolaCikolata.apk");
        if (Application.isBatchMode)
            EditorApplication.Exit(report.summary.result == UnityEditor.Build.Reporting.BuildResult.Succeeded ? 0 : 1);
    }

    class NaturalComparer : System.Collections.Generic.IComparer<string>
    {
        public int Compare(string a, string b)
        {
            return Key(a).CompareTo(Key(b));
        }
        static int Key(string p)
        {
            var d = new string(Path.GetFileNameWithoutExtension(p).Where(char.IsDigit).ToArray());
            return d.Length == 0 ? -1 : int.Parse(d);
        }
    }
}
