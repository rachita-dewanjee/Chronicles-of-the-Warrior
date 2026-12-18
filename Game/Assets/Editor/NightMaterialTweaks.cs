using UnityEditor;
using UnityEngine;

// Night fixes: the helmet horns' emission was 400 nits and exposure-dependent, so they blazed red once auto-exposure opened
// up in the dark. Make it a gentle constant ember. The wolf's fur had glossy specular that sparkled under moonlight: make it matte.
public static class NightMaterialTweaks
{
    public static void RunBatch()
    {
        var armor = AssetDatabase.LoadAssetAtPath<Material>("Assets/Characters/ForgottenKnight/materials/top_armor_mat.mat");
        armor.SetFloat("_UseEmissiveIntensity", 0f);
        armor.SetColor("_EmissiveColor", Color.white * 0.35f);    // multiplies the red horn emission map
        armor.SetFloat("_EmissiveExposureWeight", 0f);           // same subtle glow day and night
        EditorUtility.SetDirty(armor);

        foreach (var p in new[] { "Assets/Wolf/HDRP/Wolf/Materials/Fur_Wolf_HDRP.mat", "Assets/Wolf/HDRP/Wolf/Materials/wolf_HDRP.mat", "Assets/Wolf/HDRP/Wolf/Materials/HairWolf_HDRP.mat" })
        {
            var m = AssetDatabase.LoadAssetAtPath<Material>(p); if (!m) continue;
            foreach (var prop in new[] { "_Smoothness", "_SmoothnessRemapMax", "_Glossiness", "_Specular", "_SpecularIntensity" })
                if (m.HasProperty(prop)) m.SetFloat(prop, prop == "_SmoothnessRemapMax" ? 0.3f : prop.Contains("Specular") ? 0.1f : 0.15f);
            if (m.HasProperty("_SpecularColor")) m.SetColor("_SpecularColor", Color.white * 0.05f);
            // fur was excluded from TAA, so every thin strand's highlight flickered/sparkled: let TAA smooth it
            if (m.HasProperty("_ExcludeFromTUAndAA")) m.SetFloat("_ExcludeFromTUAndAA", 0f);
            var sh = m.shader; var names = new System.Collections.Generic.List<string>();
            for (int i = 0; i < sh.GetPropertyCount(); i++)
            {
                string n = sh.GetPropertyName(i); names.Add(n);
                string l = n.ToLower();
                if (sh.GetPropertyType(i) is UnityEngine.Rendering.ShaderPropertyType.Float or UnityEngine.Rendering.ShaderPropertyType.Range
                    && (l.Contains("smooth") || l.Contains("gloss") || l.Contains("specular") || l.Contains("shine") || l.Contains("rough")))
                    m.SetFloat(n, l.Contains("rough") ? 0.85f : 0.12f);
            }
            Debug.Log($"[Night] {m.name} props: {string.Join(",", names)}");
            Debug.Log($"[Night] {m.name} shader={m.shader.name}"); EditorUtility.SetDirty(m);
        }
        // The companion wolf still used its URP materials (URP shader -> broken shading / sparkles in HDRP): swap to the HDRP set in every scene
        var swap = new System.Collections.Generic.Dictionary<string, Material>
        {
            ["HairWolf_URP"] = AssetDatabase.LoadAssetAtPath<Material>("Assets/Wolf/HDRP/Wolf/Materials/HairWolf_HDRP.mat"),
            ["Wolf_URP"] = AssetDatabase.LoadAssetAtPath<Material>("Assets/Wolf/HDRP/Wolf/Materials/wolf_HDRP.mat"),
            ["EyeGlassWolf_URP"] = AssetDatabase.LoadAssetAtPath<Material>("Assets/Wolf/HDRP/Wolf/Materials/EyeGlassWolf_HDRP.mat"),
            ["FurWolf_URP"] = AssetDatabase.LoadAssetAtPath<Material>("Assets/Wolf/HDRP/Wolf/Materials/Fur_Wolf_HDRP.mat"),
        };
        foreach (var guid in AssetDatabase.FindAssets("t:Scene", new[] { "Assets/Scenes" }))
        {
            var path = AssetDatabase.GUIDToAssetPath(guid);
            var sc = UnityEditor.SceneManagement.EditorSceneManager.OpenScene(path); int n = 0;
            foreach (var r in Object.FindObjectsByType<Renderer>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                var mats = r.sharedMaterials; bool ch = false;
                for (int i = 0; i < mats.Length; i++) if (mats[i] && swap.TryGetValue(mats[i].name, out var hm) && hm) { mats[i] = hm; ch = true; n++; }
                if (ch) r.sharedMaterials = mats;
            }
            if (n > 0) { UnityEditor.SceneManagement.EditorSceneManager.SaveScene(sc); Debug.Log($"[Night] {path}: swapped {n} wolf materials"); }
        }
        AssetDatabase.SaveAssets(); Debug.Log("[Night] tweaks applied"); EditorApplication.Exit(0);
    }
}
