using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.HighDefinition;

// Sun-only lens flare (glow + halo rings + ghosts, occluded by geometry); removes screen-space flare and motion blur.
public static class HdrpSunFlare
{
    static LensFlareDataElementSRP E(float pos, float scale, float intensity, Color tint, bool ring = false, float falloff = 1f)
    {
        var e = new LensFlareDataElementSRP();
        e.flareType = SRPLensFlareType.Circle; e.position = pos; e.uniformScale = scale; e.localIntensity = intensity;
        e.tint = tint; e.fallOff = falloff; e.inverseSDF = ring; e.edgeOffset = ring ? 0.35f : 0.6f;
        return e;
    }

    public static void RunBatch()
    {
        try
        {
            foreach (var g in AssetDatabase.FindAssets("t:VolumeProfile", new[] { "Assets/Settings" }))
            {
                var p = AssetDatabase.LoadAssetAtPath<VolumeProfile>(AssetDatabase.GUIDToAssetPath(g));
                if (p.TryGet<ScreenSpaceLensFlare>(out var ss)) ss.intensity.Override(0f);
                if (p.TryGet<MotionBlur>(out var mb)) mb.intensity.Override(0f);
                if (p.TryGet<ColorAdjustments>(out var ca)) ca.postExposure.Override(-0.2f);
                EditorUtility.SetDirty(p);
            }
            var data = ScriptableObject.CreateInstance<LensFlareDataSRP>();
            data.elements = new[]
            {
                E(0f, 0.55f, 0.35f, new Color(1f, 0.95f, 0.85f), false, 3f),        // soft glow around the sun
                E(0f, 1.4f, 0.05f, new Color(0.9f, 0.95f, 1f), true),              // halo ring
                E(0f, 2.2f, 0.025f, new Color(1f, 0.85f, 0.7f), true),              // outer faint ring
                E(0.45f, 0.12f, 0.05f, new Color(0.6f, 1f, 0.7f)),                  // ghost discs along the sun-to-centre axis
                E(0.8f, 0.2f, 0.035f, new Color(0.6f, 0.7f, 1f)),
                E(1.3f, 0.35f, 0.03f, new Color(1f, 0.7f, 0.9f), true),
                E(-0.35f, 0.08f, 0.04f, new Color(1f, 0.9f, 0.6f)),
            };
            AssetDatabase.DeleteAsset("Assets/Settings/SunLensFlare.asset"); AssetDatabase.CreateAsset(data, "Assets/Settings/SunLensFlare.asset");

            foreach (var path in new[] { "Assets/Scenes/KnightRealForest.unity", "Assets/Scenes/KnightIceAge.unity" })
            {
                var sc = EditorSceneManager.OpenScene(path);
                foreach (var l in Object.FindObjectsByType<Light>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                {
                    if (l.type != LightType.Directional || l.name.Contains("Lightning")) continue;
                    var f = l.GetComponent<LensFlareComponentSRP>(); if (!f) f = l.gameObject.AddComponent<LensFlareComponentSRP>();
                    f.lensFlareData = data; f.intensity = 0.5f; f.useOcclusion = true; f.occlusionRadius = 0.5f;
                }
                EditorSceneManager.SaveScene(sc);
            }
            AssetDatabase.SaveAssets();
            Debug.Log("[SunFlare] sun-only flare, SS flare + motion blur off"); EditorApplication.Exit(0);
        }
        catch (System.Exception e) { Debug.LogError("[SunFlare] " + e); EditorApplication.Exit(1); }
    }
}
