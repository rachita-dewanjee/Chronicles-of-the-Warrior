using System.Linq;
using UnityEditor;
using UnityEditor.Rendering.HighDefinition;
using UnityEditor.SceneManagement;
using UnityEngine;

// Gold-plated samurai: the dark lacquered plates become polished reflective gold (metallic, high smoothness), the red silk
// stays red, so he reads instantly different from the steel knight. Also: golden arc/spark materials and the forest
// arrival wiring (arcs + a non-head-tilting final pose).
public static class SamuraiGoldSetup
{
    const string D = "Assets/Characters/Samurai", T = D + "/Textures";
    static readonly Color Gold = new Color(1f, 0.77f, 0.34f);

    public static void RunBatch()
    {
        try
        {
            Texture2D Read(string n, bool lin)
            {
                var p = $"{T}/{n}.png"; var ti = (TextureImporter)AssetImporter.GetAtPath(p);
                if (!ti.isReadable || ti.sRGBTexture == lin) { ti.isReadable = true; ti.sRGBTexture = !lin; ti.SaveAndReimport(); }
                return AssetDatabase.LoadAssetAtPath<Texture2D>(p);
            }
            var diff = Read("Body_DIFF", false); var rough = Read("Body_Rough", true);
            var dp = diff.GetPixels(); var rp = rough.GetPixels();
            var col = new Color[dp.Length]; var mask = new Color[dp.Length];
            for (int i = 0; i < dp.Length; i++)
            {
                var c = dp[i]; float lum = c.r * 0.3f + c.g * 0.59f + c.b * 0.11f;
                bool silk = c.r > 0.12f && c.r > c.g * 1.7f && c.r > c.b * 1.7f;            // red silk / cords stay as they are
                if (silk) { col[i] = c; mask[i] = new Color(0f, 1f, 0f, 0.35f); continue; }
                float k = Mathf.Clamp(0.74f + lum * 0.8f, 0.72f, 1f);                     // keep the plate detail as tone variation
                col[i] = new Color(Gold.r * k, Gold.g * k, Gold.b * k, 1f);
                float smooth = Mathf.Lerp(0.78f, 0.93f, 1f - rp[i].r);
                mask[i] = new Color(1f, 1f, 0f, smooth);                                    // fully metallic, polished
            }
            Texture2D Save(string n, Color[] px, bool lin)
            {
                var t = new Texture2D(diff.width, diff.height, TextureFormat.RGBA32, true, lin); t.SetPixels(px);
                var p = $"{T}/{n}.png"; System.IO.File.WriteAllBytes(p, t.EncodeToPNG()); AssetDatabase.ImportAsset(p);
                var ti = (TextureImporter)AssetImporter.GetAtPath(p); ti.sRGBTexture = !lin; ti.maxTextureSize = 4096; ti.SaveAndReimport();
                return AssetDatabase.LoadAssetAtPath<Texture2D>(p);
            }
            var body = AssetDatabase.LoadAssetAtPath<Material>(D + "/Samurai_Body.mat");
            body.SetTexture("_BaseColorMap", Save("Body_Gold", col, false));
            body.SetTexture("_MaskMap", Save("Body_GoldMask", mask, true));
            body.SetFloat("_MetallicRemapMax", 1f); body.SetFloat("_SmoothnessRemapMax", 1f); body.SetFloat("_SmoothnessRemapMin", 0f);
            HDShaderUtils.ResetMaterialKeywords(body); EditorUtility.SetDirty(body);

            // golden sparks + arcs (update in place so scene references survive)
            var spark = AssetDatabase.LoadAssetAtPath<Material>("Assets/Settings/FX_Spark.mat");
            spark.SetColor("_EmissiveColor", Gold * 4.5f); EditorUtility.SetDirty(spark);
            const string ap = "Assets/Settings/FX_Arc.mat";
            var arc = AssetDatabase.LoadAssetAtPath<Material>(ap);
            if (!arc) { arc = new Material(Shader.Find("HDRP/Unlit")) { name = "FX_Arc" }; AssetDatabase.CreateAsset(arc, ap); }
            arc.SetFloat("_SurfaceType", 1f); arc.SetFloat("_BlendMode", 1f); arc.SetColor("_UnlitColor", Color.black); arc.SetFloat("_DoubleSidedEnable", 1f);
            arc.SetColor("_EmissiveColor", new Color(1f, 0.82f, 0.42f) * 7f); arc.SetFloat("_EmissiveExposureWeight", 0f); arc.SetFloat("_UseEmissiveIntensity", 0f);
            HDShaderUtils.ResetMaterialKeywords(arc); EditorUtility.SetDirty(arc);

            // forest arrival: arcs + final pose that keeps the head steady
            var scene = EditorSceneManager.OpenScene("Assets/Scenes/KnightRealForest.unity");
            var ta = Object.FindAnyObjectByType<TransformationArrival>();
            ta.arcMaterial = arc; ta.sparkMaterial = spark;
            ta.powerUpClip = AssetDatabase.LoadAllAssetsAtPath("Assets/Animations/GreatSword/great sword casting.fbx").OfType<AnimationClip>().First(c => !c.name.StartsWith("__preview"));
            EditorUtility.SetDirty(ta); EditorSceneManager.SaveScene(scene);
            AssetDatabase.SaveAssets(); Debug.Log("[Gold] armour gilded, arcs + casting pose wired"); EditorApplication.Exit(0);
        }
        catch (System.Exception e) { Debug.LogError("[Gold] " + e); EditorApplication.Exit(1); }
    }
}
