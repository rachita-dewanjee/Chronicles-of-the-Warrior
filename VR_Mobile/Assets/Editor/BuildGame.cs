using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;

// Batch: -executeMethod BuildGame.Win64  ->  Desktop\ChroniclesOfTheWarrior\ChroniclesOfTheWarrior.exe
public static class BuildGame
{
    public static void Win64()
    {
        string[] scenes = { "Assets/Scenes/PondGlade.unity", "Assets/Scenes/KnightSunsetShore.unity", "Assets/Scenes/KnightRuinedTemple.unity", "Assets/Scenes/KnightChurch.unity" };
        EditorBuildSettings.scenes = System.Array.ConvertAll(scenes, s => new EditorBuildSettingsScene(s, true));
        PlayerSettings.productName = "Chronicles of the Warrior"; PlayerSettings.companyName = "Chronicles of the Warrior";
        PlayerSettings.fullScreenMode = FullScreenMode.FullScreenWindow;
        var outDir = System.IO.Path.Combine(System.Environment.GetFolderPath(System.Environment.SpecialFolder.Desktop), "ChroniclesOfTheWarrior");
        var r = BuildPipeline.BuildPlayer(new BuildPlayerOptions { scenes = scenes, locationPathName = System.IO.Path.Combine(outDir, "ChroniclesOfTheWarrior.exe"), target = BuildTarget.StandaloneWindows64, options = BuildOptions.None });
        Debug.Log($"[Build] {r.summary.result} {r.summary.totalSize / (1024 * 1024)} MB in {r.summary.totalTime} errors={r.summary.totalErrors}");
        if (Application.isBatchMode) EditorApplication.Exit(r.summary.result == BuildResult.Succeeded ? 0 : 1);
    }
}
