using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering.HighDefinition;

// Knight vs Dark Knight in the sunset shallows: finds ankle-deep water (~0.25 m), places both there, enables water
// deformation, adds HDRP ripples + splashes (WaterWading) to both, K form toggle + immortality for testing.
public static class SunsetFightSetup
{
    public static void RunBatch()
    {
        try
        {
            var scene = EditorSceneManager.OpenScene("Assets/Scenes/KnightSunsetShore.unity");
            var water = Object.FindAnyObjectByType<WaterSurface>(); var ter = Terrain.activeTerrain;
            float wl = water ? water.transform.position.y : 0f;
            water.deformation = true; EditorUtility.SetDirty(water);
            var kc = Object.FindAnyObjectByType<KnightController>(); var k = kc.transform;
            // search around the knight for flat ground ~0.2-0.35 m under the water line
            Vector3 best = k.position; float bestScore = 1e9f;
            for (float x = -40; x <= 40; x += 2) for (float z = -40; z <= 40; z += 2)
            {
                var p = k.position + new Vector3(x, 0, z); float h = ter ? ter.SampleHeight(p) + ter.transform.position.y : 0f; float depth = wl - h;
                if (depth < 0.18f || depth > 0.38f) continue;
                float slope = ter ? ter.terrainData.GetSteepness((p.x - ter.transform.position.x) / ter.terrainData.size.x, (p.z - ter.transform.position.z) / ter.terrainData.size.z) : 0f;
                float score = Mathf.Abs(depth - 0.26f) * 10f + slope * 0.2f + new Vector2(x, z).magnitude * 0.01f;
                if (score < bestScore) { bestScore = score; best = new Vector3(p.x, h, p.z); }
            }
            k.position = best + Vector3.up * 0.05f;
            foreach (var g in scene.GetRootGameObjects().Where(g => g.name == "Dark Knight Boss").ToArray()) Object.DestroyImmediate(g);
            var boss = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Characters/DarkKnight/DarkKnight.prefab"), scene);
            boss.name = "Dark Knight Boss"; var bp = best + k.forward * 8f; bp.y = (ter ? ter.SampleHeight(bp) + ter.transform.position.y : best.y) + 0.05f;
            boss.transform.SetPositionAndRotation(bp, Quaternion.LookRotation(-k.forward));
            var kw = k.GetComponent<WaterWading>();
            foreach (var go in new[] { k.gameObject, boss })
            {
                var r = go.GetComponent<WaterRipples>() ?? go.AddComponent<WaterRipples>(); r.waterHeight = wl;
                if (go != k.gameObject && kw && !go.GetComponent<WaterWading>()) EditorUtility.CopySerialized(kw, go.AddComponent<WaterWading>());
            }
            if (!k.GetComponent<FormToggleKey>()) k.gameObject.AddComponent<FormToggleKey>();
            EditorSceneManager.SaveScene(scene);
            Debug.Log($"[SunsetFight] water {wl:0.00}, spot depth {wl - best.y:0.00} at {best}, boss at {bp}, wading copied={(kw != null)}");
            EditorApplication.Exit(0);
        }
        catch (System.Exception e) { Debug.LogError("[SunsetFight] " + e); EditorApplication.Exit(1); }
    }
}
