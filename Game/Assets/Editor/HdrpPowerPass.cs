using System.Linq;
using UnityEditor;
using UnityEditor.Rendering.HighDefinition;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.HighDefinition;

// HDRP showcase power pass:
// 1 ray-traced GI, 2 natural colour grading, 3 volumetric clouds, 4 contact + micro shadows,
// 5 lens effects (DOF, motion blur, film grain), 6 wet-mud decals around puddles.
public static class HdrpPowerPass
{
    public static void RunBatch()
    {
        try
        {
            var asset = GraphicsSettings.defaultRenderPipeline as HDRenderPipelineAsset;
            var so = new SerializedObject(asset);
            foreach (var p in new[] { "m_RenderPipelineSettings.supportVolumetricClouds", "m_RenderPipelineSettings.supportDecals", "m_RenderPipelineSettings.supportRayTracing" })
            { var prop = so.FindProperty(p); if (prop != null) prop.boolValue = true; }
            so.ApplyModifiedPropertiesWithoutUndo();

            foreach (var g in AssetDatabase.FindAssets("t:VolumeProfile", new[] { "Assets/Settings" }))
            {
                var p = AssetDatabase.LoadAssetAtPath<VolumeProfile>(AssetDatabase.GUIDToAssetPath(g));
                T Get<T>() where T : VolumeComponent { if (!p.TryGet<T>(out var c)) c = p.Add<T>(true); c.active = true; return c; }
                var gi = Get<GlobalIllumination>(); gi.enable.Override(true); gi.tracing.Override(RayCastingMode.RayTracing);      // 1
                var ca = Get<ColorAdjustments>(); ca.saturation.Override(-22f); ca.contrast.Override(-4f); ca.postExposure.Override(0.25f); // 2
                var wb = Get<WhiteBalance>(); wb.temperature.Override(-6f);
                var cl = Get<VolumetricClouds>(); cl.enable.Override(true); cl.cloudPreset = VolumetricClouds.CloudPresets.Sparse;  // 3
                Get<ContactShadows>().enable.Override(true); Get<MicroShadowing>().enable.Override(true);                               // 4
                var dof = Get<DepthOfField>(); dof.focusMode.Override(DepthOfFieldMode.Manual);                                        // 5
                dof.farFocusStart.Override(45f); dof.farFocusEnd.Override(160f);
                Get<MotionBlur>().intensity.Override(0.35f);
                var fg = Get<FilmGrain>(); fg.type.Override(FilmGrainLookup.Thin1); fg.intensity.Override(0.12f);
                if (p.TryGet<Bloom>(out var b)) b.intensity.Override(0.08f);
                EditorUtility.SetDirty(p);
            }

            // 6. Wet-mud decal: dark, glossy, soft-edged ring under each puddle
            Texture2D Radial(string path, System.Func<float, Color> f)
            {
                var t = new Texture2D(128, 128, TextureFormat.RGBA32, false);
                for (int y = 0; y < 128; y++) for (int x = 0; x < 128; x++) t.SetPixel(x, y, f(new Vector2(x - 63.5f, y - 63.5f).magnitude / 64f));
                System.IO.File.WriteAllBytes(path, t.EncodeToPNG()); AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate);
                var ti = (TextureImporter)AssetImporter.GetAtPath(path); ti.wrapMode = TextureWrapMode.Clamp;
                if (path.Contains("Mask")) ti.sRGBTexture = false; ti.SaveAndReimport();
                return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
            }
            var baseTex = Radial("Assets/Settings/WetMud.png", r => new Color(0.22f, 0.17f, 0.12f, Mathf.Clamp01((1f - r) / 0.45f)));
            var maskTex = Radial("Assets/Settings/WetMudMask.png", r => new Color(0f, 1f, Mathf.Clamp01((1f - r) / 0.45f), 0.88f));
            var dm = new Material(Shader.Find("HDRP/Decal"));
            dm.SetTexture("_BaseColorMap", baseTex); dm.SetColor("_BaseColor", new Color(1, 1, 1, 0.85f));
            dm.SetTexture("_MaskMap", maskTex);
            dm.SetFloat("_AffectAlbedo", 1); dm.SetFloat("_AffectSmoothness", 1); dm.SetFloat("_AffectNormal", 0);
            dm.SetFloat("_SmoothnessRemapMin", 0f); dm.SetFloat("_SmoothnessRemapMax", 1f);
            HDShaderUtils.ResetMaterialKeywords(dm);
            AssetDatabase.CreateAsset(dm, "Assets/Settings/HDRP_WetMudDecal.mat");

            var sc = EditorSceneManager.OpenScene("Assets/Scenes/KnightRealForest.unity");
            var old = sc.GetRootGameObjects().FirstOrDefault(x => x.name == "Wet Ground Decals"); if (old) Object.DestroyImmediate(old);
            var root = new GameObject("Wet Ground Decals");
            var puddles = sc.GetRootGameObjects().FirstOrDefault(x => x.name == "Puddles");
            int n = 0;
            if (puddles)
                foreach (var r in puddles.GetComponentsInChildren<MeshRenderer>(true))
                {
                    var d = new GameObject("Wet Mud").AddComponent<DecalProjector>(); d.transform.SetParent(root.transform);
                    float s = Mathf.Max(r.transform.lossyScale.x, r.transform.lossyScale.y) * 1.7f;
                    d.transform.SetPositionAndRotation(r.transform.position + Vector3.up * 0.5f, Quaternion.Euler(90f, Random.Range(0f, 360f), 0f));
                    d.size = new Vector3(s, s, 1.5f); d.pivot = Vector3.zero; d.material = dm; n++;
                }
            EditorSceneManager.SaveScene(sc); AssetDatabase.SaveAssets();
            Debug.Log($"[Power] RTGI, grading, clouds, contact/micro shadows, lens FX, {n} wet decals");
            EditorApplication.Exit(0);
        }
        catch (System.Exception e) { Debug.LogError("[Power] " + e); EditorApplication.Exit(1); }
    }
}
