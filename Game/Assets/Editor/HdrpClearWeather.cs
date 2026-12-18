using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.HighDefinition;

// HDRP showcase in clear weather: storm off, thin fog, bounded auto-exposure.
public static class HdrpClearWeather
{
    public static void RunBatch()
    {
        try
        {
            var sc = EditorSceneManager.OpenScene("Assets/Scenes/KnightRealForest.unity");
            var storm = sc.GetRootGameObjects().FirstOrDefault(g => g.name == "Storm"); if (storm) storm.SetActive(false);
            EditorSceneManager.SaveScene(sc);
            foreach (var g in AssetDatabase.FindAssets("t:VolumeProfile", new[] { "Assets/Settings" }))
            {
                var p = AssetDatabase.LoadAssetAtPath<VolumeProfile>(AssetDatabase.GUIDToAssetPath(g));
                if (p.TryGet<Fog>(out var f)) { f.meanFreePath.Override(400f); f.enableVolumetricFog.Override(false); }
                if (p.TryGet<Exposure>(out var e)) { e.limitMin.Override(10f); e.limitMax.Override(15f); e.compensation.Override(0f); }
                EditorUtility.SetDirty(p);
            }
            AssetDatabase.SaveAssets();
            Debug.Log("[Clear] done"); EditorApplication.Exit(0);
        }
        catch (System.Exception e) { Debug.LogError("[Clear] " + e); EditorApplication.Exit(1); }
    }
}
