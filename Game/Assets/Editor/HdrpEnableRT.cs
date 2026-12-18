using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.HighDefinition;

// Re-enables real-time ray tracing (DX12): RT reflections, RT AO, RT sun shadows. Planar probe off.
public static class HdrpEnableRT
{
    public static void RunBatch()
    {
        try
        {
            PlayerSettings.SetUseDefaultGraphicsAPIs(BuildTarget.StandaloneWindows64, false);
            PlayerSettings.SetGraphicsAPIs(BuildTarget.StandaloneWindows64, new[] { GraphicsDeviceType.Direct3D12 });
            foreach (var g in AssetDatabase.FindAssets("t:VolumeProfile", new[] { "Assets/Settings" }))
            {
                var p = AssetDatabase.LoadAssetAtPath<VolumeProfile>(AssetDatabase.GUIDToAssetPath(g));
                if (p.TryGet<ScreenSpaceReflection>(out var ssr)) ssr.tracing.Override(RayCastingMode.RayTracing);
                if (p.TryGet<ScreenSpaceAmbientOcclusion>(out var ao)) ao.rayTracing.Override(true);
                EditorUtility.SetDirty(p);
            }
            var sc = EditorSceneManager.OpenScene("Assets/Scenes/KnightRealForest.unity");
            foreach (var l in Object.FindObjectsByType<Light>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            { var hd = l.GetComponent<HDAdditionalLightData>(); if (hd && l.type == LightType.Directional) hd.useRayTracedShadows = true; }
            var probe = sc.GetRootGameObjects().FirstOrDefault(g => g.name == "Puddle Planar Probe"); if (probe) probe.SetActive(false);
            if (!Object.FindAnyObjectByType<FoliageToggle>()) new GameObject("Foliage Toggle").AddComponent<FoliageToggle>();
            var m = AssetDatabase.LoadAssetAtPath<Material>("Assets/Settings/HDRP_Puddle.mat");
            if (m) { m.SetFloat("_Metallic", 0.3f); m.SetFloat("_Smoothness", 0.98f); EditorUtility.SetDirty(m); }
            EditorSceneManager.SaveScene(sc); AssetDatabase.SaveAssets();
            Debug.Log("[RT] DX12 + ray-traced reflections/AO/shadows"); EditorApplication.Exit(0);
        }
        catch (System.Exception e) { Debug.LogError("[RT] " + e); EditorApplication.Exit(1); }
    }
}
