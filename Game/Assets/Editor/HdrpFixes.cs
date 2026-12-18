using UnityEditor;
using UnityEditor.Rendering.HighDefinition;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.HighDefinition;

// Fixes after the HDRP switch: vegetation materials, staff tiling, ray-traced puddles, warmer lighting.
public static class HdrpFixes
{
    public static void RunBatch()
    {
        try
        {
            // Vegetation: recompile Shader Graphs for HDRP and rebuild material keywords
            AssetDatabase.ImportAsset("Assets/TerrainSampleAssets/ShaderGraphs", ImportAssetOptions.ImportRecursive | ImportAssetOptions.ForceUpdate);
            int veg = 0;
            foreach (var g in AssetDatabase.FindAssets("t:Material", new[] { "Assets/TerrainSampleAssets", "Assets/Wolf" }))
            {
                var m = AssetDatabase.LoadAssetAtPath<Material>(AssetDatabase.GUIDToAssetPath(g));
                if (!m || !m.shader) continue;
                m.enableInstancing = true;
                try { HDShaderUtils.ResetMaterialKeywords(m); } catch { }
                EditorUtility.SetDirty(m); veg++;
            }

            // Staff: restore texture tiling lost in the URP -> HDRP conversion
            foreach (var (n, tile) in new[] { ("staff_wood", new Vector2(1, 6)), ("staff_leather", new Vector2(2, 1)) })
            {
                var m = AssetDatabase.LoadAssetAtPath<Material>($"Assets/Weapons/Staff/Materials/{n}.mat");
                if (m) { m.SetTextureScale("_BaseColorMap", tile); EditorUtility.SetDirty(m); }
            }

            // Puddle material: dark glossy water with a soft round cut-out; ray-traced reflections do the mirror
            var tex = new Texture2D(128, 128, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            for (int y = 0; y < 128; y++) for (int x = 0; x < 128; x++)
            {
                var c = new Vector2(x - 63.5f, y - 63.5f) / 64f; float ang = Mathf.Atan2(c.y, c.x);
                float r = c.magnitude - 0.08f * Mathf.Sin(ang * 3f) - 0.05f * Mathf.Sin(ang * 5f + 1f);
                tex.SetPixel(x, y, new Color(0.05f, 0.05f, 0.045f, Mathf.Clamp01((0.8f - r) / 0.15f)));
            }
            tex.Apply(); System.IO.File.WriteAllBytes("Assets/Settings/PuddleShape.png", tex.EncodeToPNG());
            AssetDatabase.ImportAsset("Assets/Settings/PuddleShape.png");
            var pm = new Material(Shader.Find("HDRP/Lit"));
            pm.SetTexture("_BaseColorMap", AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/Settings/PuddleShape.png"));
            pm.SetColor("_BaseColor", Color.white); pm.SetFloat("_Smoothness", 0.98f); pm.SetFloat("_Metallic", 0f);
            pm.SetFloat("_AlphaCutoffEnable", 1f); pm.SetFloat("_AlphaCutoff", 0.5f);
            HDShaderUtils.ResetMaterialKeywords(pm);
            AssetDatabase.CreateAsset(pm, "Assets/Settings/HDRP_Puddle.mat");

            foreach (var path in new[] { "Assets/Scenes/KnightRealForest.unity", "Assets/Scenes/KnightIceAge.unity" })
            {
                var sc = EditorSceneManager.OpenScene(path);
                var puddles = GameObject.Find("Puddles");
                if (puddles)
                {
                    puddles.SetActive(true);
                    foreach (var r in puddles.GetComponentsInChildren<MeshRenderer>(true)) { r.sharedMaterial = pm; r.gameObject.layer = 0; }
                    foreach (var pr in puddles.GetComponentsInChildren<PuddleReflection>(true)) pr.gameObject.SetActive(false);   // not needed: ray tracing reflects
                }
                foreach (var l in Object.FindObjectsByType<Light>(FindObjectsSortMode.None))
                    if (l.type == LightType.Directional && l.name != "Lightning Light")
                    { l.transform.rotation = Quaternion.Euler(24f, -55f, 0f); l.colorTemperature = 4600f; l.useColorTemperature = true; }
                var vol = Object.FindAnyObjectByType<Volume>();
                if (vol && vol.sharedProfile)
                {
                    var p = vol.sharedProfile;
                    if (p.TryGet<Exposure>(out var ex)) { ex.compensation.Override(-0.7f); }
                    if (p.TryGet<Fog>(out var fog)) { fog.meanFreePath.Override(path.Contains("Ice") ? 60f : 90f); fog.depthExtent.Override(80f); }
                    var tm = p.Add<Tonemapping>(true); tm.mode.Override(TonemappingMode.ACES);
                    var ca = p.Add<ColorAdjustments>(true); ca.saturation.Override(-6f); ca.contrast.Override(10f);
                    p.Add<Bloom>(true).intensity.Override(0.15f);
                    EditorUtility.SetDirty(p);
                }
                EditorSceneManager.SaveScene(sc);
            }
            AssetDatabase.SaveAssets();
            Debug.Log($"[HDRPFix] vegetation/wolf materials reset: {veg}");
            EditorApplication.Exit(0);
        }
        catch (System.Exception e) { Debug.LogError("[HDRPFix] " + e); EditorApplication.Exit(1); }
    }
}
