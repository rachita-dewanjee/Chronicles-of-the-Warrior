using System.Linq;
using UnityEditor;
using UnityEditor.Rendering.HighDefinition;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.HighDefinition;

// HDRP showcase: activates HDRP with ray tracing (DX12), converts URP materials to HDRP Lit,
// and sets up sky, volumetric fog, exposure and ray-traced reflections / AO / sun shadows.
public static class HdrpShowcaseSetup
{
    public static void RunBatch()
    {
        try
        {
            // 1. Pipeline + DX12 + ray tracing
            var asset = ScriptableObject.CreateInstance<HDRenderPipelineAsset>();
            AssetDatabase.CreateAsset(asset, "Assets/Settings/HDRP_Showcase.asset");
            var so = new SerializedObject(asset);
            foreach (var p in new[] { "m_RenderPipelineSettings.supportRayTracing", "m_RenderPipelineSettings.supportSSR", "m_RenderPipelineSettings.supportSSAO", "m_RenderPipelineSettings.supportVolumetrics" })
            { var prop = so.FindProperty(p); if (prop != null) prop.boolValue = true; }
            so.ApplyModifiedPropertiesWithoutUndo();
            GraphicsSettings.defaultRenderPipeline = asset;
            for (int i = 0; i < QualitySettings.names.Length; i++) { QualitySettings.SetQualityLevel(i, false); QualitySettings.renderPipeline = null; }
            PlayerSettings.colorSpace = ColorSpace.Linear;
            PlayerSettings.SetUseDefaultGraphicsAPIs(BuildTarget.StandaloneWindows64, false);
            PlayerSettings.SetGraphicsAPIs(BuildTarget.StandaloneWindows64, new[] { UnityEngine.Rendering.GraphicsDeviceType.Direct3D12, UnityEngine.Rendering.GraphicsDeviceType.Direct3D11 });

            // 2. URP Lit -> HDRP Lit
            var lit = Shader.Find("HDRP/Lit"); int conv = 0;
            foreach (var g in AssetDatabase.FindAssets("t:Material", new[] { "Assets" }))
            {
                var m = AssetDatabase.LoadAssetAtPath<Material>(AssetDatabase.GUIDToAssetPath(g));
                if (!m || !m.shader || !(m.shader.name.StartsWith("Universal Render Pipeline/Lit") || m.shader.name.StartsWith("Universal Render Pipeline/Simple Lit") || m.shader.name == "Standard")) continue;
                Texture T(string n) => m.HasProperty(n) ? m.GetTexture(n) : null;
                var baseMap = T("_BaseMap") ?? T("_MainTex"); var nrm = T("_BumpMap"); var mask = T("_MetallicGlossMap"); var emi = T("_EmissionMap");
                var col = m.HasProperty("_BaseColor") ? m.GetColor("_BaseColor") : (m.HasProperty("_Color") ? m.GetColor("_Color") : Color.white);
                float met = m.HasProperty("_Metallic") ? m.GetFloat("_Metallic") : 0f, sm = m.HasProperty("_Smoothness") ? m.GetFloat("_Smoothness") : 0.5f;
                bool clip = m.HasProperty("_AlphaClip") && m.GetFloat("_AlphaClip") > 0.5f, twoSided = m.HasProperty("_Cull") && m.GetFloat("_Cull") < 0.5f;
                var emiCol = m.HasProperty("_EmissionColor") ? m.GetColor("_EmissionColor") : Color.black;
                m.shader = lit;
                m.SetTexture("_BaseColorMap", baseMap); m.SetColor("_BaseColor", col);
                if (nrm) m.SetTexture("_NormalMap", nrm);
                if (mask)
                {   // URP metal(R)/smoothness(A) map works as an HDRP mask map; force AO (G) to 1
                    m.SetTexture("_MaskMap", mask); m.SetFloat("_MetallicRemapMax", 1f); m.SetFloat("_SmoothnessRemapMax", sm);
                    m.SetFloat("_AORemapMin", 1f); m.SetFloat("_AORemapMax", 1f);
                }
                else { m.SetFloat("_Metallic", met); m.SetFloat("_Smoothness", sm); }
                if (emi) { m.SetTexture("_EmissiveColorMap", emi); m.SetColor("_EmissiveColor", emiCol * 400f); }
                m.SetFloat("_AlphaCutoffEnable", clip ? 1 : 0); m.SetFloat("_DoubleSidedEnable", twoSided ? 1 : 0);
                HDShaderUtils.ResetMaterialKeywords(m); EditorUtility.SetDirty(m); conv++;
            }
            var terrainMat = new Material(Shader.Find("HDRP/TerrainLit")); AssetDatabase.CreateAsset(terrainMat, "Assets/Settings/HDRP_Terrain.mat");

            // 3. Volume profile: sky, volumetric fog, exposure, ray-traced effects
            VolumeProfile Profile(string name, Color fogTint, float fogDist)
            {
                var p = ScriptableObject.CreateInstance<VolumeProfile>();
                var ve = p.Add<VisualEnvironment>(true); ve.skyType.Override((int)SkyType.PhysicallyBased);
                p.Add<PhysicallyBasedSky>(true);
                var fog = p.Add<Fog>(true); fog.enabled.Override(true); fog.enableVolumetricFog.Override(true); fog.meanFreePath.Override(fogDist); fog.albedo.Override(fogTint);
                var ex = p.Add<Exposure>(true); ex.mode.Override(ExposureMode.Automatic);
                var ssr = p.Add<ScreenSpaceReflection>(true); ssr.enabled.Override(true); ssr.tracing.Override(RayCastingMode.RayTracing);
                var ao = p.Add<ScreenSpaceAmbientOcclusion>(true); ao.rayTracing.Override(true);
                p.Add<RayTracingSettings>(true);
                AssetDatabase.CreateAsset(p, $"Assets/Settings/{name}.asset"); return p;
            }
            var forestProfile = Profile("HDRP_Forest_Volume", new Color(0.8f, 0.85f, 0.82f), 120f);
            var iceProfile = Profile("HDRP_Ice_Volume", new Color(0.85f, 0.92f, 1f), 80f);

            // 4. Scenes
            foreach (var (path, prof) in new[] { ("Assets/Scenes/KnightRealForest.unity", forestProfile), ("Assets/Scenes/KnightIceAge.unity", iceProfile) })
            {
                var sc = EditorSceneManager.OpenScene(path);
                foreach (var n in new[] { "Puddles", "Rainbow" }) { var go = GameObject.Find(n); if (go) go.SetActive(false); }
                foreach (var r in Object.FindObjectsByType<Renderer>(FindObjectsSortMode.None)) if (r.name == "Swirl") r.enabled = false;   // URP-only portal shader
                foreach (var v in Object.FindObjectsByType<Volume>(FindObjectsSortMode.None)) Object.DestroyImmediate(v.gameObject);
                var vol = new GameObject("HDRP Volume").AddComponent<Volume>(); vol.isGlobal = true; vol.sharedProfile = prof;
                foreach (var t in Object.FindObjectsByType<Terrain>(FindObjectsSortMode.None)) t.materialTemplate = terrainMat;
                foreach (var l in Object.FindObjectsByType<Light>(FindObjectsSortMode.None))
                {
                    var hd = l.GetComponent<HDAdditionalLightData>(); if (!hd) hd = l.gameObject.AddComponent<HDAdditionalLightData>();
                    if (l.type == LightType.Directional) { l.lightUnit = LightUnit.Lux; l.intensity = 100000f; hd.useRayTracedShadows = true; }
                    else { l.lightUnit = LightUnit.Lumen; l.intensity = 8000f; }
                }
                foreach (var c in Object.FindObjectsByType<Camera>(FindObjectsSortMode.None)) if (!c.GetComponent<HDAdditionalCameraData>()) c.gameObject.AddComponent<HDAdditionalCameraData>();
                EditorSceneManager.SaveScene(sc);
            }
            AssetDatabase.SaveAssets();
            Debug.Log($"[HDRP] pipeline active, {conv} materials converted");
            EditorApplication.Exit(0);
        }
        catch (System.Exception e) { Debug.LogError("[HDRP] " + e); EditorApplication.Exit(1); }
    }
}
