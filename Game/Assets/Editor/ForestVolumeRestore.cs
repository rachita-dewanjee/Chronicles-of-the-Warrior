using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.HighDefinition;

// The forest's daytime profile had been saved empty (its effects were never written into the asset), so the scene fell
// back to defaults and looked washed out. Rebuild it with the effects saved inside the profile file this time.
public static class ForestVolumeRestore
{
    const string P = "Assets/Settings/HDRP_Forest_Volume.asset";

    public static void RunBatch()
    {
        try
        {
            var scene = EditorSceneManager.OpenScene("Assets/Scenes/KnightRealForest.unity");
            var prof = AssetDatabase.LoadAssetAtPath<VolumeProfile>(P);
            if (!prof) { prof = ScriptableObject.CreateInstance<VolumeProfile>(); AssetDatabase.CreateAsset(prof, P); }
            foreach (var c in prof.components.ToArray()) { prof.Remove(c.GetType()); Object.DestroyImmediate(c, true); }

            prof.Add<VisualEnvironment>(true).skyType.Override((int)SkyType.PhysicallyBased);
            prof.Add<PhysicallyBasedSky>(true);
            var clouds = prof.Add<VolumetricClouds>(true); clouds.enable.Override(true); clouds.cloudPreset = VolumetricClouds.CloudPresets.Sparse;
            var fog = prof.Add<Fog>(true); fog.enabled.Override(true); fog.enableVolumetricFog.Override(true);
            fog.meanFreePath.Override(220f); fog.maximumHeight.Override(60f); fog.albedo.Override(new Color(0.85f, 0.88f, 0.85f)); fog.anisotropy.Override(0.6f);
            var ex = prof.Add<Exposure>(true); ex.mode.Override(ExposureMode.Automatic); ex.compensation.Override(-0.3f);
            ex.limitMin.Override(10f); ex.limitMax.Override(15f);                     // keeps bright sky/rain from washing the scene white
            var ssr = prof.Add<ScreenSpaceReflection>(true); ssr.enabled.Override(true); ssr.tracing.Override(RayCastingMode.RayTracing);
            var gi = prof.Add<GlobalIllumination>(true); gi.enable.Override(true); gi.tracing.Override(RayCastingMode.RayTracing);
            prof.Add<ScreenSpaceAmbientOcclusion>(true).rayTracing.Override(true);
            prof.Add<RayTracingSettings>(true);
            prof.Add<Tonemapping>(true).mode.Override(TonemappingMode.ACES);
            var ca = prof.Add<ColorAdjustments>(true); ca.contrast.Override(12f); ca.saturation.Override(6f); ca.colorFilter.Override(new Color(1f, 0.99f, 0.97f));
            prof.Add<Bloom>(true).intensity.Override(0.08f);
            prof.Add<ContactShadows>(true).enable.Override(true);
            prof.Add<MicroShadowing>(true).enable.Override(true);
            var dof = prof.Add<DepthOfField>(true); dof.focusMode.Override(DepthOfFieldMode.Manual);
            dof.nearFocusStart.Override(0f); dof.nearFocusEnd.Override(0f); dof.farFocusStart.Override(90f); dof.farFocusEnd.Override(300f);
            var mb = prof.Add<MotionBlur>(true); mb.intensity.Override(0f);
            foreach (var c in prof.components) if (!AssetDatabase.IsSubAsset(c)) AssetDatabase.AddObjectToAsset(c, prof);
            EditorUtility.SetDirty(prof);

            var vol = Object.FindObjectsByType<Volume>(FindObjectsSortMode.None).FirstOrDefault(v => v.name == "HDRP Volume");
            if (vol) { vol.sharedProfile = prof; EditorUtility.SetDirty(vol); }
            EditorSceneManager.SaveScene(scene); AssetDatabase.SaveAssets();
            Debug.Log($"[ForestVol] rebuilt with {prof.components.Count} effects"); EditorApplication.Exit(0);
        }
        catch (System.Exception e) { Debug.LogError("[ForestVol] " + e); EditorApplication.Exit(1); }
    }
}
