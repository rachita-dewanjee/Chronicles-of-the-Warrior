using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.HighDefinition;

// AAA look pass for PondGlade: low warm sun with volumetric shafts, ground-hugging volumetric fog, RT bounce light,
// teal-shadow / amber-highlight grade, ACES, light bloom, vignette, grain. Added as a high-priority volume on top.
public static class PondGladeLook
{
    public static void RunBatch()
    {
        var scene = EditorSceneManager.OpenScene("Assets/Scenes/PondGlade.unity");
        var old = GameObject.Find("AAA Look Volume"); if (old) Object.DestroyImmediate(old);
        var p = ScriptableObject.CreateInstance<VolumeProfile>();
        var fog = p.Add<Fog>(true); fog.enabled.Override(true); fog.enableVolumetricFog.Override(true); fog.meanFreePath.Override(70f);
        fog.baseHeight.Override(0f); fog.maximumHeight.Override(14f); fog.albedo.Override(new Color(1f, 0.93f, 0.82f)); fog.anisotropy.Override(0.7f);   // forward scattering = sun shafts
        var gi = p.Add<GlobalIllumination>(true); gi.enable.Override(true); gi.tracing.Override(RayCastingMode.RayTracing);
        p.Add<Tonemapping>(true).mode.Override(TonemappingMode.ACES);
        var ca = p.Add<ColorAdjustments>(true); ca.contrast.Override(18f); ca.saturation.Override(-8f); ca.postExposure.Override(0.2f);
        var st = p.Add<SplitToning>(true); st.shadows.Override(new Color(0.35f, 0.5f, 0.55f)); st.highlights.Override(new Color(0.85f, 0.65f, 0.4f)); st.balance.Override(-15f);
        var smh = p.Add<ShadowsMidtonesHighlights>(true); smh.shadows.Override(new Vector4(0.95f, 1f, 1.05f, -0.05f));
        var bl = p.Add<Bloom>(true); bl.intensity.Override(0.25f); bl.scatter.Override(0.65f);
        var vg = p.Add<Vignette>(true); vg.intensity.Override(0.28f); vg.smoothness.Override(0.45f);
        var fg = p.Add<FilmGrain>(true); fg.type.Override(FilmGrainLookup.Thin1); fg.intensity.Override(0.15f);
        p.Add<ChromaticAberration>(true).intensity.Override(0.05f);
        AssetDatabase.DeleteAsset("Assets/Scenes/PondGlade_Look.asset"); AssetDatabase.CreateAsset(p, "Assets/Scenes/PondGlade_Look.asset");
        foreach (var c in p.components) AssetDatabase.AddObjectToAsset(c, p);
        var v = new GameObject("AAA Look Volume").AddComponent<Volume>(); v.isGlobal = true; v.priority = 60; v.sharedProfile = p;

        // lighting: low golden sun raking through the trees, volumetric shafts, soft RT shadows
        foreach (var l in Object.FindObjectsByType<Light>(FindObjectsSortMode.None))
        {
            if (l.type != LightType.Directional || !l.enabled) continue;
            l.transform.rotation = Quaternion.Euler(22f, -35f, 0f); l.useColorTemperature = true; l.colorTemperature = 4300f;
            var hd = l.GetComponent<HDAdditionalLightData>(); if (hd) { hd.volumetricDimmer = 1.6f; hd.useRayTracedShadows = true; }
            Debug.Log("[Look] sun " + l.name);
        }
        EditorSceneManager.SaveScene(scene); Debug.Log("[Look] done"); EditorApplication.Exit(0);
    }
}
