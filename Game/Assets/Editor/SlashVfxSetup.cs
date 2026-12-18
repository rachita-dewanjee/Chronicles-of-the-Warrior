using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;

// Free Slash VFX (MaykerStudio) in HDRP: every pack material moves to an HDRP additive particle shader (keeping its first
// texture + colour), and the slash / impact prefabs are copied to Resources for the samurai to spawn.
public static class SlashVfxSetup
{
    public static void RunBatch()
    {
        var sh = Shader.Find("Custom/SlashAdditiveHDRP");
        foreach (var path in Directory.GetFiles("Assets/Free Slash VFX/Materials", "*.mat", SearchOption.AllDirectories))
        {
            var m = AssetDatabase.LoadAssetAtPath<Material>(path); if (!m) continue;
            Texture tex = null; Color col = Color.white;
            foreach (var n in m.GetTexturePropertyNames()) { var t = m.GetTexture(n); if (t) { tex = t; break; } }
            foreach (var n in new[] { "_Color", "_BaseColor", "_MainColor", "_Tint", "_EmissionColor" }) if (m.HasProperty(n)) { col = m.GetColor(n); break; }
            m.shader = sh; if (tex) m.SetTexture("_MainTex", tex); m.SetColor("_Tint", col.maxColorComponent > 0.01f ? col : Color.white);
            EditorUtility.SetDirty(m); Debug.Log($"[SlashVfx] {Path.GetFileName(path)} tex={(tex ? tex.name : "-")}");
        }
        Directory.CreateDirectory("Assets/Resources");
        foreach (var n in new[] { "Slash VFX", "Slash Fire VFX", "Impact" })
            AssetDatabase.CopyAsset($"Assets/Free Slash VFX/Prefabs/{n}.prefab", $"Assets/Resources/FX_{n.Replace(" ", "")}.prefab");
        AssetDatabase.SaveAssets(); Debug.Log("[SlashVfx] done"); EditorApplication.Exit(0);
    }
}
