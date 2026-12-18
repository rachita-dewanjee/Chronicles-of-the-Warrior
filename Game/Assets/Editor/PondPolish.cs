using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.HighDefinition;

// Brighter grade + mirror-like pond: murky dark water so reflections (sky, trees) are the main highlight, not the mud bed.
public static class PondPolish
{
    public static void RunBatch()
    {
        var s = EditorSceneManager.OpenScene("Assets/Scenes/PondGlade.unity");
        var prof = AssetDatabase.LoadAssetAtPath<VolumeProfile>("Assets/Scenes/PondGlade_Look.asset");
        if (prof && prof.TryGet<ColorAdjustments>(out var ca)) { ca.postExposure.Override(0.7f); ca.contrast.Override(6f); ca.saturation.Override(-6f); ca.colorFilter.Override(new Color(0.96f, 1f, 1.02f)); }
        if (prof) { var wb = prof.TryGet<WhiteBalance>(out var w0) ? w0 : prof.Add<WhiteBalance>(true); wb.temperature.Override(-12f); wb.tint.Override(3f);   /* kill the yellow cast: cool cyan-green like the reference */ }   // reference: cool teal-green forest
        if (prof) { var smh = prof.TryGet<ShadowsMidtonesHighlights>(out var s0) ? s0 : prof.Add<ShadowsMidtonesHighlights>(true);   // teal shadows, warm highlights
            smh.shadows.Override(new Vector4(0.88f, 1f, 1.1f, 0.02f)); smh.midtones.Override(new Vector4(0.96f, 1f, 1.03f, 0f)); smh.highlights.Override(new Vector4(1f, 1f, 0.99f, -0.02f));
            var lgg = prof.TryGet<LiftGammaGain>(out var l0) ? l0 : prof.Add<LiftGammaGain>(true); lgg.lift.Override(new Vector4(0.97f, 1f, 1.03f, 0.02f)); lgg.gain.Override(new Vector4(0.99f, 1f, 1.01f, 0f));   // no crushed blacks
            var fog = prof.TryGet<Fog>(out var f0) ? f0 : prof.Add<Fog>(true);   // god-ray fog: almost no haze, strong forward scatter so only the sun shafts show
            fog.enabled.Override(true); fog.enableVolumetricFog.Override(true); fog.meanFreePath.Override(260f); fog.anisotropy.Override(0.88f);
            fog.albedo.Override(Color.white); fog.baseHeight.Override(0f); fog.maximumHeight.Override(14f); fog.depthExtent.Override(80f); }
        if (prof && prof.TryGet<Vignette>(out var vg)) vg.intensity.Override(0.3f);
        if (prof) EditorUtility.SetDirty(prof);
        var w = Object.FindAnyObjectByType<WaterSurface>();
        if (w)
        {
            w.absorptionDistance = 0.7f; w.refractionColor = new Color(0.06f, 0.13f, 0.11f); w.scatteringColor = new Color(0.02f, 0.07f, 0.06f);
            w.ambientScattering = 0.04f; w.heightScattering = 0.05f; w.directLightBodyScattering = 0.15f; w.directLightTipScattering = 0.25f;
            w.startSmoothness = 0.97f; w.endSmoothness = 0.95f; EditorUtility.SetDirty(w);
        }
        foreach (var lv in Object.FindObjectsByType<LocalVolumetricFog>(FindObjectsSortMode.None)) { lv.gameObject.SetActive(false); EditorUtility.SetDirty(lv.gameObject); }   // no fog at all   // thinner pond mist: no washed-out haze
        foreach (var l in Object.FindObjectsByType<Light>(FindObjectsSortMode.None)) if (l.type == LightType.Directional) { l.color = new Color(1f, 0.985f, 0.96f); l.transform.rotation = Quaternion.Euler(20f, 305f, 0f); EditorUtility.SetDirty(l.transform); PrefabUtility.RecordPrefabInstancePropertyModifications(l.transform); Debug.Log($"[Polish] sun {l.name} -> {l.transform.eulerAngles} parent {(l.transform.parent ? l.transform.parent.name : "-")}");   /* lower sun: shines through the canopy, long shafts */ var hl = l.GetComponent<HDAdditionalLightData>(); if (hl) { hl.shadowDimmer = 1f; hl.volumetricDimmer = 14f; hl.volumetricShadowDimmer = 1f; } EditorUtility.SetDirty(l); }   // clean warm sun for crisp shafts / dappled shade
        var ls = GameObject.Find("Light Shafts") ?? new GameObject("Light Shafts"); ls.transform.position = new Vector3(0f, 0f, 0f); ls.SetActive(false);   // beam cards looked fake: volumetric shafts only
        if (prof && prof.TryGet<Tonemapping>(out var tm)) Debug.Log($"[Polish] tonemap {tm.mode.value} active {tm.active}");
        foreach (var path in new[] { "Assets/ALP_Assets", "Assets/DreamTree2" })   // leaves: translucent so sun glows through them, matte, cleaner cutout
            foreach (var g in AssetDatabase.FindAssets("t:Material", new[] { path }))
            {
                var m = AssetDatabase.LoadAssetAtPath<Material>(AssetDatabase.GUIDToAssetPath(g)); if (!m || !m.HasProperty("_AlphaCutoff") || m.GetFloat("_AlphaCutoffEnable") < 0.5f) continue;
                m.SetFloat("_MaterialID", 1f); m.SetFloat("_TransmissionEnable", 0f);   /* default diffusion profile tinted leaves pink */ m.SetFloat("_Smoothness", 0.15f); m.SetFloat("_AlphaCutoff", 0.5f);
                HDMaterial.ValidateMaterial(m); EditorUtility.SetDirty(m);
            }
        foreach (var ws in Object.FindObjectsByType<WindSway>(FindObjectsSortMode.None)) { ws.flutter = Mathf.Min(ws.flutter, 2f); EditorUtility.SetDirty(ws); }   // less leaf jitter / shimmer
        foreach (var dn in Object.FindObjectsByType<DayNightToggle>(FindObjectsSortMode.None)) { var d0 = dn.sunTravelDir; var flat = new Vector3(d0.x, 0f, d0.z).normalized; dn.sunTravelDir = flat * Mathf.Cos(20f * Mathf.Deg2Rad) + Vector3.down * Mathf.Sin(20f * Mathf.Deg2Rad); EditorUtility.SetDirty(dn); Debug.Log($"[Polish] daynight sun {d0} -> {dn.sunTravelDir}"); }   // low sun behind the canopy: god rays
        Debug.Log($"[Polish] profile {(bool)prof} water {(bool)w}");
        EditorSceneManager.SaveScene(s); AssetDatabase.SaveAssets(); EditorApplication.Exit(0);
    }
}
