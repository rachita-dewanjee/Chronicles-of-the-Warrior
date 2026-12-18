using System.Linq;
using UnityEditor;
using UnityEditor.Rendering.HighDefinition;
using UnityEditor.SceneManagement;
using UnityEngine;

// Editor-made HDRP Lit transparent materials for rain, snow and armour splashes (correctly validated),
// assigned to the weather scripts; storm re-enabled.
public static class HdrpWeatherMaterials
{
    static Texture2D Tex(string path, int w, int h, System.Func<float, float, float> alpha)
    {
        var t = new Texture2D(w, h, TextureFormat.RGBA32, false);
        for (int y = 0; y < h; y++) for (int x = 0; x < w; x++) t.SetPixel(x, y, new Color(1, 1, 1, alpha((x + 0.5f) / w, (y + 0.5f) / h)));
        System.IO.File.WriteAllBytes(path, t.EncodeToPNG()); AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate);
        var ti = (TextureImporter)AssetImporter.GetAtPath(path); ti.wrapMode = TextureWrapMode.Clamp; ti.alphaIsTransparency = true; ti.SaveAndReimport();
        return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
    }

    static Material Mat(string path, Texture2D tex, Color col, float smooth)
    {
        AssetDatabase.DeleteAsset(path);
        var m = new Material(Shader.Find("HDRP/Lit"));
        m.SetTexture("_BaseColorMap", tex); m.SetColor("_BaseColor", col);
        m.SetFloat("_SurfaceType", 1f); m.SetFloat("_BlendMode", 0f);            // transparent, alpha blend
        m.SetFloat("_DoubleSidedEnable", 1f); m.SetFloat("_EnableFogOnTransparent", 1f);
        m.SetFloat("_Smoothness", smooth); m.SetFloat("_Metallic", 0f);
        HDShaderUtils.ResetMaterialKeywords(m);
        AssetDatabase.CreateAsset(m, path); return m;
    }

    public static void RunBatch()
    {
        try
        {
            var streak = Tex("Assets/Settings/RainStreak.png", 16, 128, (u, v) => Mathf.Exp(-Mathf.Pow((u - 0.5f) / 0.14f, 2)) * Mathf.Pow(Mathf.Sin(Mathf.PI * v), 2));
            var dot = Tex("Assets/Settings/SoftDot.png", 32, 32, (u, v) => Mathf.Pow(Mathf.Clamp01(1f - Vector2.Distance(new Vector2(u, v), new Vector2(0.5f, 0.5f)) * 2f), 1.5f));
            var rain = Mat("Assets/Settings/HDRP_Rain.mat", streak, new Color(0.85f, 0.9f, 1f, 0.45f), 0.9f);
            var snow = Mat("Assets/Settings/HDRP_Snow.mat", dot, new Color(1f, 1f, 1f, 0.9f), 0.3f);
            var splash = Mat("Assets/Settings/HDRP_Splash.mat", dot, new Color(0.9f, 0.95f, 1f, 0.6f), 0.9f);

            var forest = EditorSceneManager.OpenScene("Assets/Scenes/KnightRealForest.unity");
            var storm = forest.GetRootGameObjects().FirstOrDefault(g => g.name == "Storm");
            if (storm) { storm.SetActive(true); storm.GetComponent<RainStorm>().rainMaterialOverride = rain; }
            EditorSceneManager.SaveScene(forest);

            var ice = EditorSceneManager.OpenScene("Assets/Scenes/KnightIceAge.unity");
            foreach (var s in Object.FindObjectsByType<SnowFall>(FindObjectsInactive.Include, FindObjectsSortMode.None)) s.materialOverride = snow;
            EditorSceneManager.SaveScene(ice);

            const string kp = "Assets/Characters/ForgottenKnight/ForgottenKnight.prefab";
            var root = PrefabUtility.LoadPrefabContents(kp);
            var aw = root.GetComponent<ArmorWeather>(); if (aw) aw.splashMaterialOverride = splash;
            PrefabUtility.SaveAsPrefabAsset(root, kp); PrefabUtility.UnloadPrefabContents(root);
            AssetDatabase.SaveAssets();
            Debug.Log("[Weather] HDRP rain/snow/splash materials assigned, storm on"); EditorApplication.Exit(0);
        }
        catch (System.Exception e) { Debug.LogError("[Weather] " + e); EditorApplication.Exit(1); }
    }
}
