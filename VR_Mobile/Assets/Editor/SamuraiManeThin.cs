using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;

// Thins the samurai's mane so it reads as fine individual strands instead of one solid chunk:
// 1) removes ~45% of the hair cards (each card is a separate mesh island) from a copy of the skinned mesh,
// 2) a "thin strands" texture whose alpha keeps only the strand cores (soft edges cut away),
// 3) a higher alpha-clip threshold on the hair material.
public static class SamuraiManeThin
{
    const string D = "Assets/Characters/Samurai", T = D + "/Textures";

    public static void RunBatch()
    {
        try
        {
            // ---- thinner strand texture ----
            var srcPath = T + "/Hair_copy.png";
            var ti = (TextureImporter)AssetImporter.GetAtPath(srcPath); if (!ti.isReadable) { ti.isReadable = true; ti.SaveAndReimport(); }
            var src = AssetDatabase.LoadAssetAtPath<Texture2D>(srcPath);
            var px = src.GetPixels(); int w = src.width;
            for (int i = 0; i < px.Length; i++)
            {
                float a = px[i].a, x = i % w;
                float core = Mathf.Pow(Mathf.Clamp01((a - 0.4f) / 0.45f), 1.3f);                 // keep only strand cores
                float split = Mathf.Lerp(0.55f, 1f, Mathf.PerlinNoise(x * 0.35f, 7.3f));          // breaks clumps into finer strands
                px[i].a = core * split;
            }
            var t = new Texture2D(src.width, src.height, TextureFormat.RGBA32, true); t.SetPixels(px);
            var tp = T + "/Hair_thin.png"; System.IO.File.WriteAllBytes(tp, t.EncodeToPNG()); AssetDatabase.ImportAsset(tp);
            var tti = (TextureImporter)AssetImporter.GetAtPath(tp); tti.alphaIsTransparency = true; tti.mipMapsPreserveCoverage = true; tti.alphaTestReferenceValue = 0.4f; tti.SaveAndReimport();

            var mat = AssetDatabase.LoadAssetAtPath<Material>(D + "/Samurai_Fur_Hair.mat");
            mat.SetTexture("_BaseColorMap", AssetDatabase.LoadAssetAtPath<Texture2D>(tp));
            mat.SetFloat("_AlphaClipThreshold", 0.42f); mat.SetFloat("_AlphaClipThresholdDepthPrepass", 0.85f); mat.SetFloat("_AlphaThresholdShadow", 0.5f);
            EditorUtility.SetDirty(mat);

            // ---- fewer hair cards ----
            var pp = D + "/Samurai.prefab"; var root = PrefabUtility.LoadPrefabContents(pp);
            var smr = root.GetComponentsInChildren<SkinnedMeshRenderer>().First();
            var furSub = System.Array.FindIndex(smr.sharedMaterials, m => m && m.name.StartsWith("Samurai_Fur"));
            var srcMesh = AssetDatabase.LoadAllAssetsAtPath(D + "/Samurai_Rigged.fbx").OfType<Mesh>().First();   // always thin from the original
            var mesh = Object.Instantiate(srcMesh); mesh.name = "Samurai_ThinMane";
            var tris = mesh.GetTriangles(furSub);
            // islands = connected triangles (hair cards); union-find over shared vertices
            var parent = new Dictionary<int, int>();
            int Find(int v) { while (parent[v] != v) { parent[v] = parent[parent[v]]; v = parent[v]; } return v; }
            foreach (var v in tris) parent[v] = v;
            for (int i = 0; i < tris.Length; i += 3) { int a = Find(tris[i]); parent[Find(tris[i + 1])] = a; parent[Find(tris[i + 2])] = a; }
            var rng = new System.Random(3); var keep = new Dictionary<int, bool>(); var kept = new List<int>();
            for (int i = 0; i < tris.Length; i += 3)
            {
                int isl = Find(tris[i]);
                if (!keep.TryGetValue(isl, out var k)) keep[isl] = k = rng.NextDouble() > 0.4;
                if (k) kept.AddRange(new[] { tris[i], tris[i + 1], tris[i + 2] });
            }
            mesh.SetTriangles(kept, furSub);
            var mp = D + "/Samurai_ThinMane.asset"; AssetDatabase.DeleteAsset(mp); AssetDatabase.CreateAsset(mesh, mp);
            smr.sharedMesh = mesh;
            PrefabUtility.SaveAsPrefabAsset(root, pp); PrefabUtility.UnloadPrefabContents(root);
            AssetDatabase.SaveAssets();
            Debug.Log($"[Mane] cards {keep.Count} -> kept {keep.Values.Count(v => v)}, tris {tris.Length / 3} -> {kept.Count / 3}");
            EditorApplication.Exit(0);
        }
        catch (System.Exception e) { Debug.LogError("[Mane] " + e); EditorApplication.Exit(1); }
    }
}
