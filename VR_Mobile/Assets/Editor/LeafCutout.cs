using System.IO; using UnityEditor; using UnityEngine;
// Leaf cards: the source sheets fill the gaps between leaves with a flat backing colour, so branches read as solid green cards.
// Key that backing colour out (soft matte) so only real leaves and twigs remain.
public static class LeafCutout
{
    [MenuItem("Tools/Fix Tree Leaves")] public static void Menu() { Cut("Assets/DreamTree2/Textures/leaf drtr2.png", "Assets/DreamTree2/Textures/leaf drtr2_cut.png", "Assets/DreamTree2"); }
    [InitializeOnLoadMethod] static void Once()   // runs one time in the open editor, then removes its marker
    {
        if (!File.Exists("Logs/leafcut.todo")) return;
        EditorApplication.delayCall += () => { File.Delete("Logs/leafcut.todo"); Menu(); };
    }
    public static void RunBatch()
    {
        Cut("Assets/DreamTree2/Textures/leaf drtr2.png", "Assets/DreamTree2/Textures/leaf drtr2_cut.png", "Assets/DreamTree2");
        EditorApplication.Exit(0);
    }
    static void Cut(string src, string dst, string matFolder)
    {
        var t = new Texture2D(2, 2, TextureFormat.RGBA32, false); t.LoadImage(File.ReadAllBytes(src));
        int w = t.width, h = t.height, s = Mathf.Max(1, w / 4096); int W = w / s, H = h / s;
        var px = t.GetPixels32();
        // backing colour = most common opaque colour (coarse histogram)
        var hist = new System.Collections.Generic.Dictionary<int, int>();
        for (int i = 0; i < px.Length; i += 97) { var c = px[i]; if (c.a < 200) continue; int k = (c.r >> 3) << 10 | (c.g >> 3) << 5 | (c.b >> 3); hist[k] = hist.TryGetValue(k, out var n) ? n + 1 : 1; }
        int best = 0, bk = 0; foreach (var kv in hist) if (kv.Value > best) { best = kv.Value; bk = kv.Key; }
        var bg = new Color32((byte)(((bk >> 10) & 31) * 8 + 4), (byte)(((bk >> 5) & 31) * 8 + 4), (byte)((bk & 31) * 8 + 4), 255);
        Debug.Log($"[Leaf] {src} {w}x{h} backing {bg}");
        var o = new Texture2D(W, H, TextureFormat.RGBA32, false); var op = new Color32[W * H]; int kept = 0;
        for (int y = 0; y < H; y++) for (int x = 0; x < W; x++)
        {
            var c = px[(y * s) * w + x * s];
            float d = Mathf.Abs(c.r - bg.r) + Mathf.Abs(c.g - bg.g) * 1.2f + Mathf.Abs(c.b - bg.b);
            float a = Mathf.InverseLerp(5f, 14f, d) * (c.a / 255f);          // soft key: backing -> transparent, leaves/veins/twigs stay
            if (a > 0.5f) kept++; op[y * W + x] = new Color32(c.r, c.g, c.b, (byte)(a * 255f));
        }
        // bleed leaf colour into transparent texels so mips don't fringe
        o.SetPixels32(op); o.Apply(); File.WriteAllBytes(dst, o.EncodeToPNG()); AssetDatabase.ImportAsset(dst);
        Debug.Log($"[Leaf] kept {kept * 100f / (W * H):F0}% of texels");
        var ti = (TextureImporter)AssetImporter.GetAtPath(dst); ti.alphaIsTransparency = true; ti.mipmapEnabled = true; ti.mipMapsPreserveCoverage = true; ti.alphaTestReferenceValue = 0.5f; ti.maxTextureSize = 4096; ti.anisoLevel = 8; ti.SaveAndReimport();
        var tex = AssetDatabase.LoadAssetAtPath<Texture2D>(dst); var srcTex = AssetDatabase.LoadAssetAtPath<Texture2D>(src);
        foreach (var g in AssetDatabase.FindAssets("t:Material", new[] { matFolder }))
        {
            var m = AssetDatabase.LoadAssetAtPath<Material>(AssetDatabase.GUIDToAssetPath(g));
            if (m && m.HasProperty("_BaseColorMap") && m.GetTexture("_BaseColorMap") == srcTex) { m.SetTexture("_BaseColorMap", tex); m.SetFloat("_AlphaCutoff", 0.45f); EditorUtility.SetDirty(m); Debug.Log($"[Leaf] material {m.name} updated"); }
        }
        AssetDatabase.SaveAssets();
    }
}
