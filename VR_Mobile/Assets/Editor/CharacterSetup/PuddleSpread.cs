using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

// Spreads puddles across the whole map, only on flat ground near the reflection plane height
// (one shared planar reflection is only correct for puddles at roughly the same height).
public static class PuddleSpread
{
    public static void RunBatch()
    {
        try
        {
            var scene = EditorSceneManager.OpenScene("Assets/Scenes/KnightRealForest.unity");
            var root = GameObject.Find("Puddles").transform;
            var plane = root.GetComponentInChildren<PuddleReflection>().transform.position.y;
            var t = Object.FindAnyObjectByType<Terrain>(); var td = t.terrainData; var tp = t.transform.position;
            var mat = AssetDatabase.LoadAssetAtPath<Material>("Assets/Scenes/Puddle.mat");
            var rnd = new System.Random(99); int placed = 0, tries = 0;
            while (placed < 30 && tries++ < 5000)
            {
                float u = 0.05f + (float)rnd.NextDouble() * 0.9f, v = 0.05f + (float)rnd.NextDouble() * 0.9f;
                var p = new Vector3(tp.x + u * td.size.x, 0, tp.z + v * td.size.z);
                p.y = t.SampleHeight(p) + tp.y;
                if (Mathf.Abs(p.y - plane) > 0.6f || td.GetSteepness(u, v) > 6f) continue;   // flat lowland only
                var q = GameObject.CreatePrimitive(PrimitiveType.Quad); Object.DestroyImmediate(q.GetComponent<Collider>());
                q.name = "Map Puddle " + (++placed); q.layer = 4; q.transform.SetParent(root);
                float s = 2.5f + (float)rnd.NextDouble() * 4.5f;
                q.transform.SetPositionAndRotation(p + Vector3.up * 0.02f, Quaternion.Euler(90f, (float)rnd.NextDouble() * 360f, 0f));
                q.transform.localScale = new Vector3(s * (1.2f + (float)rnd.NextDouble() * 0.5f), s, 1f);
                var r = q.GetComponent<MeshRenderer>(); r.sharedMaterial = mat; r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                var mpb = new MaterialPropertyBlock(); mpb.SetFloat("_Seed", 40f + placed * 1.9f); r.SetPropertyBlock(mpb);
                int dr = td.detailResolution, cx = (int)(u * dr), cz = (int)(v * dr), rr = Mathf.CeilToInt(s * 0.6f / td.size.x * dr);
                int x0 = Mathf.Clamp(cx - rr, 0, dr - 1), z0 = Mathf.Clamp(cz - rr, 0, dr - 1), w = Mathf.Min(rr * 2, dr - x0), h = Mathf.Min(rr * 2, dr - z0);
                for (int k = 0; k < td.detailPrototypes.Length; k++) td.SetDetailLayer(x0, z0, k, new int[h, w]);
            }
            EditorUtility.SetDirty(td); AssetDatabase.SaveAssets(); EditorSceneManager.SaveScene(scene);
            Debug.Log($"[PuddleSpread] placed {placed} (plane {plane:0.00})");
            EditorApplication.Exit(0);
        }
        catch (System.Exception e) { Debug.LogError("[PuddleSpread] " + e); EditorApplication.Exit(1); }
    }
}
