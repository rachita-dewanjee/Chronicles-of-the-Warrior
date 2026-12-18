using System.Linq;
using UnityEditor;
using UnityEditor.Rendering.HighDefinition;
using UnityEngine;

// HDRP cannot render this pack's Shader Graph grass as terrain details (missing light-list buffer):
// give every vegetation prefab an HDRP/Lit alpha-cut, double-sided material using its own texture.
// Also makes the puddle material double-sided (quads face down).
public static class HdrpVegetationFix
{
    public static void RunBatch()
    {
        try
        {
            var lit = Shader.Find("HDRP/Lit"); int n = 0;
            if (!AssetDatabase.IsValidFolder("Assets/Settings/Vegetation")) AssetDatabase.CreateFolder("Assets/Settings", "Vegetation");
            foreach (var g in AssetDatabase.FindAssets("t:Prefab", new[] { "Assets/TerrainSampleAssets/Prefabs" }))
            {
                var path = AssetDatabase.GUIDToAssetPath(g);
                var root = PrefabUtility.LoadPrefabContents(path);
                foreach (var r in root.GetComponentsInChildren<Renderer>(true))
                {
                    var mats = r.sharedMaterials;
                    for (int i = 0; i < mats.Length; i++)
                    {
                        var src = mats[i]; if (!src || src.shader == lit) continue;
                        var texName = src.GetTexturePropertyNames().FirstOrDefault(t => src.GetTexture(t) && !t.ToLower().Contains("normal") && !t.ToLower().Contains("mask"));
                        var nrmName = src.GetTexturePropertyNames().FirstOrDefault(t => src.GetTexture(t) && t.ToLower().Contains("normal"));
                        var m = new Material(lit) { name = src.name + "_HDRP" };
                        if (texName != null) m.SetTexture("_BaseColorMap", src.GetTexture(texName));
                        if (nrmName != null) m.SetTexture("_NormalMap", src.GetTexture(nrmName));
                        m.SetFloat("_AlphaCutoffEnable", 1f); m.SetFloat("_AlphaCutoff", 0.4f);
                        m.SetFloat("_DoubleSidedEnable", 1f); m.SetFloat("_Smoothness", 0.25f); m.enableInstancing = true;
                        HDShaderUtils.ResetMaterialKeywords(m);
                        var mp = $"Assets/Settings/Vegetation/{m.name}.mat";
                        AssetDatabase.CreateAsset(m, AssetDatabase.GenerateUniqueAssetPath(mp));
                        mats[i] = m; n++;
                    }
                    r.sharedMaterials = mats;
                }
                PrefabUtility.SaveAsPrefabAsset(root, path); PrefabUtility.UnloadPrefabContents(root);
            }
            var pm = AssetDatabase.LoadAssetAtPath<Material>("Assets/Settings/HDRP_Puddle.mat");
            if (pm) { pm.SetFloat("_DoubleSidedEnable", 1f); HDShaderUtils.ResetMaterialKeywords(pm); EditorUtility.SetDirty(pm); }
            AssetDatabase.SaveAssets();
            Debug.Log($"[VegFix] {n} vegetation materials replaced");
            EditorApplication.Exit(0);
        }
        catch (System.Exception e) { Debug.LogError("[VegFix] " + e); EditorApplication.Exit(1); }
    }
}
