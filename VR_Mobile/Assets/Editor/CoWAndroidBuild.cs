// Menu "CoW > Build Android APK" builds the phone version to "<project>/../Builds/Android/ChroniclesOfTheWarrior.apk".
// It can also be started by creating "<project>/../_playtest/build_android.txt" (used for remote builds).
// Progress and the result are written to "<project>/../_playtest/android_build.txt".
using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;

[InitializeOnLoad]
static class CoWAndroidBuild
{
    static double next;
    static string Dir => Path.GetFullPath(Path.Combine(Application.dataPath, "..", "_playtest"));
    static string Out => Path.GetFullPath(Path.Combine(Application.dataPath, "..", "Builds", "Android", "ChroniclesOfTheWarrior.apk"));

    static CoWAndroidBuild()
    {
        EditorApplication.update += () =>
        {
            if (EditorApplication.timeSinceStartup < next || EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.isCompiling || BuildPipeline.isBuildingPlayer) return;
            next = EditorApplication.timeSinceStartup + 2.0;
            string sw = Path.Combine(Dir, "switch_windows.txt");
            if (File.Exists(sw)) { File.Move(sw, sw + "." + DateTime.Now.Ticks + ".done"); EditorApplication.delayCall += () => { Log("Switching to Windows (PC / VR) ..."); bool ok = EditorUserBuildSettings.SwitchActiveBuildTarget(BuildTargetGroup.Standalone, BuildTarget.StandaloneWindows64); Log("Switched to Windows: " + ok); }; return; }
            string trig = Path.Combine(Dir, "build_android.txt");
            if (!File.Exists(trig)) return;
            File.Delete(trig);
            EditorApplication.delayCall += Build;
        };
    }

    static void Log(string s)
    {
        Directory.CreateDirectory(Dir);
        File.AppendAllText(Path.Combine(Dir, "android_build.txt"), DateTime.Now.ToString("HH:mm:ss ") + s + "\n");
        Debug.Log("[CoW Android] " + s);
    }

    [MenuItem("CoW/Switch to Windows (PC + VR)")]
    public static void ToWindows() => EditorUserBuildSettings.SwitchActiveBuildTarget(BuildTargetGroup.Standalone, BuildTarget.StandaloneWindows64);

    [MenuItem("CoW/Build Android APK")]
    public static void Build()
    {
        Directory.CreateDirectory(Dir); File.WriteAllText(Path.Combine(Dir, "android_build.txt"), "");
        try
        {
            Log("Setting up Android player settings");
            var nt = NamedBuildTarget.Android;
            PlayerSettings.companyName = "MM806 Group";
            PlayerSettings.productName = "Chronicles of the Warrior";
            PlayerSettings.SetApplicationIdentifier(nt, "com.mm806.chroniclesofthewarrior");
            PlayerSettings.bundleVersion = "1.0";
            PlayerSettings.Android.bundleVersionCode = 1;
            PlayerSettings.SetScriptingBackend(nt, ScriptingImplementation.IL2CPP);
            PlayerSettings.Android.targetArchitectures = AndroidArchitecture.ARM64;
            PlayerSettings.Android.minSdkVersion = AndroidSdkVersions.AndroidApiLevel26;
            PlayerSettings.defaultInterfaceOrientation = UIOrientation.AutoRotation;
            PlayerSettings.allowedAutorotateToLandscapeLeft = PlayerSettings.allowedAutorotateToLandscapeRight = true;
            PlayerSettings.allowedAutorotateToPortrait = PlayerSettings.allowedAutorotateToPortraitUpsideDown = false;
            PlayerSettings.Android.renderOutsideSafeArea = true;
            PlayerSettings.SetUseDefaultGraphicsAPIs(BuildTarget.Android, false);
            PlayerSettings.SetGraphicsAPIs(BuildTarget.Android, new[] { UnityEngine.Rendering.GraphicsDeviceType.Vulkan, UnityEngine.Rendering.GraphicsDeviceType.OpenGLES3 });
            EditorUserBuildSettings.androidBuildSubtarget = MobileTextureSubtarget.ASTC;
            EditorUserBuildSettings.buildAppBundle = false;
            KeepShaders();
            Branding();

            var scenes = EditorBuildSettings.scenes.Where(s => s.enabled).Select(s => s.path).ToArray();
            Log("Scenes: " + string.Join(", ", scenes));
            Directory.CreateDirectory(Path.GetDirectoryName(Out));
            Log("Building (first time takes long: every texture is re-compressed for phones) ...");
            var rep = BuildPipeline.BuildPlayer(new BuildPlayerOptions
            {
                scenes = scenes, locationPathName = Out, target = BuildTarget.Android,
                targetGroup = BuildTargetGroup.Android, options = BuildOptions.None
            });
            var sum = rep.summary;
            Log($"RESULT {sum.result}  errors {sum.totalErrors}  warnings {sum.totalWarnings}  size {sum.totalSize / 1048576} MB  time {sum.totalTime}");
            foreach (var step in rep.steps) foreach (var m in step.messages)
                if (m.type == LogType.Error || m.type == LogType.Exception) Log("ERR " + m.content.Split('\n')[0]);
            if (sum.result == BuildResult.Succeeded) Log("APK: " + Out);
        }
        catch (Exception e) { Log("EXCEPTION " + e.Message); }
    }

    // Our splash logo instead of "Made with Unity", and our app icon (Unity 6 lets every plan turn the Unity logo off)
    [MenuItem("CoW/Apply Logo + Icon")]
    public static void Branding()
    {
        const string logoPath = "Assets/Branding/CoW_Logo.png", iconPath = "Assets/Branding/CoW_Icon.png";
        if (AssetImporter.GetAtPath(logoPath) is TextureImporter li && li.textureType != TextureImporterType.Sprite)
        { li.textureType = TextureImporterType.Sprite; li.alphaIsTransparency = true; li.mipmapEnabled = false; li.SaveAndReimport(); }
        if (AssetImporter.GetAtPath(iconPath) is TextureImporter ii && ii.textureType != TextureImporterType.Default) { ii.textureType = TextureImporterType.Default; ii.SaveAndReimport(); }
        var logo = AssetDatabase.LoadAssetAtPath<Sprite>(logoPath); var icon = AssetDatabase.LoadAssetAtPath<Texture2D>(iconPath);
        PlayerSettings.SplashScreen.show = true;
        PlayerSettings.SplashScreen.showUnityLogo = false;
        PlayerSettings.SplashScreen.unityLogoStyle = PlayerSettings.SplashScreen.UnityLogoStyle.LightOnDark;
        PlayerSettings.SplashScreen.animationMode = PlayerSettings.SplashScreen.AnimationMode.Dolly;
        PlayerSettings.SplashScreen.backgroundColor = new Color(0.04f, 0.04f, 0.05f);
        PlayerSettings.SplashScreen.overlayOpacity = 0f;
        if (logo) PlayerSettings.SplashScreen.logos = new[] { PlayerSettings.SplashScreenLogo.Create(2.5f, logo) };
        if (icon)
        {
            PlayerSettings.SetIcons(NamedBuildTarget.Unknown, new[] { icon }, IconKind.Any);
            // Android: fill every icon slot (adaptive = background + foreground layers, the others = the full icon)
            var fg = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/Branding/CoW_IconFG.png"); var bg = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/Branding/CoW_IconBG.png");
            int filled = 0;
            foreach (var kind in PlayerSettings.GetSupportedIconKinds(NamedBuildTarget.Android))
            {
                var icons = PlayerSettings.GetPlatformIcons(NamedBuildTarget.Android, kind);
                foreach (var pi in icons) { if (pi.maxLayerCount > 1 && fg && bg) pi.SetTextures(bg, fg); else pi.SetTextures(icon); filled++; }
                PlayerSettings.SetPlatformIcons(NamedBuildTarget.Android, kind, icons);
            }
            Log("Android icon slots filled: " + filled);
        }
        Log("Logo + icon applied (Unity splash logo off: " + !PlayerSettings.SplashScreen.showUnityLogo + ")");
    }

    // Shaders that scripts create with Shader.Find but no scene material uses: keep them in the build
    // through tiny materials in Resources (cheaper than "Always Included Shaders", which compiles every variant).
    static void KeepShaders()
    {
        const string folder = "Assets/Resources/CoWKeepShaders";
        if (!AssetDatabase.IsValidFolder(folder)) AssetDatabase.CreateFolder("Assets/Resources", "CoWKeepShaders");
        foreach (var name in new[] { "Skybox/Procedural", "Chronicles/Rainbow", "Sprites/Default", "Universal Render Pipeline/Particles/Unlit", "Universal Render Pipeline/Unlit", "Universal Render Pipeline/Lit", "Universal Render Pipeline/Terrain/Lit" })
        {
            var sh = Shader.Find(name); if (!sh) { Log("shader not found: " + name); continue; }
            string path = folder + "/Keep_" + name.Replace('/', '_').Replace(' ', '_') + ".mat";
            if (AssetDatabase.LoadAssetAtPath<Material>(path)) continue;
            AssetDatabase.CreateAsset(new Material(sh), path);
        }
        AssetDatabase.SaveAssets();
    }
}
