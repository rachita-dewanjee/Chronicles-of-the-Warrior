using System.Linq;
using UnityEditor;
using UnityEditor.Rendering.HighDefinition;
using UnityEngine;

// Realistic mane: HDRP's card-hair shader ("HDRP/Hair": Kajiya-Kay dual anisotropic highlights along the strands, rim
// transmission so backlit hair glows, alpha-clipped cards). Adds an AO map that darkens the dense roots for depth.
public static class SamuraiHair
{
    const string T = "Assets/Characters/Samurai/Textures", D = "Assets/Characters/Samurai";

    public static void RunBatch()
    {
        try
        {
            var gp = AssetDatabase.FindAssets("Hair").Select(AssetDatabase.GUIDToAssetPath).First(p => p.EndsWith("/ShaderGraph/Hair.shadergraph"));
            var shader = AssetDatabase.LoadAllAssetsAtPath(gp).OfType<Shader>().FirstOrDefault() ?? AssetDatabase.LoadAssetAtPath<Shader>(gp);
            Debug.Log("[Hair] shader: " + (shader ? shader.name : "NOT FOUND"));
            Debug.Log("[Hair] props: " + string.Join(",", Enumerable.Range(0, shader.GetPropertyCount()).Select(i => shader.GetPropertyName(i) + "=" + shader.GetPropertyDescription(i))));

            // AO: darker toward the roots / dense middle of the card, lighter at the wispy tips
            var srcPath = T + "/Hair_copy.png";
            var ti = (TextureImporter)AssetImporter.GetAtPath(srcPath); if (!ti.isReadable) { ti.isReadable = true; ti.SaveAndReimport(); }
            var src = AssetDatabase.LoadAssetAtPath<Texture2D>(srcPath);
            int w = src.width, h = src.height; var px = src.GetPixels(); var ao = new Color[px.Length];
            for (int y = 0; y < h; y++) for (int x = 0; x < w; x++)
            {
                float v = y / (float)(h - 1), tip = Mathf.Clamp01((0.82f - v) / 0.72f), a = px[y * w + x].a;
                float o = Mathf.Lerp(0.62f, 1f, Mathf.SmoothStep(0f, 1f, tip)) * Mathf.Lerp(0.85f, 1f, Mathf.PerlinNoise(x * 0.05f, 1.7f)) * Mathf.Lerp(0.85f, 1f, 1f - a);
                ao[y * w + x] = new Color(o, o, o, 1f);
            }
            var at = new Texture2D(w, h, TextureFormat.RGBA32, true, true); at.SetPixels(ao);
            var ap = T + "/Hair_AO.png"; System.IO.File.WriteAllBytes(ap, at.EncodeToPNG()); AssetDatabase.ImportAsset(ap);
            var ai = (TextureImporter)AssetImporter.GetAtPath(ap); ai.sRGBTexture = false; ai.SaveAndReimport();

            var m = new Material(shader) { name = "Samurai_Fur_Hair" };
            void F(string n, float v) { if (m.HasProperty(n)) m.SetFloat(n, v); else Debug.LogWarning("[Hair] no " + n); }
            void C(string n, Color v) { if (m.HasProperty(n)) m.SetColor(n, v); else Debug.LogWarning("[Hair] no " + n); }
            void X(string n, Texture t) { if (m.HasProperty(n)) m.SetTexture(n, t); else Debug.LogWarning("[Hair] no " + n); }
            X("_BaseColorMap", src);                                                         // Base Color Map (with alpha)
            X("_NormalMap", AssetDatabase.LoadAssetAtPath<Texture2D>(T + "/Hair_NRM.png")); // Normal Map
            X("_MaskMap", AssetDatabase.LoadAssetAtPath<Texture2D>(ap));                 // AO Map
            C("_BaseColor", new Color(0.93f, 0.91f, 0.86f));                                   // Base Color: warm white yak hair
            F("_NormalScale", 1f);                                                            // Normal Strength
            F("_SmoothnessMin", 0.55f); F("_SmoothnessMax", 0.82f);                           // Smoothness Min / Max
            C("_SpecularColor", new Color(0.95f, 0.93f, 0.9f)); F("_Specular", 0.6f); F("_SpecularShift", 0.05f);   // primary highlight
            F("_SecondarySpecular", 0.35f); F("_SecondarySpecularShift", -0.12f);                          // secondary (tinted, shifted) highlight
            C("_TransmissionColor", new Color(1f, 0.93f, 0.82f)); F("_TransmissionRim", 0.6f);       // rim transmission: backlit glow
            F("_AlphaClipThreshold", 0.35f); F("_AlphaThresholdShadow", 0.4f); // alpha clipping
            F("_AlphaClipThresholdDepthPrepass", 0.8f); F("_AlphaClipThresholdDepthPostpass", 0.2f);
            m.SetFloat("_AlphaCutoffEnable", 1f); m.SetFloat("_SurfaceType", 0f); m.SetFloat("_DoubleSidedEnable", 1f);
            m.doubleSidedGI = true;
            HDShaderUtils.ResetMaterialKeywords(m);
            var matPath = D + "/Samurai_Fur_Hair.mat"; AssetDatabase.DeleteAsset(matPath); AssetDatabase.CreateAsset(m, matPath);

            var pp = D + "/Samurai.prefab"; var root = PrefabUtility.LoadPrefabContents(pp); int n = 0;
            foreach (var r in root.GetComponentsInChildren<SkinnedMeshRenderer>())
            {
                var mats = r.sharedMaterials;
                for (int i = 0; i < mats.Length; i++) if (!mats[i] || mats[i].name.StartsWith("Samurai_Fur")) { mats[i] = m; n++; }
                r.sharedMaterials = mats;
            }
            PrefabUtility.SaveAsPrefabAsset(root, pp); PrefabUtility.UnloadPrefabContents(root);
            AssetDatabase.DeleteAsset(D + "/Samurai_Fur_Physical.mat");
            AssetDatabase.SaveAssets(); Debug.Log($"[Hair] assigned to {n} slot(s)"); EditorApplication.Exit(0);
        }
        catch (System.Exception e) { Debug.LogError("[Hair] " + e); EditorApplication.Exit(1); }
    }
}
