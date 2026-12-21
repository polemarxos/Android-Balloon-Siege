using System;
using System.IO;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEngine;
#if UNITY_ANDROID
using UnityEditor.Android;
#endif

namespace BalloonSiege.EditorTools
{
    /// <summary>
    /// Project setup + the Android build entry point used by GitHub Actions (GameCI).
    /// Menu: Balloon Siege > Configure Project (creates the scene, sets Android player settings and the icon).
    /// </summary>
    public static class SiegeBuild
    {
        const string ScenePath = "Assets/BalloonSiege/Scenes/Main.unity";
        const string IconPath = "Assets/BalloonSiege/Icon/icon.png";
        const string IconBgPath = "Assets/BalloonSiege/Icon/icon_bg.png";
        const string IconFgPath = "Assets/BalloonSiege/Icon/icon_fg.png";

        [MenuItem("Balloon Siege/Configure Project")]
        public static void Configure()
        {
            EnsureScene();

            PlayerSettings.productName = "Balloon Siege";
            PlayerSettings.companyName = "polemarxos";
            // the version name comes from version.txt (the CI build can still override it)
            PlayerSettings.bundleVersion = System.IO.File.Exists("version.txt") ? System.IO.File.ReadAllText("version.txt").Trim() : "1.0.0";
            PlayerSettings.SetApplicationIdentifier(NamedBuildTarget.Android, "com.polemarxos.balloonsiege");
            PlayerSettings.SetScriptingBackend(NamedBuildTarget.Android, ScriptingImplementation.IL2CPP);
            PlayerSettings.Android.targetArchitectures = AndroidArchitecture.ARM64 | AndroidArchitecture.ARMv7;
            PlayerSettings.Android.minSdkVersion = AndroidSdkVersions.AndroidApiLevel24;
            PlayerSettings.Android.forceInternetPermission = true; // online co-op through the Agora server (MQTT over TCP)

            PlayerSettings.defaultInterfaceOrientation = UIOrientation.AutoRotation;
            PlayerSettings.allowedAutorotateToPortrait = false;
            PlayerSettings.allowedAutorotateToPortraitUpsideDown = false;
            PlayerSettings.allowedAutorotateToLandscapeLeft = true;
            PlayerSettings.allowedAutorotateToLandscapeRight = true;
            PlayerSettings.SplashScreen.backgroundColor = new Color(0.11f, 0.1f, 0.23f);
            PlayerSettings.runInBackground = false;

            ApplyIcons();
            AssetDatabase.SaveAssets();
            Debug.Log("[BalloonSiege] Project configured.");
        }

        static Texture2D LoadTex(string path)
        {
            AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceSynchronousImport);
            var imp = AssetImporter.GetAtPath(path) as TextureImporter;
            if (imp != null && (imp.textureCompression != TextureImporterCompression.Uncompressed || imp.mipmapEnabled || !imp.alphaIsTransparency))
            {
                imp.textureType = TextureImporterType.Default;
                imp.textureCompression = TextureImporterCompression.Uncompressed;
                imp.mipmapEnabled = false;
                imp.alphaIsTransparency = true;
                imp.npotScale = TextureImporterNPOTScale.None;
                imp.SaveAndReimport();
            }
            return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        }

        static void ApplyIcons()
        {
            var icon = LoadTex(IconPath);
            if (icon == null) { Debug.LogWarning("[BalloonSiege] icon missing: " + IconPath); return; }
            var bg = LoadTex(IconBgPath);
            var fg = LoadTex(IconFgPath);

            // Default icon (used by every platform unless overridden)
            PlayerSettings.SetIcons(NamedBuildTarget.Unknown, new[] { icon }, IconKind.Any);

#if UNITY_ANDROID
            // Android: legacy, round and adaptive (background + foreground layers) icons
            SetKind(AndroidPlatformIconKind.Legacy, icon, null);
            SetKind(AndroidPlatformIconKind.Round, icon, null);
            if (bg != null && fg != null) SetKind(AndroidPlatformIconKind.Adaptive, bg, fg);
#endif
        }

        static void SetKind(PlatformIconKind kind, Texture2D layer0, Texture2D layer1)
        {
            var icons = PlayerSettings.GetPlatformIcons(NamedBuildTarget.Android, kind);
            foreach (var pi in icons)
            {
                if (layer1 != null && pi.maxLayerCount >= 2) pi.SetTextures(layer0, layer1);
                else pi.SetTexture(layer0);
            }
            PlayerSettings.SetPlatformIcons(NamedBuildTarget.Android, kind, icons);
        }

        static void EnsureScene()
        {
            if (!File.Exists(ScenePath))
            {
                Directory.CreateDirectory(Path.GetDirectoryName(ScenePath));
                var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
                var camGo = new GameObject("Main Camera") { tag = "MainCamera" };
                camGo.AddComponent<Camera>();
                camGo.AddComponent<AudioListener>();
                var sun = new GameObject("Sun").AddComponent<Light>();
                sun.type = LightType.Directional;
                EditorSceneManager.SaveScene(scene, ScenePath);
                AssetDatabase.Refresh();
            }
            EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(ScenePath, true) };
        }

        /// <summary>Entry point for CI: -executeMethod BalloonSiege.EditorTools.SiegeBuild.BuildAndroid</summary>
        public static void BuildAndroid()
        {
            Configure();

            string path = Arg("-customBuildPath") ?? "Builds/Android/BalloonSiege.apk";
            if (!path.EndsWith(".apk") && !path.EndsWith(".aab")) path = Path.Combine(path, "BalloonSiege.apk");
            if (int.TryParse(Arg("-androidVersionCode"), out int code) && code > 0) PlayerSettings.Android.bundleVersionCode = code;
            // Signing: CI must use the permanent key (a throwaway debug key would block updates on phones)
            string ks = Arg("-androidKeystoreName"), ksPass = Arg("-androidKeystorePass");
            string alias = Arg("-androidKeyaliasName"), aliasPass = Arg("-androidKeyaliasPass");
            if (!string.IsNullOrEmpty(ks) && File.Exists(ks) && !string.IsNullOrEmpty(ksPass))
            {
                PlayerSettings.Android.useCustomKeystore = true;
                PlayerSettings.Android.keystoreName = Path.GetFullPath(ks);
                PlayerSettings.Android.keystorePass = ksPass;
                PlayerSettings.Android.keyaliasName = alias;
                PlayerSettings.Android.keyaliasPass = aliasPass;
                Debug.Log("[BalloonSiege] Signing with the release key");
            }
            else
            {
                // No release key yet: Unity signs with a debug key. The APK works, but once the
                // permanent key is added (secrets ANDROID_KEYSTORE_BASE64 / ANDROID_KEYSTORE_PASS)
                // the first release-signed build needs an uninstall + reinstall once.
                PlayerSettings.Android.useCustomKeystore = false;
                Debug.LogWarning("[BalloonSiege] No release signing key in the repo secrets: building with a debug key.");
            }
            string ver = Arg("-versionName");
            if (!string.IsNullOrEmpty(ver)) PlayerSettings.bundleVersion = ver;
            EditorUserBuildSettings.buildAppBundle = path.EndsWith(".aab");
            Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(path)));

            var report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
            {
                scenes = new[] { ScenePath },
                locationPathName = path,
                target = BuildTarget.Android,
                options = BuildOptions.None,
            });
            Debug.Log("[BalloonSiege] Build " + report.summary.result + " -> " + path + " (" + report.summary.totalSize / (1024 * 1024) + " MB)");
            if (report.summary.result != BuildResult.Succeeded) EditorApplication.Exit(1);
        }

        /// <summary>Desktop Linux build, used only by the build server to take the store screenshots.</summary>
        public static void BuildLinux()
        {
            Configure();
            string path = Arg("-customBuildPath") ?? "Builds/Linux/BalloonSiege.x86_64";
            if (!path.EndsWith(".x86_64")) path = Path.Combine(path, "BalloonSiege.x86_64");
            PlayerSettings.SetScriptingBackend(NamedBuildTarget.Standalone, ScriptingImplementation.Mono2x);
            PlayerSettings.fullScreenMode = FullScreenMode.Windowed;
            PlayerSettings.defaultScreenWidth = 2340;
            PlayerSettings.defaultScreenHeight = 1080;
            PlayerSettings.resizableWindow = true;
            PlayerSettings.runInBackground = true;
            PlayerSettings.usePlayerLog = true;
            Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(path)));
            var report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
            {
                scenes = new[] { ScenePath },
                locationPathName = path,
                target = BuildTarget.StandaloneLinux64,
                options = BuildOptions.None,
            });
            Debug.Log("[BalloonSiege] Linux build " + report.summary.result + " -> " + path);
            if (report.summary.result != BuildResult.Succeeded) EditorApplication.Exit(1);
        }

        static string Arg(string name)
        {
            var a = Environment.GetCommandLineArgs();
            for (int i = 0; i < a.Length - 1; i++) if (a[i] == name) return a[i + 1];
            return null;
        }
    }
}
