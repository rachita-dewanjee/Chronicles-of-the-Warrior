using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering.HighDefinition;

// Re-imported Asset Store packs arrive with Built-in (ALP) or URP (copied from the MM806 project) materials,
// which HDRP renders pink. This switches every such material in the pack folders to HDRP/Lit,
// keeping albedo, colour, normal map and leaf cutout. Materials already on an HDRP shader are left alone.
public static class ConvertImportedPacksToHDRP
{
    static readonly string[] Folders = { "Assets/ALP_Assets", "Assets/NatureStarterKit2", "Assets/Snow_mountain", "Assets/ObjectiveEnvironment_Assets" };

    [MenuItem("Tools/CoW/Convert Imported Packs to HDRP")]
    public static void Run()
    {
        var lit = Shader.Find("HDRP/Lit");
        if (!lit) { Debug.LogError("[PackConvert] HDRP/Lit shader not found"); return; }
        int converted = 0, skipped = 0;
        foreach (var path in AssetDatabase.FindAssets("t:Material", Folders).Select(AssetDatabase.GUIDToAssetPath).Distinct())
        {
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (!m || !m.shader) continue;
            var sn = m.shader.name;
            if (sn.StartsWith("HDRP/") || sn.StartsWith("Shader Graphs/") || (m.shader.isSupported && !sn.StartsWith("Universal Render Pipeline/") && !sn.StartsWith("ALP") && !sn.StartsWith("Standard") && !sn.StartsWith("Legacy") && !sn.StartsWith("Nature/") && sn != "Hidden/InternalErrorShader")) { skipped++; continue; }

            Texture albedo = Tex(m, "_MainAlbedoTex", "_BaseMap", "_MainTex", "_BaseColorMap");
            Texture normal = Tex(m, "_BumpMap", "_NormalMap");
            Color color = m.HasProperty("_BaseColor") ? m.GetColor("_BaseColor") : m.HasProperty("_Color") ? m.GetColor("_Color") : Color.white;
            bool cutout = sn.Contains("Cutout") || sn.Contains("Billboard") || m.IsKeywordEnabled("_ALPHATEST_ON")
                          || (m.HasProperty("_AlphaClip") && m.GetFloat("_AlphaClip") > 0.5f) || m.renderQueue == 2450;
            float cutoff = m.HasProperty("_Cutoff") ? m.GetFloat("_Cutoff") : 0.5f;

            m.shader = lit;
            if (albedo) m.SetTexture("_BaseColorMap", albedo);
            m.SetColor("_BaseColor", color);
            if (normal) { m.SetTexture("_NormalMap", normal); m.SetFloat("_NormalScale", 1f); }
            m.SetFloat("_Metallic", 0f);
            m.SetFloat("_Smoothness", cutout ? 0.15f : 0.3f);
            if (cutout)
            {
                m.SetFloat("_AlphaCutoffEnable", 1f);
                m.SetFloat("_AlphaCutoff", Mathf.Clamp(cutoff, 0.3f, 0.6f));
                m.SetFloat("_DoubleSidedEnable", 1f);
                m.doubleSidedGI = true;
            }
            HDMaterial.ValidateMaterial(m);
            EditorUtility.SetDirty(m);
            converted++;
            Debug.Log($"[PackConvert] {path}: {sn} -> HDRP/Lit{(cutout ? " (cutout)" : "")}");
        }
        AssetDatabase.SaveAssets();
        Debug.Log($"[PackConvert] done: {converted} converted, {skipped} already HDRP-compatible");
    }

    static Texture Tex(Material m, params string[] names)
    {
        foreach (var n in names) if (m.HasProperty(n) && m.GetTexture(n)) return m.GetTexture(n);
        return null;
    }
}
