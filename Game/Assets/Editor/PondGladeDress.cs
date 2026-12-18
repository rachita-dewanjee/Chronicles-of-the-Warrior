using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering.HighDefinition;

// Dress PondGlade with the imported HDRP-grade assets: oak/poplar/dream trees, shoreline reeds, mossy rocks, grass plants,
// realistic terrain layers (mud shore -> dirt -> grass), drifting pond mist, and the Vefects fire for the fire sword.
public static class PondGladeDress
{
    static System.Random rnd = new System.Random(11);
    static float R(float a, float b) => a + (float)rnd.NextDouble() * (b - a);
    static GameObject L(string p) => AssetDatabase.LoadAssetAtPath<GameObject>(p);

    public static void RunBatch()
    {
        try
        {
            var scene = EditorSceneManager.OpenScene("Assets/Scenes/PondGlade.unity");
            var water = Object.FindAnyObjectByType<WaterSurface>(); var c = water.transform.position; float level = c.y; const float rx = 19f, rz = 13f;
            var ter = GameObject.Find("Glade Terrain").GetComponent<Terrain>(); var td = ter.terrainData;
            float H(Vector3 p) => ter.SampleHeight(p) + ter.transform.position.y;
            foreach (var n in new[] { "Glade Trees", "Glade Dressing", "Pond Mist" }) { var o = GameObject.Find(n); if (o) Object.DestroyImmediate(o); }
            var root = new GameObject("Glade Dressing"); var trees = new GameObject("Glade Trees"); trees.transform.SetParent(root.transform);

            GameObject Put(GameObject pf, Vector3 at, float scale, Transform parent, bool sink = false)
            {
                if (!pf) return null; var g = (GameObject)PrefabUtility.InstantiatePrefab(pf, scene); g.transform.SetParent(parent); g.transform.localScale = Vector3.one;
                at.y = H(at) - (sink ? 0.15f : 0.05f); g.transform.SetPositionAndRotation(at, Quaternion.Euler(0, R(0, 360), 0)); g.transform.localScale = Vector3.one * scale; return g;
            }
            float Height(GameObject pf) { var rs = pf.GetComponentsInChildren<Renderer>(); if (rs.Length == 0) return 1f; var b = rs[0].bounds; foreach (var r in rs) b.Encapsulate(r.bounds); return Mathf.Max(b.size.y, 0.1f); }
            float Ell(Vector3 p) => Mathf.Sqrt(Mathf.Pow((p.x - c.x) / rx, 2) + Mathf.Pow((p.z - c.z) / rz, 2));

            // convert any non-HDRP vegetation material (packs ship built-in surface shaders -> render black in HDRP)
            foreach (var mp in AssetDatabase.FindAssets("t:Material", new[] { "Assets/ALP_Assets", "Assets/DreamTree2", "Assets/ReedsGen04-Reeds01" }).Select(AssetDatabase.GUIDToAssetPath))
            {
                var m = AssetDatabase.LoadAssetAtPath<Material>(mp); if (!m || m.shader.name.StartsWith("HDRP") || m.shader.name.StartsWith("Skybox")) continue;
                Texture T(params string[] ns) { foreach (var n in ns) if (m.HasProperty(n) && m.GetTexture(n)) return m.GetTexture(n); return null; }
                var albedo = T("_MainTex", "_BaseMap", "_Albedo", "_BaseColorMap"); var nrm = T("_BumpMap", "_NormalMap", "_Normal");
                var col = m.HasProperty("_Color") ? m.GetColor("_Color") : Color.white; string sn = m.shader.name.ToLower();
                bool cut = sn.Contains("cutout") || sn.Contains("billboard") || sn.Contains("leaf") || sn.Contains("leaves") || mp.ToLower().Contains("branch") || mp.ToLower().Contains("reed") || mp.ToLower().Contains("grass") || mp.ToLower().Contains("leaf");
                m.shader = Shader.Find("HDRP/Lit"); if (albedo) m.SetTexture("_BaseColorMap", albedo); m.SetColor("_BaseColor", new Color(col.r, col.g, col.b, 1f));
                if (nrm) { m.SetTexture("_NormalMap", nrm); m.SetFloat("_NormalScale", 1f); }
                m.SetFloat("_Smoothness", 0.2f); m.SetFloat("_Metallic", 0f);
                if (cut) { m.SetFloat("_AlphaCutoffEnable", 1f); m.SetFloat("_AlphaCutoff", 0.4f); m.SetFloat("_DoubleSidedEnable", 1f); m.SetFloat("_AlphaToMask", 1f); }
                HDMaterial.ValidateMaterial(m); EditorUtility.SetDirty(m); Debug.Log("[Dress] converted " + m.name);
            }
            AssetDatabase.SaveAssets();
            // trees: hero oaks + poplars + dream trees in a ring, clear lane toward the camera side (-z)
            var oak = L("Assets/ALP_Assets/Big Oak Tree FREE/Prefabs/OakBigTree01_pr.prefab"); var pop = L("Assets/ALP_Assets/Big Oak Tree FREE/Prefabs/PoplarTree001_pr.prefab"); var dream = L("Assets/DreamTree2/Prefab/DreamTree.prefab");
            var kinds = new[] { (oak, 15f, 19f), (pop, 16f, 22f), (dream, 10f, 14f) }.Where(k => k.Item1).ToArray();
            int placed = 0;
            for (int i = 0; i < 400 && placed < 46; i++)
            {
                float a = R(0, Mathf.PI * 2), d = R(24f, 50f); var p = c + new Vector3(Mathf.Cos(a) * d, 0, Mathf.Sin(a) * d * 0.85f);
                if (p.z - c.z < -18f && Mathf.Abs(p.x - c.x) < 10f) continue;
                if (trees.transform.Cast<Transform>().Any(t => (t.position - p).sqrMagnitude < 49f)) continue;
                var k = kinds[placed % kinds.Length]; var g = Put(k.Item1, p, 1f, trees.transform); var rs = g.GetComponentsInChildren<Renderer>(); var bb = rs[0].bounds; foreach (var r in rs) bb.Encapsulate(r.bounds);
                g.transform.localScale = Vector3.one * Mathf.Clamp(R(k.Item2, k.Item3) / Mathf.Max(bb.size.y, 0.5f), 0.2f, 4f); Debug.Log($"[Dress] size {k.Item1.name} raw {bb.size} scale {g.transform.localScale.x:0.00} renderers {rs.Length}"); placed++;   // measure the placed instance (prefab assets report no bounds)
            }
            // shoreline: reeds (some standing in the shallows), mossy rocks, grass plants
            var reeds = Enumerable.Range(1, 12).Select(i => L($"Assets/ReedsGen04-Reeds01/Prefabs/Reeds01-{i:00}.prefab")).Where(g => g).ToArray();
            var rock = L("Assets/Environment/Ruins/Models/rock_moss_set_01/rock_moss_set_01_2k.fbx"); var rockMat = AssetDatabase.LoadAssetAtPath<Material>("Assets/Environment/Ruins/Ruins_rock_moss_set_01.mat");
            var plants = Enumerable.Range(1, 3).Select(i => L($"Assets/DreamTree2/Prefab/grass plant 0{i}.prefab")).Where(g => g).ToArray();
            var shore = new GameObject("Shore").transform; shore.SetParent(root.transform);
            Vector3 OnEll(float e, float a) => c + new Vector3(Mathf.Cos(a) * rx * e, 0, Mathf.Sin(a) * rz * e);
            for (int i = 0; i < 170 && reeds.Length > 0; i++)
            {
                float a = R(0, Mathf.PI * 2); if (Mathf.Sin(a) < -0.75f && rnd.NextDouble() < 0.7) continue;   // keep the fight-side bank more open
                Put(reeds[i % reeds.Length], OnEll(R(0.86f, 1.12f), a), R(0.8f, 1.4f), shore, true);
            }
            for (int i = 0; i < 18 && rock; i++)
            {
                var g = Put(rock, OnEll(R(1.0f, 1.2f), R(0, Mathf.PI * 2)), 1f, shore, true); var rrs = g.GetComponentsInChildren<Renderer>(); var rb = rrs[0].bounds; foreach (var r in rrs) rb.Encapsulate(r.bounds);
                g.transform.localScale = Vector3.one * R(2.5f, 5f) / Mathf.Max(rb.size.x, rb.size.z, 0.1f);   // fbx is authored ~100x; fit the whole rock cluster to a few metres
                if (rockMat) foreach (var mr in g.GetComponentsInChildren<MeshRenderer>()) mr.sharedMaterial = rockMat;
            }
            for (int i = 0; i < 70 && plants.Length > 0; i++) Put(plants[i % plants.Length], OnEll(R(1.15f, 1.9f), R(0, Mathf.PI * 2)), R(0.8f, 1.3f), shore);
            trees.AddComponent<WindSway>().strength = 0.8f; shore.gameObject.AddComponent<WindSway>().strength = 3f;   // big trees barely lean, reeds bend

            // ground: realistic layers, picked by colour (greenest = grass, darkest = mud, rest = dirt)
            var layers = AssetDatabase.FindAssets("t:TerrainLayer", new[] { "Assets/ObjectiveEnvironment_Assets" }).Select(AssetDatabase.GUIDToAssetPath).Select(AssetDatabase.LoadAssetAtPath<TerrainLayer>).Where(l => l && l.diffuseTexture).ToArray();
            if (layers.Length >= 3)
            {
                Color Avg(Texture t) { var rt = RenderTexture.GetTemporary(4, 4); Graphics.Blit(t, rt); var tx = new Texture2D(4, 4); RenderTexture.active = rt; tx.ReadPixels(new Rect(0, 0, 4, 4), 0, 0); RenderTexture.active = null; RenderTexture.ReleaseTemporary(rt); var px = tx.GetPixels(); Color s = Color.black; foreach (var q in px) s += q; return s / px.Length; }
                var info = layers.Select(l => (l, col: Avg(l.diffuseTexture))).ToList();
                var grass = AssetDatabase.LoadAssetAtPath<TerrainLayer>("Assets/TerrainSampleAssets/TerrainLayers/Grass_A_TerrainLayer.terrainlayer") ?? info.OrderByDescending(x => x.col.g - (x.col.r + x.col.b) * 0.5f).First().l;
                var mud = info.Where(x => x.l != grass).OrderBy(x => x.col.grayscale).First().l;
                var dirt = info.Where(x => x.l != grass && x.l != mud).OrderBy(x => Mathf.Abs(x.col.r - x.col.g)).First().l;
                td.terrainLayers = new[] { grass, mud, dirt };
                int ar = td.alphamapResolution; var am = new float[ar, ar, 3];
                for (int z = 0; z < ar; z++) for (int x = 0; x < ar; x++)
                {
                    var wp = ter.transform.position + new Vector3(x / (ar - 1f) * td.size.x, 0, z / (ar - 1f) * td.size.z); float e = Ell(wp);
                    float m = 1f - Mathf.SmoothStep(0f, 1f, (e - 0.95f) / 0.25f); float n = Mathf.PerlinNoise(wp.x * 0.08f, wp.z * 0.08f);
                    float dr = Mathf.Clamp01(1f - m) * Mathf.Clamp01((1.3f - e) / 0.3f + (n - 0.7f) * 1.5f); float gr = Mathf.Max(0f, 1f - m - dr);
                    am[z, x, 0] = gr; am[z, x, 1] = m; am[z, x, 2] = dr;
                }
                td.SetAlphamaps(0, 0, am); Debug.Log($"[Dress] layers grass={grass.name} mud={mud.name} dirt={dirt.name}");
            }

            // pond mist: low local volumetric fog drifting over the water
            var mist = new GameObject("Pond Mist").AddComponent<LocalVolumetricFog>(); mist.transform.position = c + Vector3.up * 0.6f;
            var pr = mist.parameters; pr.albedo = new Color(0.92f, 0.95f, 1f); pr.meanFreePath = 70f; pr.size = new Vector3(rx * 2.2f, 1.4f, rz * 2.2f);
            pr.distanceFadeStart = 80f; pr.distanceFadeEnd = 140f; pr.textureScrollingSpeed = new Vector3(0.03f, 0f, 0.015f); mist.parameters = pr;

            // fire sword: Vefects HDRP fire on the knight
            var fire = L("Assets/Vefects/Stylized Fire VFX HDRP/VFX/Flames/Particles/VFX_Stylized_Fire_01.prefab");
            var kn = Object.FindAnyObjectByType<KnightController>(); var fa = kn.GetComponent<FireSwordAssets>(); if (!fa) fa = kn.gameObject.AddComponent<FireSwordAssets>(); fa.firePrefab = fire;

            foreach (var r in Object.FindObjectsByType<Renderer>(FindObjectsSortMode.None)) if (r.bounds.size.magnitude > 45f && !(r is ParticleSystemRenderer) && !r.GetComponent<Terrain>()) Debug.Log($"[Dress] big {r.name} parent {(r.transform.parent ? r.transform.parent.name : "-")} size {r.bounds.size} mat {(r.sharedMaterial ? r.sharedMaterial.name : "-")}");
            EditorSceneManager.SaveScene(scene);
            Debug.Log($"[Dress] trees {placed} reeds {shore.childCount} fire {(bool)fire}"); EditorApplication.Exit(0);
        }
        catch (System.Exception e) { Debug.LogError("[Dress] " + e); EditorApplication.Exit(1); }
    }
}
