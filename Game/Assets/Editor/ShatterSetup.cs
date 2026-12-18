using UnityEditor;
using UnityEditor.Rendering.HighDefinition;
using UnityEditor.SceneManagement;
using UnityEngine;

// Polished gold plate material for the armour shatter, wired into the forest arrival cinematic.
public static class ShatterSetup
{
    public static void RunBatch()
    {
        try
        {
            const string p = "Assets/Settings/FX_ShatterGold.mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(p);
            if (!m) { m = new Material(Shader.Find("HDRP/Lit")) { name = "FX_ShatterGold" }; AssetDatabase.CreateAsset(m, p); }
            m.SetColor("_BaseColor", new Color(1f, 0.77f, 0.34f)); m.SetFloat("_Metallic", 1f); m.SetFloat("_Smoothness", 0.88f);
            m.SetFloat("_DoubleSidedEnable", 1f);
            m.SetFloat("_UseEmissiveIntensity", 0f); m.SetColor("_EmissiveColor", new Color(1f, 0.72f, 0.3f) * 2.5f); m.SetFloat("_EmissiveExposureWeight", 0f);
            HDShaderUtils.ResetMaterialKeywords(m); EditorUtility.SetDirty(m);
            var scene = EditorSceneManager.OpenScene("Assets/Scenes/KnightRealForest.unity");
            var ta = Object.FindAnyObjectByType<TransformationArrival>(); ta.shatterMaterial = m;
            EditorUtility.SetDirty(ta); EditorSceneManager.SaveScene(scene); AssetDatabase.SaveAssets();
            Debug.Log("[Shatter] wired"); EditorApplication.Exit(0);
        }
        catch (System.Exception e) { Debug.LogError("[Shatter] " + e); EditorApplication.Exit(1); }
    }
}
