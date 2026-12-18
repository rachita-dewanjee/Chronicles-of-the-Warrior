using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.HighDefinition;

// "River Duel": calm, ankle-deep river in a sunny rocky valley (photo reference). Mirror water = HDRP WaterSurface (Pool,
// fine ripples, caustics) + ray-traced reflections + a planar reflection probe at the water line + a valley reflection
// probe; RT shadows/GI/AO; warm sun; soft background DOF. Knight and Dark Knight stand in the shallows.
public static class RiverDuelSetup
{
    static void Set(object o, string n, object v)
    {
        var t = o.GetType(); const System.Reflection.BindingFlags F = System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Instance;
        try { var p = t.GetProperty(n, F); if (p != null && p.CanWrite) { p.SetValue(o, v); return; } var f = t.GetField(n, F); if (f != null) { f.SetValue(o, v); return; } Debug.LogWarning("[River] no member " + n); }
        catch (System.Exception e) { Debug.LogWarning($"[River] {n}: {e.Message}"); }
    }

    public static void RunBatch()
    {
        try
        {
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            // ---- valley terrain: river channel along Z, bed 0.3 m under water, mossy rocky banks rising either side ----
            int res = 129; var td = new TerrainData { heightmapResolution = res, size = new Vector3(140, 12, 140) };
            var h = new float[res, res];
            for (int z = 0; z < res; z++) for (int x = 0; x < res; x++)
            {
                float wx = x / (res - 1f) * 140f - 70f, wz = z / (res - 1f) * 140f - 70f;
                float d = Mathf.Abs(wx + Mathf.Sin(wz * 0.05f) * 6f);
                float y = d < 9f ? -0.3f : Mathf.Lerp(-0.3f, 4.5f, Mathf.SmoothStep(0f, 1f, (d - 9f) / 18f)) + Mathf.PerlinNoise(wx * 0.08f, wz * 0.08f) * 1.4f * Mathf.Clamp01((d - 9f) / 6f);
                y += (Mathf.PerlinNoise(wx * 0.5f, wz * 0.5f) - 0.5f) * 0.08f;
                h[z, x] = (y + 2f) / 12f;
            }
            td.SetHeights(0, 0, h);
            TerrainLayer L(string n) => AssetDatabase.LoadAssetAtPath<TerrainLayer>($"Assets/TerrainSampleAssets/TerrainLayers/{n}.terrainlayer");
            td.terrainLayers = new[] { L("Pebbles_A_TerrainLayer"), L("Grass_Moss_TerrainLayer"), L("Rock_TerrainLayer"), L("Grass_A_TerrainLayer") };
            int ar = td.alphamapResolution; var am = new float[ar, ar, 4];
            for (int z = 0; z < ar; z++) for (int x = 0; x < ar; x++)
            {
                float y = td.GetInterpolatedHeight(x / (ar - 1f), z / (ar - 1f)) - 2f, s = td.GetSteepness(x / (ar - 1f), z / (ar - 1f));
                float peb = Mathf.Clamp01(1f - (y + 0.1f) / 0.5f), rock = Mathf.Clamp01((s - 20f) / 15f) * (1f - peb), moss = (1f - peb - rock) * Mathf.Clamp01(1f - y / 3f), grass = Mathf.Max(0f, 1f - peb - rock - moss);
                am[z, x, 0] = peb; am[z, x, 1] = moss; am[z, x, 2] = rock; am[z, x, 3] = grass;
            }
            td.SetAlphamaps(0, 0, am);
            AssetDatabase.DeleteAsset("Assets/Scenes/RiverDuel_Terrain.asset"); AssetDatabase.CreateAsset(td, "Assets/Scenes/RiverDuel_Terrain.asset");
            var tgo = Terrain.CreateTerrainGameObject(td); tgo.transform.position = new Vector3(-70, -2, -70);
            var tmat = AssetDatabase.LoadAssetAtPath<Material>("Assets/Settings/HDRP_Terrain.mat");   // the project's working HDRP terrain material
            tgo.GetComponent<Terrain>().materialTemplate = tmat;   // HDRP terrain shader: layers show

            // ---- banks: mossy rock sets + bushes ----
            var rockPf = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Environment/Ruins/Models/rock_moss_set_01/rock_moss_set_01_2k.fbx");
            var bushes = new[] { "Bush_A", "Bush_B", "BushDry_A", "Fern_A", "Fern_B", "Plant_A" }.Select(n => AssetDatabase.FindAssets(n + " t:Prefab", new[] { "Assets/TerrainSampleAssets" }).Select(AssetDatabase.GUIDToAssetPath).Select(AssetDatabase.LoadAssetAtPath<GameObject>).FirstOrDefault()).Where(g => g).ToArray();
            var rnd = new System.Random(4); float R(float a, float b) => a + (float)rnd.NextDouble() * (b - a);
            var terr = tgo.GetComponent<Terrain>();
            for (int i = 0; i < 160; i++)
            {
                float side = i % 2 == 0 ? 1f : -1f, z = R(-60f, 60f), x = side * R(8.5f, 24f) - Mathf.Sin(z * 0.05f) * 6f;
                var p = new Vector3(x, 0, z); p.y = terr.SampleHeight(p) - 2f;
                var pf = i < 60 && rockPf ? rockPf : bushes.Length > 0 ? bushes[i % bushes.Length] : null; if (!pf) continue;
                var go = (GameObject)PrefabUtility.InstantiatePrefab(pf, scene); go.transform.SetPositionAndRotation(p - Vector3.up * (pf == rockPf ? 0.3f : 0f), Quaternion.Euler(0, R(0, 360), 0));
                go.transform.localScale = Vector3.one * (pf == rockPf ? R(1.2f, 3.2f) : R(1f, 2f));
                if (pf == rockPf) { var rm = AssetDatabase.LoadAssetAtPath<Material>("Assets/Environment/Ruins/Ruins_rock_moss_set_01.mat"); if (rm) foreach (var mr in go.GetComponentsInChildren<MeshRenderer>()) mr.sharedMaterial = rm; }
            }

            // ---- mirror water ----
            var water = new GameObject("River Water").AddComponent<WaterSurface>();
            water.surfaceType = WaterSurfaceType.Pool; water.geometryType = WaterGeometryType.Quad; water.transform.localScale = new Vector3(140, 1, 140);
            Set(water, "ripplesWindSpeed", 0.8f); Set(water, "ripplesChaos", 0.6f); Set(water, "caustics", true); Set(water, "causticsIntensity", 0.6f);
            Set(water, "absorptionDistance", 8f); Set(water, "refractionColor", new Color(0.8f, 0.85f, 0.7f)); Set(water, "scatteringColor", new Color(0.12f, 0.16f, 0.1f));
            Set(water, "deformation", true); Set(water, "foam", false);

            // ---- reflections: planar probe at the water line + valley probe (RT reflections in the volume) ----
            var planar = new GameObject("Water Planar Reflection").AddComponent<PlanarReflectionProbe>(); planar.transform.position = new Vector3(0, 0.01f, 0);
            Set(planar, "influenceVolume", null); planar.mode = ProbeSettings.Mode.Realtime; planar.realtimeMode = ProbeSettings.RealtimeMode.EveryFrame;
            var rp = new GameObject("Valley Reflection Probe").AddComponent<HDAdditionalReflectionData>(); rp.mode = ProbeSettings.Mode.Realtime; rp.realtimeMode = ProbeSettings.RealtimeMode.OnEnable;
            rp.transform.position = new Vector3(0, 3f, 0);

            // ---- light + volume ----
            var sun = new GameObject("Sun").AddComponent<Light>(); sun.type = LightType.Directional; var sd = sun.gameObject.AddComponent<HDAdditionalLightData>(); sd.useRayTracedShadows = true;
            sun.transform.rotation = Quaternion.Euler(42f, 20f, 0f); sun.lightUnit = LightUnit.Lux; sun.intensity = 80000f; sun.useColorTemperature = true; sun.colorTemperature = 5100f; sun.shadows = LightShadows.Soft;
            var prof = ScriptableObject.CreateInstance<VolumeProfile>();
            prof.Add<VisualEnvironment>(true).skyType.Override((int)SkyType.PhysicallyBased); prof.Add<PhysicallyBasedSky>(true);
            prof.Add<IndirectLightingController>(true).indirectDiffuseLightingMultiplier.Override(1.6f);   // bright valley fill (no cloud shadow)
            var fog = prof.Add<Fog>(true); fog.enabled.Override(true); fog.enableVolumetricFog.Override(true); fog.meanFreePath.Override(160f); fog.maximumHeight.Override(30f);
            var ex = prof.Add<Exposure>(true); ex.mode.Override(ExposureMode.Automatic); ex.limitMin.Override(11f); ex.limitMax.Override(15f);
            var ssr = prof.Add<ScreenSpaceReflection>(true); ssr.enabled.Override(true); ssr.tracing.Override(RayCastingMode.RayTracing); Set(ssr, "enabledTransparent", new BoolParameter(true, true));
            var gi = prof.Add<GlobalIllumination>(true); gi.enable.Override(true); gi.tracing.Override(RayCastingMode.RayTracing);
            prof.Add<ScreenSpaceAmbientOcclusion>(true).rayTracing.Override(true); prof.Add<RayTracingSettings>(true);
            prof.Add<ContactShadows>(true).enable.Override(true);
            prof.Add<Tonemapping>(true).mode.Override(TonemappingMode.ACES);
            var ca = prof.Add<ColorAdjustments>(true); ca.saturation.Override(10f); ca.contrast.Override(10f);
            var dof = prof.Add<DepthOfField>(true); dof.focusMode.Override(DepthOfFieldMode.Manual); dof.nearFocusEnd.Override(0f); dof.farFocusStart.Override(18f); dof.farFocusEnd.Override(70f);
            prof.Add<Bloom>(true).intensity.Override(0.15f);
            AssetDatabase.DeleteAsset("Assets/Scenes/RiverDuel_Volume.asset"); AssetDatabase.CreateAsset(prof, "Assets/Scenes/RiverDuel_Volume.asset");
            foreach (var c in prof.components) AssetDatabase.AddObjectToAsset(c, prof);
            var vol = new GameObject("Volume").AddComponent<Volume>(); vol.isGlobal = true; vol.sharedProfile = prof;

            // ---- fighters in the shallows (ankle deep), ripples + splashes ----
            var knight = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Characters/ForgottenKnight/ForgottenKnight.prefab"), scene);
            knight.transform.position = new Vector3(0, -0.28f, 0); knight.AddComponent<FormToggleKey>();
            var boss = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Characters/DarkKnight/DarkKnight.prefab"), scene);
            boss.transform.SetPositionAndRotation(new Vector3(0, -0.28f, 8f), Quaternion.Euler(0, 180, 0));
            foreach (var g in new[] { knight, boss })
            {
                g.AddComponent<WaterRipples>().waterHeight = 0f;
                var w = g.GetComponent<WaterWading>() ?? g.AddComponent<WaterWading>(); w.waterHeight = 0f;
            }
            var camGo = new GameObject("Main Camera") { tag = "MainCamera" }; camGo.AddComponent<Camera>().fieldOfView = 50f; camGo.AddComponent<HDAdditionalCameraData>(); camGo.AddComponent<AudioListener>();
            var tpc = camGo.AddComponent<ThirdPersonCamera>(); tpc.target = knight.transform; tpc.input = knight.GetComponent<KnightInput>(); camGo.transform.position = new Vector3(0, 1.8f, -4f);
            EditorSceneManager.SaveScene(scene, "Assets/Scenes/RiverDuel.unity");
            Debug.Log("[River] built Assets/Scenes/RiverDuel.unity"); EditorApplication.Exit(0);
        }
        catch (System.Exception e) { Debug.LogError("[River] " + e); EditorApplication.Exit(1); }
    }
}
