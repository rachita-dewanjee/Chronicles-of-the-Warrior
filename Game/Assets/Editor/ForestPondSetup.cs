using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering.HighDefinition;

// Big shallow water spots on the forest path (like the puddles, but pond-sized): finds the flattest patch near the
// knight, floods it ~0.25 m deep with a calm HDRP water surface (sea ripples turned way down), adds a planar reflection
// probe at the water line (raster mirror, as in URP) on top of the scene's RT reflections, and gives knight + Dark
// Knight ripples and splashes there.
public static class ForestPondSetup
{
    static void Set(object o, string n, object v)
    {
        var t = o.GetType(); const System.Reflection.BindingFlags F = System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Instance;
        try { var p = t.GetProperty(n, F); if (p != null && p.CanWrite) { p.SetValue(o, v); return; } var f = t.GetField(n, F); if (f != null) f.SetValue(o, v); } catch { }
    }

    public static void RunBatch()
    {
        try
        {
            var scene = EditorSceneManager.OpenScene("Assets/Scenes/KnightRealForest.unity");
            foreach (var g in scene.GetRootGameObjects().Where(g => g.name.StartsWith("Forest Pond")).ToArray()) Object.DestroyImmediate(g);
            var ter = Terrain.activeTerrain; var k = Object.FindAnyObjectByType<KnightController>().transform;
            float H(Vector3 p) => ter.SampleHeight(p) + ter.transform.position.y;
            // flattest 18 x 28 m patch within 40 m of the knight
            Vector3 best = k.position; float bestVar = 1e9f; float sx = 18f, sz = 28f;
            for (float x = -40; x <= 40; x += 4) for (float z = -40; z <= 40; z += 4)
            {
                var c = k.position + new Vector3(x, 0, z); float mn = 1e9f, mx = -1e9f;
                for (float a = -sx / 2; a <= sx / 2; a += 3) for (float b = -sz / 2; b <= sz / 2; b += 3) { float h = H(c + new Vector3(a, 0, b)); mn = Mathf.Min(mn, h); mx = Mathf.Max(mx, h); }
                float v = mx - mn + new Vector2(x, z).magnitude * 0.004f;
                if (v < bestVar) { bestVar = v; best = c; best.y = mn; }
            }
            // carve a soft elliptical basin (0.3 m deep in the middle, easing to 0 at the rim) so the water edge is organic
            var td = ter.terrainData; int res = td.heightmapResolution; var hs = td.GetHeights(0, 0, res, res);
            for (int zi = 0; zi < res; zi++) for (int xi = 0; xi < res; xi++)
            {
                var wp = ter.transform.position + new Vector3(xi / (res - 1f) * td.size.x, 0, zi / (res - 1f) * td.size.z);
                float ex = (wp.x - best.x) / (sx * 0.5f), ez = (wp.z - best.z) / (sz * 0.5f);
                float e = Mathf.Sqrt(ex * ex + ez * ez) + (Mathf.PerlinNoise(wp.x * 0.15f, wp.z * 0.15f) - 0.5f) * 0.35f;   // wobbly shoreline
                if (e >= 1f) continue;
                float dip = 0.3f * Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((1f - e) / 0.35f));
                hs[zi, xi] = Mathf.Min(hs[zi, xi], (best.y - dip - ter.transform.position.y) / td.size.y);
            }
            td.SetHeights(0, 0, hs); EditorUtility.SetDirty(td);
            float level = best.y - 0.03f;   // just under the old ground: only the carved basin holds water, ~0.27 m deep at the centre
            var root = new GameObject("Forest Pond");
            // the scene's puddles already reflect well (mirror material + planar/RT reflections): clone the largest one, scale it to pond size
            var puddle = Object.FindObjectsByType<Renderer>(FindObjectsSortMode.None).Where(r => r.name.StartsWith("Puddle") || (r.sharedMaterial && r.sharedMaterial.name.Contains("Puddle")))
                               .OrderByDescending(r => r.bounds.size.x * r.bounds.size.z).FirstOrDefault();
            if (puddle)
            {
                var pond = Object.Instantiate(puddle.gameObject, root.transform); pond.name = "Forest Pond Water";
                var b = puddle.bounds.size; var s = pond.transform.localScale;
                pond.transform.localScale = new Vector3(s.x * (sx + 4f) / Mathf.Max(b.x, 0.1f), s.y, s.z * (sz + 4f) / Mathf.Max(b.z, 0.1f));
                pond.transform.position = new Vector3(best.x, level, best.z);
            }
            // no grass growing through the water
            for (int l = 0; l < td.detailPrototypes.Length; l++)
            {
                var det = td.GetDetailLayer(0, 0, td.detailWidth, td.detailHeight, l);
                for (int zi = 0; zi < td.detailHeight; zi++) for (int xi = 0; xi < td.detailWidth; xi++)
                {
                    var wp = ter.transform.position + new Vector3(xi / (td.detailWidth - 1f) * td.size.x, 0, zi / (td.detailHeight - 1f) * td.size.z);
                    float ex = (wp.x - best.x) / (sx * 0.5f + 1f), ez = (wp.z - best.z) / (sz * 0.5f + 1f); if (ex * ex + ez * ez < 1f) det[zi, xi] = 0;
                }
                td.SetDetailLayer(0, 0, l, det);
            }
            var planar = new GameObject("Forest Pond Planar Reflection").AddComponent<PlanarReflectionProbe>(); planar.transform.SetParent(root.transform);
            planar.transform.position = new Vector3(best.x, level + 0.01f, best.z);
            planar.mode = ProbeSettings.Mode.Realtime; planar.realtimeMode = ProbeSettings.RealtimeMode.EveryFrame;
            planar.influenceVolume.shape = InfluenceShape.Box; planar.influenceVolume.boxSize = new Vector3(sx + 6f, 6f, sz + 6f);
            var dk = Object.FindAnyObjectByType<DarkKnightAI>();
            foreach (var go in new[] { k.gameObject, dk ? dk.gameObject : null })
            {
                if (!go) continue;
                var r = go.GetComponent<WaterRipples>(); if (!r) r = go.AddComponent<WaterRipples>(); r.waterHeight = level;
                var w = go.GetComponent<WaterWading>(); if (w) w.waterHeight = level;
            }
            EditorSceneManager.SaveScene(scene);
            Debug.Log($"[Pond] at {best} level {level:0.00} flatness {bestVar:0.00} (knight {k.position})");
            EditorApplication.Exit(0);
        }
        catch (System.Exception e) { Debug.LogError("[Pond] " + e); EditorApplication.Exit(1); }
    }
}
