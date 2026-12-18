using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

public static class RainSetup
{
    [MenuItem("Tools/Environment/Add Storm To Knight Real Forest")]
    public static void Run()
    {
        var scene = EditorSceneManager.OpenScene("Assets/Scenes/KnightRealForest.unity");
        var old = GameObject.Find("Storm"); if (old) Object.DestroyImmediate(old);
        var storm = new GameObject("Storm").AddComponent<RainStorm>();
        storm.thunderClips = new AudioClip[0];
        // Optional sounds: any clips placed in Assets/Audio/Storm named rain* / thunder* are picked up
        foreach (var g in AssetDatabase.FindAssets("t:AudioClip", new[] { "Assets/Audio/Storm" }))
        {
            var c = AssetDatabase.LoadAssetAtPath<AudioClip>(AssetDatabase.GUIDToAssetPath(g));
            if (c.name.ToLower().StartsWith("rain")) storm.rainLoop = c;
            else if (c.name.ToLower().StartsWith("thunder")) ArrayUtility.Add(ref storm.thunderClips, c);
        }
        EditorSceneManager.SaveScene(scene);
        Debug.Log($"[Storm] added (rain audio: {(storm.rainLoop ? "yes" : "no")}, thunder clips: {storm.thunderClips?.Length ?? 0})");
    }

    public static void RunBatch()
    {
        try { if (!AssetDatabase.IsValidFolder("Assets/Audio")) AssetDatabase.CreateFolder("Assets", "Audio");
              if (!AssetDatabase.IsValidFolder("Assets/Audio/Storm")) AssetDatabase.CreateFolder("Assets/Audio", "Storm");
              Run(); EditorApplication.Exit(0); }
        catch (System.Exception e) { Debug.LogError("[Storm] " + e); EditorApplication.Exit(1); }
    }
}
