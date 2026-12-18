using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

// Adds 14 extra, larger puddles (grass cleared under them) and the rainbow to KnightRealForest.
public static class PuddlesRainbowSetup
{
    public static void RunBatch()
    {
        try
        {
            var scene = EditorSceneManager.OpenScene("Assets/Scenes/KnightRealForest.unity");
            var root = GameObject.Find("Puddles").transform;
            var mat = AssetDatabase.LoadAssetAtPath<Material>("Assets/Scenes/Puddle.mat");
            var t = Object.FindAnyObjectByType<Terrain>(); var td = t.terrainData;
            var rnd = new System.Random(21);
            for (int i = 0; i < 14; i++)
            {
                float ang = (float)rnd.NextDouble() * 360f, dist = 4f + (float)rnd.NextDouble() * 30f;
                var p = Quaternion.Euler(0, ang, 0) * Vector3.forward * dist;
                p.y = t.SampleHeight(p) + t.transform.position.y + 0.02f;
                var q = GameObject.CreatePrimitive(PrimitiveType.Quad); Object.DestroyImmediate(q.GetComponent<Collider>());
                q.name = "Big Puddle " + (i + 1); q.layer = 4; q.transform.SetParent(root);
                float s = 3.5f + (float)rnd.NextDouble() * 3.5f;                       // 3.5 - 7 m across
                q.transform.SetPositionAndRotation(p, Quaternion.Euler(90f, (float)rnd.NextDouble() * 360f, 0f));
                q.transform.localScale = new Vector3(s * (1.2f + (float)rnd.NextDouble() * 0.5f), s, 1f);
                var r = q.GetComponent<MeshRenderer>(); r.sharedMaterial = mat; r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                var mpb = new MaterialPropertyBlock(); mpb.SetFloat("_Seed", 10f + i * 2.3f); r.SetPropertyBlock(mpb);

                // Clear grass under the puddle
                int dr = td.detailResolution; float clear = s * 0.6f;
                var tp = t.transform.position;
                int cx = (int)((p.x - tp.x) / td.size.x * dr), cz = (int)((p.z - tp.z) / td.size.z * dr), rr = Mathf.CeilToInt(clear / td.size.x * dr);
                int x0 = Mathf.Clamp(cx - rr, 0, dr - 1), z0 = Mathf.Clamp(cz - rr, 0, dr - 1), w = Mathf.Min(rr * 2, dr - x0), h = Mathf.Min(rr * 2, dr - z0);
                for (int k = 0; k < td.detailPrototypes.Length; k++) td.SetDetailLayer(x0, z0, k, new int[h, w]);
            }
            var old = GameObject.Find("Rainbow"); if (old) Object.DestroyImmediate(old);
            new GameObject("Rainbow").AddComponent<Rainbow>();
            EditorUtility.SetDirty(td); AssetDatabase.SaveAssets(); EditorSceneManager.SaveScene(scene);
            Debug.Log("[Puddles+Rainbow] done");
            EditorApplication.Exit(0);
        }
        catch (System.Exception e) { Debug.LogError("[Puddles+Rainbow] " + e); EditorApplication.Exit(1); }
    }
}
