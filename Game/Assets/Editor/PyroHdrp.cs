using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering.HighDefinition;

// Converts PyroParticles (Fire & Spell Effects) legacy particle materials to HDRP/Unlit transparent (fire = additive HDR,
// smoke = alpha blend) and wires its realistic CampFire as the fire-sword trail flame in PondGlade.
public static class PyroHdrp
{
    public static void RunBatch()
    {
        foreach (var mp in AssetDatabase.FindAssets("t:Material", new[] { "Assets/PyroParticles" }).Select(AssetDatabase.GUIDToAssetPath))
        {
            var m = AssetDatabase.LoadAssetAtPath<Material>(mp); if (!m) continue; bool done = m.shader.name.StartsWith("HDRP");
            string n = m.name.ToLower(); if (n.Contains("crate") || n.Contains("ground") || n.Contains("no name")) continue;
            var tex = done ? m.GetTexture("_UnlitColorMap") : m.HasProperty("_MainTex") ? m.GetTexture("_MainTex") : null; var tint = done ? Color.white : m.HasProperty("_TintColor") ? m.GetColor("_TintColor") : m.HasProperty("_Color") ? m.GetColor("_Color") : Color.white;
            bool smoke = n.Contains("smoke");
            m.shader = Shader.Find("HDRP/Unlit"); m.SetFloat("_SurfaceType", 1f); m.SetFloat("_BlendMode", smoke ? 0f : 1f);
            m.SetTexture("_UnlitColorMap", tex); m.SetColor("_UnlitColor", smoke ? new Color(0.42f, 0.4f, 0.38f, 0.18f) : new Color(tint.r, tint.g, tint.b, 1f) * (n.Contains("glow") || n.Contains("soft") ? 0.05f : n.Contains("spark") ? 1.2f : 0.7f));   // HDR but not blown out; glow sprite nearly off
            m.SetFloat("_DoubleSidedEnable", 1f); HDMaterial.ValidateMaterial(m); EditorUtility.SetDirty(m); Debug.Log("[Pyro] " + m.name);
        }
        AssetDatabase.SaveAssets();
        var scene = EditorSceneManager.OpenScene("Assets/Scenes/PondGlade.unity");
        var fa = Object.FindAnyObjectByType<FireSwordAssets>(); fa.firePrefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/PyroParticles/Prefab/Prefab/CampFire.prefab");
        EditorSceneManager.SaveScene(scene); Debug.Log("[Pyro] trail = " + fa.firePrefab); EditorApplication.Exit(0);
    }
}
