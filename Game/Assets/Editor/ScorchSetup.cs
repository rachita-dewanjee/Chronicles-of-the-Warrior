using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

// Scorch decal for the transformation: a burnt ring on the ground with glowing gold cracks radiating out.
public static class ScorchSetup
{
    public static void RunBatch()
    {
        try
        {
            int S = 512; var col = new Color[S * S]; var emi = new Color[S * S];
            var rng = new System.Random(5); var cracks = new System.Collections.Generic.List<Vector2[]>();
            for (int c = 0; c < 14; c++)                                                     // jagged radial cracks
            {
                float ang = (float)rng.NextDouble() * Mathf.PI * 2f; var pts = new Vector2[24]; var p = Vector2.zero;
                for (int i = 0; i < pts.Length; i++)
                {
                    ang += ((float)rng.NextDouble() - 0.5f) * 0.6f;
                    p += new Vector2(Mathf.Cos(ang), Mathf.Sin(ang)) * (0.9f / pts.Length) * (0.6f + (float)rng.NextDouble()); pts[i] = p;
                }
                cracks.Add(pts);
            }
            for (int y = 0; y < S; y++) for (int x = 0; x < S; x++)
            {
                var uv = new Vector2(x / (float)S * 2f - 1f, y / (float)S * 2f - 1f); float r = uv.magnitude;
                float n = Mathf.PerlinNoise(x * 0.02f, y * 0.02f) * 0.6f + Mathf.PerlinNoise(x * 0.08f, y * 0.08f) * 0.4f;
                float burn = Mathf.Clamp01(1f - Mathf.SmoothStep(0.25f, 0.95f, r + (n - 0.5f) * 0.35f));
                col[y * S + x] = new Color(0.05f, 0.04f, 0.035f, burn * 0.9f);
                float glow = 0f;
                foreach (var pts in cracks)
                    for (int i = 1; i < pts.Length; i++)
                    {
                        var a = pts[i - 1]; var b = pts[i]; var ab = b - a; float t = Mathf.Clamp01(Vector2.Dot(uv - a, ab) / ab.sqrMagnitude);
                        float d = (uv - (a + ab * t)).magnitude; glow = Mathf.Max(glow, Mathf.Clamp01(1f - d / 0.012f) * (1f - i / (float)pts.Length));
                    }
                glow = Mathf.Max(glow, Mathf.Clamp01(1f - r / 0.18f) * 0.8f);              // hot core
                emi[y * S + x] = new Color(1f, 0.72f, 0.3f, 1f) * glow;
            }
            Texture2D Save(string n, Color[] px, bool alpha)
            {
                var t = new Texture2D(S, S, TextureFormat.RGBA32, true); t.SetPixels(px);
                var p = $"Assets/Settings/{n}.png"; System.IO.File.WriteAllBytes(p, t.EncodeToPNG()); AssetDatabase.ImportAsset(p);
                var ti = (TextureImporter)AssetImporter.GetAtPath(p); ti.alphaIsTransparency = alpha; ti.wrapMode = TextureWrapMode.Clamp; ti.SaveAndReimport();
                return AssetDatabase.LoadAssetAtPath<Texture2D>(p);
            }
            const string mp = "Assets/Settings/FX_Scorch.mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(mp);
            if (!m) { m = new Material(Shader.Find("HDRP/Decal")) { name = "FX_Scorch" }; AssetDatabase.CreateAsset(m, mp); }
            m.SetTexture("_BaseColorMap", Save("Scorch_Color", col, true)); m.SetColor("_BaseColor", Color.white);
            m.SetTexture("_EmissiveColorMap", Save("Scorch_Glow", emi, false)); m.SetColor("_EmissiveColor", Color.white * 6f);
            m.SetFloat("_AffectAlbedo", 1f); m.SetFloat("_AffectEmission", 1f); m.SetFloat("_AffectNormal", 0f);
            UnityEditor.Rendering.HighDefinition.HDShaderUtils.ResetMaterialKeywords(m); EditorUtility.SetDirty(m);

            var scene = EditorSceneManager.OpenScene("Assets/Scenes/KnightRealForest.unity");
            var ta = Object.FindAnyObjectByType<TransformationArrival>(); ta.scorchMaterial = m; EditorUtility.SetDirty(ta);
            EditorSceneManager.SaveScene(scene); AssetDatabase.SaveAssets();
            Debug.Log("[Scorch] ready"); EditorApplication.Exit(0);
        }
        catch (System.Exception e) { Debug.LogError("[Scorch] " + e); EditorApplication.Exit(1); }
    }
}
