using UnityEditor;
using UnityEngine;

public static class RidingSetup
{
    public static void RunBatch()
    {
        try
        {
            const string path = "Assets/Characters/ForgottenKnight/ForgottenKnight.prefab";
            var root = PrefabUtility.LoadPrefabContents(path);
            if (!root.GetComponent<KnightRiding>()) root.AddComponent<KnightRiding>();
            if (!root.GetComponent<CapeSpring>()) root.AddComponent<CapeSpring>();
            if (!root.GetComponent<ArmorWeather>()) root.AddComponent<ArmorWeather>();
            PrefabUtility.SaveAsPrefabAsset(root, path); PrefabUtility.UnloadPrefabContents(root);
            Debug.Log("[Riding] added to knight prefab");
            EditorApplication.Exit(0);
        }
        catch (System.Exception e) { Debug.LogError("[Riding] " + e); EditorApplication.Exit(1); }
    }
}
