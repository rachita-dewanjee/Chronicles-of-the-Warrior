using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

// Builds Assets/Scenes/KnightRealForest.unity: a realistic clearing using Unity's Terrain Sample Asset Pack
// (PBR terrain layers + vegetation), neutral daylight with fog and tonemapping, muddy wet patches with puddles.
// Keeps the knight, camera, wolf, horse and dummies from KnightForest.
public static class RealForestBuilder
{
    const string Pack = "Assets/TerrainSampleAssets";
    const string Out = "Assets/Scenes/KnightRealForest.unity";
    const int Res = 513; const float Size = 240f, Height = 40f;

    [MenuItem("Tools/Environment/Build Knight Real Forest")]
    public static void Run()
    {
        AssetDatabase.CopyAsset("Assets/Scenes/KnightForest.unity", Out);
        var scene = EditorSceneManager.OpenScene(Out);
        var keep = new[] { "ForgottenKnight", "Main Camera", "Companion Wolf", "Companion Horse", "Training Dummy" };
        foreach (var go in scene.GetRootGameObjects())
            if (!keep.Any(k => go.name.StartsWith(k))) Object.DestroyImmediate(go);

        // --- Terrain: gentle hills, flat clearing in the middle ---
        var data = new TerrainData { heightmapResolution = Res, size = new Vector3(Size, Height, Size) };
        var h = new float[Res, Res];
        for (int y = 0; y < Res; y++) for (int x = 0; x < Res; x++)
        {
            float u = x / (float)(Res - 1), v = y / (float)(Res - 1);
            float n = Mathf.PerlinNoise(u * 3f + 11f, v * 3f + 7f) * 0.55f + Mathf.PerlinNoise(u * 9f, v * 9f) * 0.12f;
            float d = Vector2.Distance(new Vector2(u, v), new Vector2(0.5f, 0.5f));
            h[y, x] = Mathf.Lerp(0.05f, n * 0.6f + 0.05f, Mathf.SmoothStep(0f, 1f, (d - 0.12f) / 0.3f));
        }
        data.SetHeights(0, 0, h);
        AssetDatabase.CreateAsset(data, "Assets/Scenes/KnightRealForest_Terrain.asset");

        TerrainLayer L(string n) => AssetDatabase.LoadAssetAtPath<TerrainLayer>($"{Pack}/TerrainLayers/{n}_TerrainLayer.terrainlayer");
        data.terrainLayers = new[] { L("Grass_Moss"), L("Grass_A"), L("Grass_Soil"), L("Muddy"), L("Soil_Rocks"), L("Pebbles_A") };
        var terrainGo = Terrain.CreateTerrainGameObject(data); terrainGo.name = "Terrain";
        terrainGo.transform.position = new Vector3(-Size / 2f, 0f, -Size / 2f);
        var terrain = terrainGo.GetComponent<Terrain>();
        terrain.materialTemplate = AssetDatabase.LoadAssetAtPath<Material>("Packages/com.unity.render-pipelines.universal/Runtime/Materials/TerrainLit.mat");
        terrain.detailObjectDistance = 120f; terrain.detailObjectDensity = 1f;

        // Puddle spots (world XZ) – mud is painted under them and grass removed
        var rnd = new System.Random(3);
        var puddles = new List<Vector3>();
        for (int i = 0; i < 9; i++)
        {
            float a = i < 3 ? -15f + i * 15f : (float)rnd.NextDouble() * 360f, dist = i < 3 ? 4f + i * 3f : 5f + (float)rnd.NextDouble() * 12f;
            puddles.Add(Quaternion.Euler(0, a, 0) * Vector3.forward * dist);
        }

        // --- Splat painting: mossy/fresh grass mix, soil patches, rocky slopes, mud around puddles ---
        int aw = data.alphamapResolution; var alpha = new float[aw, aw, 6];
        for (int y = 0; y < aw; y++) for (int x = 0; x < aw; x++)
        {
            float u = x / (float)(aw - 1), v = y / (float)(aw - 1);
            var w = new Vector3(u * Size - Size / 2f, 0, v * Size - Size / 2f);
            float steep = data.GetSteepness(u, v) / 40f;
            float mud = puddles.Max(p => 1f - Mathf.Clamp01((Vector3.Distance(new Vector3(w.x, 0, w.z), p) - 1.2f) / 2.2f));
            float n1 = Mathf.PerlinNoise(u * 25f, v * 25f), n2 = Mathf.PerlinNoise(u * 60f + 5f, v * 60f + 3f);
            float[] wt = { n1, 1f - n1, Mathf.Clamp01(n2 - 0.55f) * 3f, mud * 3f, Mathf.Clamp01(steep) * 2f, Mathf.Clamp01(n2 - 0.8f) * 2f };
            float s = wt.Sum(); for (int k = 0; k < 6; k++) alpha[y, x, k] = wt[k] / s;
        }
        data.SetAlphamaps(0, 0, alpha);

        // --- Vegetation (prefab details, GPU instanced) ---
        string[] grass = { "Grass_A", "Grass_B", "Grass_C", "Grass_D", "Fern_A", "Fern_B", "Heather_A", "Plant_A", "Plant_B", "GrassDry_A" };
        data.detailPrototypes = grass.Select(g => new DetailPrototype
        {
            prototype = AssetDatabase.LoadAssetAtPath<GameObject>($"{Pack}/Prefabs/{g}.prefab"), usePrototypeMesh = true, useInstancing = true,
            renderMode = DetailRenderMode.VertexLit, minWidth = 0.8f, maxWidth = 1.3f, minHeight = 0.8f, maxHeight = 1.3f, noiseSpread = 0.3f
        }).Where(p => p.prototype).ToArray();
        int dr = 512; data.SetDetailResolution(dr, 32);
        for (int k = 0; k < data.detailPrototypes.Length; k++)
        {
            var layer = new int[dr, dr];
            bool main = k < 4;
            for (int y = 0; y < dr; y++) for (int x = 0; x < dr; x++)
            {
                float u = x / (float)(dr - 1), v = y / (float)(dr - 1);
                var w = new Vector3(u * Size - Size / 2f, 0, v * Size - Size / 2f);
                if (puddles.Any(p => Vector3.Distance(w, p) < 2.6f)) continue;          // keep puddles clear
                float n = Mathf.PerlinNoise(u * 18f + k * 3.1f, v * 18f + k * 1.7f);
                layer[y, x] = main ? (n > 0.35f ? 3 : 1) : (n > 0.72f ? 1 : 0);
            }
            data.SetDetailLayer(0, 0, k, layer);
        }
        // Bushes as tree instances for some height variety
        var bushes = new[] { "Bush_A", "Bush_B", "BushDry_A", "BushDry_B" }.Select(b => AssetDatabase.LoadAssetAtPath<GameObject>($"{Pack}/Prefabs/{b}.prefab")).Where(b => b).ToArray();
        data.treePrototypes = bushes.Select(b => new TreePrototype { prefab = b }).ToArray();
        var trees = new List<TreeInstance>();
        for (int i = 0; i < 260 && bushes.Length > 0; i++)
        {
            var pos = new Vector3((float)rnd.NextDouble(), 0, (float)rnd.NextDouble());
            if (Vector2.Distance(new Vector2(pos.x, pos.z), new Vector2(0.5f, 0.5f)) < 0.07f) continue;   // open clearing
            trees.Add(new TreeInstance { position = pos, prototypeIndex = rnd.Next(bushes.Length), widthScale = 1f + (float)rnd.NextDouble(), heightScale = 1f + (float)rnd.NextDouble(), color = Color.white, lightmapColor = Color.white, rotation = (float)rnd.NextDouble() * 6.28f });
        }
        data.SetTreeInstances(trees.ToArray(), true);
        terrain.Flush();

        // --- Characters onto the ground ---
        float Ground(Vector3 p) => terrain.SampleHeight(p) + terrainGo.transform.position.y;
        foreach (var go in scene.GetRootGameObjects().Where(g => g.name != "Terrain" && g.name != "Main Camera"))
        { var p = go.transform.position; p.x = Mathf.Clamp(p.x - 125f, -20, 20); p.z = Mathf.Clamp(p.z - 125f, -20, 20); p.y = Ground(p) + (go.name.StartsWith("Training") ? 1f : 0f); go.transform.position = p; }

        // --- Lighting: neutral sun, procedural sky, soft fog, ACES tonemapping ---
        var sun = new GameObject("Sun").AddComponent<Light>();
        sun.type = LightType.Directional; sun.intensity = 1.6f; sun.color = new Color(1f, 0.95f, 0.86f); sun.shadows = LightShadows.Soft;
        sun.transform.rotation = Quaternion.Euler(38f, -40f, 0f);
        var sky = new Material(Shader.Find("Skybox/Procedural")); sky.SetFloat("_AtmosphereThickness", 0.9f); sky.SetFloat("_Exposure", 1.1f);
        AssetDatabase.CreateAsset(sky, "Assets/Scenes/KnightRealForest_Sky.mat");
        RenderSettings.skybox = sky; RenderSettings.sun = sun;
        RenderSettings.ambientMode = AmbientMode.Skybox; RenderSettings.ambientIntensity = 1f;
        RenderSettings.fog = true; RenderSettings.fogMode = FogMode.Exponential; RenderSettings.fogDensity = 0.012f; RenderSettings.fogColor = new Color(0.62f, 0.68f, 0.66f);

        var profile = ScriptableObject.CreateInstance<VolumeProfile>();
        profile.Add<Tonemapping>(true).mode.Override(TonemappingMode.ACES);
        var ca = profile.Add<ColorAdjustments>(true); ca.postExposure.Override(0.2f); ca.saturation.Override(-8f); ca.contrast.Override(8f);
        profile.Add<Bloom>(true).intensity.Override(0.25f);
        profile.Add<Vignette>(true).intensity.Override(0.22f);
        AssetDatabase.CreateAsset(profile, "Assets/Scenes/KnightRealForest_Post.asset");
        var vol = new GameObject("Global Volume").AddComponent<Volume>(); vol.isGlobal = true; vol.sharedProfile = profile;
        var camGo = GameObject.Find("Main Camera");
        if (camGo)
        {
            var cd = camGo.GetComponent<UniversalAdditionalCameraData>(); if (!cd) cd = camGo.AddComponent<UniversalAdditionalCameraData>();
            cd.renderPostProcessing = true; camGo.GetComponent<Camera>().farClipPlane = 400f;
        }

        // --- Puddles on the mud patches ---
        var mat = AssetDatabase.LoadAssetAtPath<Material>("Assets/Scenes/Puddle.mat");
        mat.SetColor("_WaterColor", new Color(0.06f, 0.055f, 0.045f)); mat.SetFloat("_Reflectivity", 0.9f); mat.SetFloat("_EdgeSoftness", 0.35f);
        var root = new GameObject("Puddles"); float sum = 0f;
        for (int i = 0; i < puddles.Count; i++)
        {
            var p = puddles[i]; p.y = Ground(p) + 0.02f; sum += p.y;
            var q = GameObject.CreatePrimitive(PrimitiveType.Quad); Object.DestroyImmediate(q.GetComponent<Collider>());
            q.name = "Puddle " + (i + 1); q.layer = 4; q.transform.SetParent(root.transform);
            q.transform.SetPositionAndRotation(p, Quaternion.Euler(90f, (float)rnd.NextDouble() * 360f, 0f));
            float s = 2.2f + (float)rnd.NextDouble() * 1.6f; q.transform.localScale = new Vector3(s * 1.3f, s, 1f);
            var r = q.GetComponent<MeshRenderer>(); r.sharedMaterial = mat; r.shadowCastingMode = ShadowCastingMode.Off;
            var mpb = new MaterialPropertyBlock(); mpb.SetFloat("_Seed", i * 1.7f); r.SetPropertyBlock(mpb);
        }
        var refl = new GameObject("Puddle Reflection"); refl.transform.SetParent(root.transform);
        refl.transform.position = new Vector3(0, sum / puddles.Count, 0); refl.AddComponent<PuddleReflection>();

        EditorSceneManager.SaveScene(scene);
        Debug.Log("[RealForest] built");
    }

    public static void RunBatch()
    {
        try { Run(); EditorApplication.Exit(0); }
        catch (System.Exception e) { Debug.LogError("[RealForest] " + e); EditorApplication.Exit(1); }
    }
}
