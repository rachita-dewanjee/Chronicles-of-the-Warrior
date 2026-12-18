using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering.HighDefinition;

// HDRP planar reflection probe at puddle height: true mirror of the scene (sky, knight, off-screen objects) for all puddles.
public static class HdrpPlanarProbe
{
    public static void RunBatch()
    {
        try
        {
            var sc = EditorSceneManager.OpenScene("Assets/Scenes/KnightRealForest.unity");
            var puddles = sc.GetRootGameObjects().FirstOrDefault(g => g.name == "Puddles");
            float y = puddles ? puddles.GetComponentsInChildren<MeshRenderer>(true).Average(r => r.transform.position.y) : 2f;
            var old = sc.GetRootGameObjects().FirstOrDefault(g => g.name == "Puddle Planar Probe"); if (old) Object.DestroyImmediate(old);
            var go = new GameObject("Puddle Planar Probe"); go.transform.position = new Vector3(0, y, 0);
            var probe = go.AddComponent<PlanarReflectionProbe>();
            probe.influenceVolume.shape = InfluenceShape.Box;
            probe.influenceVolume.boxSize = new Vector3(240f, 3f, 240f);
            probe.mode = ProbeSettings.Mode.Realtime;
            probe.realtimeMode = ProbeSettings.RealtimeMode.EveryFrame;
            // Water-like again now that the reflection has real content
            var m = AssetDatabase.LoadAssetAtPath<Material>("Assets/Settings/HDRP_Puddle.mat");
            if (m) { m.SetFloat("_Metallic", 0.35f); m.SetFloat("_Smoothness", 0.98f); EditorUtility.SetDirty(m); }
            EditorSceneManager.SaveScene(sc); AssetDatabase.SaveAssets();
            Debug.Log($"[Planar] probe at y={y:0.00}"); EditorApplication.Exit(0);
        }
        catch (System.Exception e) { Debug.LogError("[Planar] " + e); EditorApplication.Exit(1); }
    }
}
