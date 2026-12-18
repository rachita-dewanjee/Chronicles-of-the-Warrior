using System.Linq;
using UnityEditor;
using UnityEditor.Rendering.HighDefinition;
using UnityEditor.SceneManagement;
using UnityEngine;

// Materials for the ground reaction (dust, leaves, puddle ripples) and the music + voice wiring of the arrival cinematic.
public static class ArrivalFxSetup
{
    static Texture2D Tex(string name, System.Func<float, float, Color> f, int S = 128)
    {
        var t = new Texture2D(S, S, TextureFormat.RGBA32, true);
        for (int y = 0; y < S; y++) for (int x = 0; x < S; x++) t.SetPixel(x, y, f(x / (S - 1f) * 2f - 1f, y / (S - 1f) * 2f - 1f));
        var p = $"Assets/Settings/{name}.png"; System.IO.File.WriteAllBytes(p, t.EncodeToPNG()); AssetDatabase.ImportAsset(p);
        var ti = (TextureImporter)AssetImporter.GetAtPath(p); ti.alphaIsTransparency = true; ti.wrapMode = TextureWrapMode.Clamp; ti.SaveAndReimport();
        return AssetDatabase.LoadAssetAtPath<Texture2D>(p);
    }

    static Material Mat(string name, string shader, System.Action<Material> setup)
    {
        var p = $"Assets/Settings/{name}.mat"; var m = AssetDatabase.LoadAssetAtPath<Material>(p);
        if (!m) { m = new Material(Shader.Find(shader)) { name = name }; AssetDatabase.CreateAsset(m, p); }
        setup(m); HDShaderUtils.ResetMaterialKeywords(m); EditorUtility.SetDirty(m); return m;
    }

    public static void RunBatch()
    {
        try
        {
            // dust: soft lumpy puff, lit so it takes the scene light
            var dustTex = Tex("FX_DustPuff", (u, v) => { float r = Mathf.Sqrt(u * u + v * v); float n = Mathf.PerlinNoise(u * 3f + 5f, v * 3f) * 0.5f + 0.5f; return new Color(1, 1, 1, Mathf.Clamp01((1f - r) * 1.4f) * n); });
            var dust = Mat("FX_Dust", "HDRP/Lit", m => { m.SetFloat("_SurfaceType", 1f); m.SetFloat("_BlendMode", 0f); m.SetFloat("_EnableBlendModePreserveSpecularLighting", 0f);
                m.SetTexture("_BaseColorMap", dustTex); m.SetColor("_BaseColor", new Color(0.72f, 0.64f, 0.52f, 0.2f)); m.SetFloat("_Smoothness", 0f); m.SetFloat("_DoubleSidedEnable", 1f); });
            // leaves: little almond-shaped cut-outs, autumn green-gold
            var leafTex = Tex("FX_Leaf", (u, v) => { float a = (u * u) / 0.25f + (v * v) / 0.9f; return new Color(1, 1, 1, a < 1f ? 1f : 0f); }, 64);
            var leaf = Mat("FX_LeafMat", "HDRP/Lit", m => { m.SetTexture("_BaseColorMap", leafTex); m.SetColor("_BaseColor", new Color(0.2f, 0.15f, 0.1f));   // now used for dark earth clods
                m.SetFloat("_AlphaCutoffEnable", 1f); m.SetFloat("_AlphaCutoff", 0.5f); m.SetFloat("_DoubleSidedEnable", 1f); m.SetFloat("_Smoothness", 0.3f); });
            // ripples: thin bright ring, additive and faint
            var ringTex = Tex("FX_RippleRing", (u, v) => { float r = Mathf.Sqrt(u * u + v * v); float k = Mathf.Clamp01(1f - Mathf.Abs(r - 0.85f) / 0.07f); return new Color(k, k, k, 1f); }, 256);
            var ripple = Mat("FX_Ripple", "HDRP/Unlit", m => { m.SetFloat("_SurfaceType", 1f); m.SetFloat("_BlendMode", 1f); m.SetColor("_UnlitColor", Color.black);
                m.SetTexture("_EmissiveColorMap", ringTex); m.SetColor("_EmissiveColor", new Color(0.8f, 0.85f, 0.9f) * 0.6f); m.SetFloat("_EmissiveExposureWeight", 0f); m.SetFloat("_UseEmissiveIntensity", 0f); });

            // heat-distortion ring: RG = outward push across a soft ring, B = blur
            var distTex = Tex("FX_DistortRing", (u, v) => { float r = Mathf.Sqrt(u * u + v * v); float k = Mathf.Exp(-Mathf.Pow((r - 0.78f) / 0.11f, 2f)) * (r < 1f ? 1f : 0f);
                var d = r > 1e-4f ? new Vector2(u, v) / r : Vector2.zero; return new Color(d.x * k * 0.5f + 0.5f, d.y * k * 0.5f + 0.5f, k, k); }, 256);
            var tiD = (TextureImporter)AssetImporter.GetAtPath("Assets/Settings/FX_DistortRing.png"); tiD.sRGBTexture = false; tiD.alphaIsTransparency = false; tiD.SaveAndReimport();
            var distortion = Mat("FX_Distortion", "HDRP/Unlit", m => { m.SetFloat("_SurfaceType", 1f); m.SetFloat("_BlendMode", 0f); m.SetColor("_UnlitColor", new Color(0, 0, 0, 0));
                m.SetFloat("_DistortionEnable", 1f); m.SetFloat("_DistortionOnly", 1f); m.SetFloat("_DistortionDepthTest", 1f);
                m.SetTexture("_DistortionVectorMap", AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/Settings/FX_DistortRing.png"));
                m.SetFloat("_DistortionVectorScale", 2f); m.SetFloat("_DistortionVectorBias", -1f); m.SetFloat("_DistortionScale", 2.2f);
                m.SetFloat("_DistortionBlurScale", 0.6f); m.SetFloat("_DistortionBlurRemapMin", 0f); m.SetFloat("_DistortionBlurRemapMax", 1f); m.SetFloat("_DoubleSidedEnable", 1f); });

            var voicePath = "Assets/Audio/Voice/SamuraiReturn.wav";
            var ai = (AudioImporter)AssetImporter.GetAtPath(voicePath); var s = ai.defaultSampleSettings; s.loadType = AudioClipLoadType.DecompressOnLoad; ai.defaultSampleSettings = s; ai.SaveAndReimport();

            var scene = EditorSceneManager.OpenScene("Assets/Scenes/KnightRealForest.unity");
            var ta = Object.FindAnyObjectByType<TransformationArrival>();
            ta.dustMaterial = dust; ta.leafMaterial = leaf; ta.rippleMaterial = ripple; ta.distortionMaterial = distortion;
            ta.music = AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/Audio/Music/Taiko.ogg");
            ta.voice = AssetDatabase.LoadAssetAtPath<AudioClip>(voicePath);
            EditorUtility.SetDirty(ta); EditorSceneManager.SaveScene(scene); AssetDatabase.SaveAssets();
            Debug.Log($"[ArrivalFx] ready: music={(ta.music ? ta.music.length.ToString("0") + "s" : "missing")} voice={(ta.voice ? ta.voice.length.ToString("0.0") + "s" : "missing")}");
            EditorApplication.Exit(0);
        }
        catch (System.Exception e) { Debug.LogError("[ArrivalFx] " + e); EditorApplication.Exit(1); }
    }
}
