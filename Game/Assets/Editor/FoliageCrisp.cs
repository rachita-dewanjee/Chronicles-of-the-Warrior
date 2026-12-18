using System.Linq; using UnityEditor; using UnityEditor.SceneManagement; using UnityEngine; using UnityEngine.Rendering.HighDefinition;
// Crisper foliage: leaf textures keep alpha coverage across mips (no blocky / sparkly leaves at distance), higher aniso;
// camera TAA tuned for foliage (less sharpening, more anti-flicker).
public static class FoliageCrisp
{
    public static void RunBatch()
    {
        int n = 0;
        foreach (var g in AssetDatabase.FindAssets("t:Texture2D", new[] { "Assets/ALP_Assets", "Assets/DreamTree2", "Assets/ReedsGen04" }))
        {
            var path = AssetDatabase.GUIDToAssetPath(g); if (!(AssetImporter.GetAtPath(path) is TextureImporter ti)) continue;
            if (ti.textureType == TextureImporterType.NormalMap || !ti.DoesSourceTextureHaveAlpha()) continue;
            ti.mipmapEnabled = true; ti.mipMapsPreserveCoverage = true; ti.alphaTestReferenceValue = 0.5f; ti.mipmapFilter = TextureImporterMipFilter.KaiserFilter;
            ti.anisoLevel = 8; ti.maxTextureSize = Mathf.Max(ti.maxTextureSize, 2048); ti.alphaIsTransparency = true; ti.SaveAndReimport(); n++;
        }
        var s = EditorSceneManager.OpenScene("Assets/Scenes/PondGlade.unity");
        var cam = Camera.main; var hd = cam ? cam.GetComponent<HDAdditionalCameraData>() : null;
        if (hd) { hd.antialiasing = HDAdditionalCameraData.AntialiasingMode.TemporalAntialiasing; hd.TAAQuality = HDAdditionalCameraData.TAAQualityLevel.High; hd.taaSharpenStrength = 0.15f; hd.taaAntiFlicker = 0.9f; hd.taaHistorySharpening = 0.25f; EditorUtility.SetDirty(hd); }
        Debug.Log($"[Foliage] textures {n} cam {(bool)hd}");
        EditorSceneManager.SaveScene(s); EditorApplication.Exit(0);
    }
}
