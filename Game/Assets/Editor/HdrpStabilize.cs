using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.HighDefinition;

// Stable HDRP showcase: DX11, screen-space reflections/AO instead of ray tracing, neutral daylight.
public static class HdrpStabilize
{
    public static void RunBatch()
    {
        try
        {
            PlayerSettings.SetUseDefaultGraphicsAPIs(BuildTarget.StandaloneWindows64, false);
            PlayerSettings.SetGraphicsAPIs(BuildTarget.StandaloneWindows64, new[] { GraphicsDeviceType.Direct3D11 });
            foreach (var g in AssetDatabase.FindAssets("t:VolumeProfile", new[] { "Assets/Settings" }))
            {
                var p = AssetDatabase.LoadAssetAtPath<VolumeProfile>(AssetDatabase.GUIDToAssetPath(g));
                if (p.TryGet<ScreenSpaceReflection>(out var ssr)) { ssr.tracing.Override(RayCastingMode.RayMarching); }
                if (p.TryGet<ScreenSpaceAmbientOcclusion>(out var ao)) ao.rayTracing.Override(false);
                if (p.TryGet<ColorAdjustments>(out var ca)) ca.saturation.Override(-12f);
                if (p.TryGet<Exposure>(out var ex)) ex.compensation.Override(-0.3f);
                EditorUtility.SetDirty(p);
            }
            foreach (var path in new[] { "Assets/Scenes/KnightRealForest.unity", "Assets/Scenes/KnightIceAge.unity" })
            {
                var sc = EditorSceneManager.OpenScene(path);
                foreach (var l in Object.FindObjectsByType<Light>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                {
                    var hd = l.GetComponent<HDAdditionalLightData>(); if (hd) hd.useRayTracedShadows = false;
                    if (l.type == LightType.Directional) { l.colorTemperature = 5800f; l.transform.rotation = Quaternion.Euler(35f, -55f, 0f); }
                }
                EditorSceneManager.SaveScene(sc);
            }
            AssetDatabase.SaveAssets();
            Debug.Log("[Stabilize] DX11 + screen-space effects, neutral sun");
            EditorApplication.Exit(0);
        }
        catch (System.Exception e) { Debug.LogError("[Stabilize] " + e); EditorApplication.Exit(1); }
    }
}
