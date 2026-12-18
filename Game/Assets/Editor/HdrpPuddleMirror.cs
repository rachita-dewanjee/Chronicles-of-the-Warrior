using UnityEditor;
using UnityEditor.Rendering.HighDefinition;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.HighDefinition;

// Puddles as clear mirrors (light, metallic-style surface so screen-space reflections show the sky/knight) + softer bloom.
public static class HdrpPuddleMirror
{
    public static void RunBatch()
    {
        try
        {
            const string png = "Assets/Settings/PuddleShape.png";
            var tex = new Texture2D(128, 128, TextureFormat.RGBA32, false);
            for (int y = 0; y < 128; y++) for (int x = 0; x < 128; x++)
            {
                var c = new Vector2(x - 63.5f, y - 63.5f) / 64f; float a = Mathf.Atan2(c.y, c.x);
                float r = c.magnitude - 0.08f * Mathf.Sin(a * 3f) - 0.05f * Mathf.Sin(a * 5f + 1f);
                tex.SetPixel(x, y, new Color(0.62f, 0.64f, 0.66f, Mathf.Clamp01((0.8f - r) / 0.15f)));
            }
            System.IO.File.WriteAllBytes(png, tex.EncodeToPNG()); AssetDatabase.ImportAsset(png, ImportAssetOptions.ForceUpdate);
            var m = AssetDatabase.LoadAssetAtPath<Material>("Assets/Settings/HDRP_Puddle.mat");
            m.SetFloat("_Metallic", 0.9f); m.SetFloat("_Smoothness", 0.97f); m.SetColor("_BaseColor", Color.white);
            HDShaderUtils.ResetMaterialKeywords(m); EditorUtility.SetDirty(m);
            foreach (var g in AssetDatabase.FindAssets("t:VolumeProfile", new[] { "Assets/Settings" }))
            {
                var p = AssetDatabase.LoadAssetAtPath<VolumeProfile>(AssetDatabase.GUIDToAssetPath(g));
                if (p.TryGet<Bloom>(out var b)) { b.intensity.Override(0.05f); EditorUtility.SetDirty(p); }
            }
            AssetDatabase.SaveAssets();
            Debug.Log("[Mirror] done"); EditorApplication.Exit(0);
        }
        catch (System.Exception e) { Debug.LogError("[Mirror] " + e); EditorApplication.Exit(1); }
    }
}
