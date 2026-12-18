using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.HighDefinition;
using UnityEngine.SceneManagement;

// Sunset shore: HDRP water system ocean, sand beach sloping into the sea, low warm sun, PBR sky, volumetric clouds and
// light shafts, ray-traced reflections / GI / AO, sun lens flare. Knight, wolf, horse and dummies in shallow water.
public static class SunsetShoreBuilder
{
    const string Scene = "Assets/Scenes/KnightSunsetShore.unity";
    const int Res = 257; const float Size = 300f, Height = 30f, Base = 10f;   // terrain y from -10 to +20, sea level 0

    // Override a volume parameter by field name (avoids compile breaks if a field is renamed between HDRP versions)
    static void Set(VolumeComponent c, string field, object v)
    {
        try
        {
            var p = c.GetType().GetField(field)?.GetValue(c) as VolumeParameter;
            if (p == null) { Debug.LogWarning("[Sunset] no field " + field); return; }
            p.overrideState = true; p.GetType().GetProperty("value").SetValue(p, v);
        }
        catch (System.Exception e) { Debug.LogWarning($"[Sunset] {field}: {e.Message}"); }
    }

    static void SetMember(object o, string name, object v)
    {
        var t = o.GetType(); const System.Reflection.BindingFlags F = System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Instance;
        try
        {
            var pr = t.GetProperty(name, F); if (pr != null && pr.CanWrite) { pr.SetValue(o, v); return; }
            var fi = t.GetField(name, F); if (fi != null) { fi.SetValue(o, v); return; }
            Debug.LogWarning("[Sunset] no member " + name);
        }
        catch (System.Exception e) { Debug.LogWarning($"[Sunset] {name}: {e.Message}"); }
    }

    static Texture2D SaveTex(string path, Texture2D t)
    {
        System.IO.File.WriteAllBytes(path, t.EncodeToPNG()); AssetDatabase.ImportAsset(path);
        var ti = (TextureImporter)AssetImporter.GetAtPath(path); ti.alphaIsTransparency = true; ti.wrapMode = TextureWrapMode.Clamp; ti.SaveAndReimport();
        return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
    }

    public static void RunBatch()
    {
        try
        {
            var asset = (HDRenderPipelineAsset)GraphicsSettings.defaultRenderPipeline;
            var so = new SerializedObject(asset);
            foreach (var p in new[] { "m_RenderPipelineSettings.supportWater", "m_RenderPipelineSettings.supportVolumetricClouds", "m_RenderPipelineSettings.supportRayTracing" })
            { var prop = so.FindProperty(p); if (prop != null) prop.boolValue = true; }
            so.ApplyModifiedPropertiesWithoutUndo();

            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            // --- Beach terrain: land in the south, gentle shelf, then deeper sea to the north ---
            var data = new TerrainData { heightmapResolution = Res, size = new Vector3(Size, Height, Size) };
            var h = new float[Res, Res];
            for (int y = 0; y < Res; y++) for (int x = 0; x < Res; x++)
            {
                float z = y / (float)(Res - 1) * Size - Size / 2f;               // world z (north = sea)
                float wx = x / (float)(Res - 1) * Size - Size / 2f;
                // long knee-deep sandbar (~0.3-0.9 m deep for ~90 m), then the sea drops away
                float worldY = z < -20f ? 1.5f + (-20f - z) * 0.06f : z < 20f ? Mathf.Lerp(1.5f, -0.3f, (z + 20f) / 40f)
                    : z < 110f ? Mathf.Lerp(-0.3f, -0.9f, (z - 20f) / 90f) : Mathf.Lerp(-0.9f, -8f, Mathf.Clamp01((z - 110f) / 40f));
                worldY += (Mathf.PerlinNoise(wx * 0.05f + 3f, z * 0.05f) - 0.5f) * 0.2f;
                h[y, x] = Mathf.Clamp01((worldY + Base) / Height);
            }
            data.SetHeights(0, 0, h);
            AssetDatabase.CreateAsset(data, "Assets/Scenes/KnightSunsetShore_Terrain.asset");
            TerrainLayer L(string n) => AssetDatabase.LoadAssetAtPath<TerrainLayer>($"Assets/TerrainSampleAssets/TerrainLayers/{n}_TerrainLayer.terrainlayer");
            data.terrainLayers = new[] { L("Sand"), L("Muddy"), L("Pebbles_B") };
            int aw = data.alphamapResolution; var al = new float[aw, aw, 3];
            for (int y = 0; y < aw; y++) for (int x = 0; x < aw; x++)
            {
                float z = y / (float)(aw - 1) * Size - Size / 2f;
                float wet = Mathf.Clamp01(1f - Mathf.Abs(z - 5f) / 30f);       // dark wet sand near the waterline
                float peb = Mathf.Clamp01(Mathf.PerlinNoise(x * 0.08f, y * 0.08f) - 0.6f) * 2f;
                al[y, x, 0] = 1f; al[y, x, 1] = wet * 1.5f; al[y, x, 2] = peb;
                float s = al[y, x, 0] + al[y, x, 1] + al[y, x, 2]; for (int k = 0; k < 3; k++) al[y, x, k] /= s;
            }
            data.SetAlphamaps(0, 0, al);
            var tgo = Terrain.CreateTerrainGameObject(data); tgo.name = "Beach";
            tgo.transform.position = new Vector3(-Size / 2f, -Base, -Size / 2f);
            tgo.GetComponent<Terrain>().materialTemplate = AssetDatabase.LoadAssetAtPath<Material>("Assets/Settings/HDRP_Terrain.mat");
            float Ground(Vector3 p) => tgo.GetComponent<Terrain>().SampleHeight(p) + tgo.transform.position.y;

            // --- Ocean ---
            var water = new GameObject("Ocean").AddComponent<WaterSurface>();
            water.surfaceType = WaterSurfaceType.OceanSeaLake;
            water.geometryType = WaterGeometryType.Infinite;
            water.transform.position = Vector3.zero;
            // lively sea: moderate long swell (kept low so the shallows stay knee-deep), strong short choppy waves, wind ripples, whitecap foam
            SetMember(water, "largeWindSpeed", 22f); SetMember(water, "largeChaos", 0.85f);
            SetMember(water, "largeBand0Multiplier", 0.2f); SetMember(water, "largeBand1Multiplier", 0.55f);   // low swell: stays shin-deep at the knight
            SetMember(water, "largeCurrentSpeedValue", 2f);
            SetMember(water, "ripples", true); SetMember(water, "ripplesWindSpeed", 14f); SetMember(water, "ripplesChaos", 0.8f);
            SetMember(water, "foam", true); SetMember(water, "simulationFoamAmount", 0.55f);

            // --- Sun at sunset over the sea (north) ---
            var sun = new GameObject("Sun").AddComponent<Light>(); sun.type = LightType.Directional;
            sun.transform.rotation = Quaternion.Euler(6f, 180f, 0f); RenderSettings.sun = sun;   // light travels south, from the sun low over the sea
            sun.lightUnit = LightUnit.Lux; sun.intensity = 60000f; sun.useColorTemperature = true; sun.colorTemperature = 3000f;
            sun.shadows = LightShadows.Soft;
            var hd = sun.gameObject.AddComponent<HDAdditionalLightData>(); hd.useRayTracedShadows = true; hd.angularDiameter = 1.8f;
            SetMember(hd, "flareSize", 1.6f); SetMember(hd, "flareFalloff", 5f); SetMember(hd, "flareTint", new Color(1f, 0.82f, 0.62f));   // big warm sun halo in the sky

            // --- Sky, clouds, light shafts, ray tracing, grading ---
            var prof = ScriptableObject.CreateInstance<VolumeProfile>();
            prof.Add<VisualEnvironment>(true).skyType.Override((int)SkyType.PhysicallyBased);
            // hazy golden atmosphere: denser warm aerosols redden the low sun and glow along the horizon
            var pbs = prof.Add<PhysicallyBasedSky>(true);
            Set(pbs, "aerosolDensity", 0.012f); Set(pbs, "aerosolTint", new Color(1f, 0.86f, 0.72f)); Set(pbs, "aerosolAnisotropy", 0.8f);
            Set(pbs, "horizonTint", new Color(1f, 0.9f, 0.8f)); Set(pbs, "zenithTint", new Color(0.75f, 0.82f, 1f));
            var clouds = prof.Add<VolumetricClouds>(true); clouds.enable.Override(true); clouds.cloudPreset = VolumetricClouds.CloudPresets.Sparse;
            var fog = prof.Add<Fog>(true); fog.enabled.Override(true); fog.enableVolumetricFog.Override(true); fog.meanFreePath.Override(1600f);
            fog.anisotropy.Override(0.8f); fog.albedo.Override(new Color(1f, 0.92f, 0.84f));
            var ex = prof.Add<Exposure>(true); ex.mode.Override(ExposureMode.Automatic); ex.compensation.Override(-0.3f);
            var ssr = prof.Add<ScreenSpaceReflection>(true); ssr.enabled.Override(true); ssr.tracing.Override(RayCastingMode.RayTracing);
            var gi = prof.Add<GlobalIllumination>(true); gi.enable.Override(true); gi.tracing.Override(RayCastingMode.RayTracing);
            prof.Add<ScreenSpaceAmbientOcclusion>(true).rayTracing.Override(true);
            prof.Add<RayTracingSettings>(true);
            prof.Add<Tonemapping>(true).mode.Override(TonemappingMode.ACES);
            var ca = prof.Add<ColorAdjustments>(true); ca.saturation.Override(3f); ca.contrast.Override(8f); ca.colorFilter.Override(new Color(1f, 0.98f, 0.95f));
            prof.Add<Bloom>(true).intensity.Override(0.07f);
            prof.Add<ContactShadows>(true).enable.Override(true);
            AssetDatabase.DeleteAsset("Assets/Settings/HDRP_Sunset_Volume.asset"); AssetDatabase.CreateAsset(prof, "Assets/Settings/HDRP_Sunset_Volume.asset"); foreach (var vc in prof.components) AssetDatabase.AddObjectToAsset(vc, prof);   // save each effect inside the profile file
            var vol = new GameObject("HDRP Volume").AddComponent<Volume>(); vol.isGlobal = true; vol.sharedProfile = prof;

            // --- Knight + camera (facing the sunset), wading 30 cm deep ---
            var spawn = new Vector3(0, 0, 10f); while (spawn.z < 60f && Ground(spawn) > -0.3f) spawn.z += 0.5f; spawn.y = Ground(spawn);
            const string kp = "Assets/Characters/ForgottenKnight/ForgottenKnight.prefab";
            var kr = PrefabUtility.LoadPrefabContents(kp);                       // cape: wind straight back, limited side swing
            foreach (var cs in kr.GetComponentsInChildren<CapeSpring>(true)) { cs.ambientWind = new Vector3(0, 0, -0.3f); cs.maxSide = 0.12f; }
            PrefabUtility.SaveAsPrefabAsset(kr, kp); PrefabUtility.UnloadPrefabContents(kr);
            var knight = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(kp), scene);
            knight.transform.SetPositionAndRotation(spawn, Quaternion.identity);

            // Sea spray: lit transparent droplets with a soft round texture
            var spray = new Material(Shader.Find("HDRP/Lit")) { name = "HDRP_SeaSpray" };
            spray.SetFloat("_SurfaceType", 1f); spray.SetFloat("_BlendMode", 0f); spray.SetFloat("_DoubleSidedEnable", 1f);
            // soft round droplet (no more square sprites), low smoothness so they don't flash in the sun
            var dot = new Texture2D(64, 64, TextureFormat.RGBA32, false);
            for (int y = 0; y < 64; y++) for (int x = 0; x < 64; x++)
            { float d = Vector2.Distance(new Vector2(x, y), new Vector2(31.5f, 31.5f)) / 32f; dot.SetPixel(x, y, new Color(1, 1, 1, Mathf.Pow(Mathf.Clamp01(1f - d), 1.8f))); }
            spray.SetColor("_BaseColor", new Color(0.78f, 0.84f, 0.86f, 0.55f)); spray.SetFloat("_Smoothness", 0.3f);
            spray.SetFloat("_EnableBlendModePreserveSpecularLighting", 0f);   // otherwise the sun glints across the whole (transparent) quad -> glowing squares
            spray.SetTexture("_BaseColorMap", SaveTex("Assets/Settings/SoftDot.png", dot));
            UnityEditor.Rendering.HighDefinition.HDShaderUtils.ResetMaterialKeywords(spray);
            AssetDatabase.DeleteAsset("Assets/Settings/HDRP_SeaSpray.mat"); AssetDatabase.CreateAsset(spray, "Assets/Settings/HDRP_SeaSpray.mat");
            var wade = knight.AddComponent<WaterWading>(); wade.splashMaterial = spray;
            var camGo = new GameObject("Main Camera") { tag = "MainCamera" };
            var cam = camGo.AddComponent<Camera>(); cam.nearClipPlane = 0.05f; cam.farClipPlane = 3000f; camGo.AddComponent<AudioListener>();
            var cd = camGo.AddComponent<HDAdditionalCameraData>();
            cd.customRenderingSettings = true;
            cd.renderingPathCustomFrameSettingsOverrideMask.mask[(uint)FrameSettingsField.Water] = true;
            cd.renderingPathCustomFrameSettings.SetEnabled(FrameSettingsField.Water, true);
            cd.renderingPathCustomFrameSettingsOverrideMask.mask[(uint)FrameSettingsField.VolumetricClouds] = true;
            cd.renderingPathCustomFrameSettings.SetEnabled(FrameSettingsField.VolumetricClouds, true);
            var tpc = camGo.AddComponent<ThirdPersonCamera>(); tpc.target = knight.transform; tpc.input = knight.GetComponent<KnightInput>();
            knight.GetComponent<KnightController>().cam = tpc;

            // Wolf + horse from the forest, training dummies standing in the shallows
            var forest = EditorSceneManager.OpenScene("Assets/Scenes/KnightRealForest.unity", OpenSceneMode.Additive);
            foreach (var n in new[] { "Companion Wolf", "Companion Horse" })
            {
                var src = forest.GetRootGameObjects().FirstOrDefault(g => g.name == n); if (!src) continue;
                var c = Object.Instantiate(src); c.name = n; SceneManager.MoveGameObjectToScene(c, scene);
                var off = n.Contains("Wolf") ? new Vector3(1.4f, 0, 0.5f) : new Vector3(-3f, 0, -4f);
                var p = knight.transform.TransformPoint(off); p.y = Ground(p); c.transform.position = p;
                var wf = c.GetComponent<WolfFollow>(); if (wf) wf.target = knight.transform;
                var hf = c.GetComponent<HorseFollow>(); if (hf) hf.target = knight.transform;
            }
            // Portal to the Ancient Forest standing in the shallows: crossing it plays the knight -> samurai transformation
            var srcPortal = forest.GetRootGameObjects().FirstOrDefault(g => g.name == "Portal to Ice Age");
            if (srcPortal)
            {
                var portal = Object.Instantiate(srcPortal); portal.name = "Portal to Ancient Forest"; SceneManager.MoveGameObjectToScene(portal, scene);
                var pp = new Vector3(6f, 0, spawn.z - 3f); pp.y = Ground(pp);
                var face = spawn - pp; face.y = 0; portal.transform.SetPositionAndRotation(pp, Quaternion.LookRotation(face));
                foreach (var old in portal.GetComponents<PortalTravel>()) Object.DestroyImmediate(old);
                var tp = portal.AddComponent<TransformationPortal>(); tp.destinationScene = "KnightRealForest"; tp.label = "ANCIENT FOREST";
                tp.sparkMaterial = AssetDatabase.LoadAssetAtPath<Material>("Assets/Settings/FX_Spark.mat");
                Debug.Log($"[Sunset] portal at {pp}");
            }
            EditorSceneManager.CloseScene(forest, true);
            var dm = new Material(Shader.Find("HDRP/Lit")) { color = new Color(0.45f, 0.32f, 0.2f) }; AssetDatabase.CreateAsset(dm, "Assets/Scenes/SunsetDummy.mat");
            for (int i = 0; i < 3; i++)
            {
                var d = GameObject.CreatePrimitive(PrimitiveType.Capsule); d.name = "Training Dummy " + (i + 1);
                var p = new Vector3(-3f + i * 3f, 0, spawn.z + 5f); p.y = Ground(p) + 1f; d.transform.position = p;
                d.GetComponent<Renderer>().sharedMaterial = dm; d.AddComponent<TrainingDummy>();
            }

            // --- Rainbow: 42° arc around the anti-solar point (behind you when facing the sunset), additive, exposure-independent ---
            var rb = new Texture2D(4, 128, TextureFormat.RGBA32, false);
            for (int y = 0; y < 128; y++)
            {
                // full spectrum violet (inside) -> red (outside), only the outer 12% on each edge fades out
                float v = y / 127f; var c = Color.HSVToRGB(Mathf.Lerp(0.76f, 0f, Mathf.InverseLerp(0.1f, 0.9f, v)), 0.85f, 1f);
                float w = Mathf.SmoothStep(0f, 1f, v / 0.12f) * Mathf.SmoothStep(0f, 1f, (1f - v) / 0.12f);
                for (int x = 0; x < 4; x++) rb.SetPixel(x, y, c * w);
            }
            var rbm = new Material(Shader.Find("HDRP/Unlit")) { name = "HDRP_Rainbow" };
            rbm.SetFloat("_SurfaceType", 1f); rbm.SetFloat("_BlendMode", 1f); rbm.SetFloat("_DoubleSidedEnable", 1f);
            rbm.SetColor("_UnlitColor", Color.black); rbm.SetFloat("_UseEmissiveIntensity", 0f);
            rbm.SetTexture("_EmissiveColorMap", SaveTex("Assets/Settings/RainbowBands.png", rb));
            rbm.SetColor("_EmissiveColor", Color.white * 0.22f); rbm.SetFloat("_EmissiveExposureWeight", 0f);
            UnityEditor.Rendering.HighDefinition.HDShaderUtils.ResetMaterialKeywords(rbm);
            AssetDatabase.DeleteAsset("Assets/Settings/HDRP_Rainbow.mat"); AssetDatabase.CreateAsset(rbm, "Assets/Settings/HDRP_Rainbow.mat");
            float D = 420f, R = D * Mathf.Tan(24f * Mathf.Deg2Rad);   // ~24° arch: whole bow fits the third-person view
            int seg = 128; var vs = new Vector3[(seg + 1) * 2]; var uvs = new Vector2[vs.Length]; var tris = new int[seg * 6];
            for (int i = 0; i <= seg; i++)
            {
                float a = Mathf.PI * i / seg; var dir = new Vector3(Mathf.Cos(a), Mathf.Sin(a), 0);
                vs[i * 2] = dir * R * 0.91f; vs[i * 2 + 1] = dir * R; uvs[i * 2] = new Vector2(0.5f, 0); uvs[i * 2 + 1] = new Vector2(0.5f, 1);
                if (i < seg) { int k = i * 6, b = i * 2; tris[k] = b; tris[k + 1] = b + 1; tris[k + 2] = b + 2; tris[k + 3] = b + 1; tris[k + 4] = b + 3; tris[k + 5] = b + 2; }
            }
            var arc = new Mesh { name = "RainbowArc", vertices = vs, uv = uvs, triangles = tris }; arc.RecalculateBounds();
            AssetDatabase.CreateAsset(arc, "Assets/Scenes/SunsetRainbowArc.asset");
            var rgo = new GameObject("Rainbow"); rgo.AddComponent<MeshFilter>().sharedMesh = arc;
            var rmr = rgo.AddComponent<MeshRenderer>(); rmr.sharedMaterial = rbm; rmr.shadowCastingMode = ShadowCastingMode.Off;
            // artistic choice: placed over the sea in the sunset view, off to the right so it frames the sun instead of crossing it
            rgo.transform.position = spawn + new Vector3(0, 0, D);   // full arch centred over the sun, both feet in the sea
            rgo.transform.rotation = Quaternion.LookRotation(Vector3.forward);

            // --- Seabirds circling over the water toward the sun ---
            var bm = new Material(Shader.Find("HDRP/Lit")) { name = "HDRP_Bird" };
            bm.SetColor("_BaseColor", new Color(0.12f, 0.11f, 0.1f)); bm.SetFloat("_Smoothness", 0.2f); bm.SetFloat("_DoubleSidedEnable", 1f);
            UnityEditor.Rendering.HighDefinition.HDShaderUtils.ResetMaterialKeywords(bm);
            AssetDatabase.DeleteAsset("Assets/Settings/HDRP_Bird.mat"); AssetDatabase.CreateAsset(bm, "Assets/Settings/HDRP_Bird.mat");
            var flock = new GameObject("Seabirds").AddComponent<BirdFlock>(); flock.birdMaterial = bm;
            flock.transform.position = spawn + new Vector3(0, 0, 60f);

            // --- Spatial ambience: surf out at sea, lapping along the waterline, wind bed, gulls on the birds, wading splashes ---
            // real recordings (see Assets/Audio/Shore/CREDITS.txt)
            AudioClip A(string n) => AssetDatabase.LoadAssetAtPath<AudioClip>($"Assets/Audio/Shore/{n}.wav");
            var waves = new[] { A("Wave1"), A("Wave2"), A("Wave3"), A("Wave4") };
            flock.calls = new[] { A("Seagull Ambient 1"), A("Seagull Ambient 2"), A("Seagull Ambient 3"), A("Seagull Ambient 4"),
                                  A("Seagull Ambient 5"), A("Seagull Ambient 6"), A("Seagull Ambient 7"), A("Seagull Big Ambient") };
            wade.splashSounds = new[] { A("sfx_step_water_l"), A("sfx_step_water_r") };
            flock.transform.position = spawn + new Vector3(0, -12f, 35f);   // closer and lower so the gulls are heard
            var amb = new GameObject("Ambience").transform;
            // light ocean bed: gentle wave washes from 3 spots out at sea, overlapping at random so it never loops audibly
            for (int i = 0; i < 3; i++)
            {
                var s = new GameObject("Waves " + i).AddComponent<AudioSource>(); s.transform.SetParent(amb);
                s.transform.position = spawn + new Vector3(-30f + i * 30f, 0.3f, 18f);
                s.playOnAwake = false; s.volume = 0.45f; s.spatialBlend = 1f; s.spatialize = true; s.spread = 90f;
                s.rolloffMode = AudioRolloffMode.Logarithmic; s.minDistance = 15f; s.maxDistance = 200f;
                var r = s.gameObject.AddComponent<RandomOneShots>(); r.clips = waves; r.interval = new Vector2(2.5f, 5.5f);
            }
            AssetDatabase.SaveAssets();

            // --- N: cinematic sunset -> full-moon night over the sea (stars, moon glitter path on the water, cool haze) ---
            var night = ScriptableObject.CreateInstance<VolumeProfile>();
            night.Add<VisualEnvironment>(true).skyType.Override((int)SkyType.PhysicallyBased);
            var npbs = night.Add<PhysicallyBasedSky>(true);
            var starsTex = AssetDatabase.LoadAssetAtPath<Cubemap>("Assets/Environment/Ruins/NightStars.cubemap");
            if (starsTex) { npbs.spaceEmissionTexture.Override(starsTex); npbs.spaceEmissionMultiplier.Override(1.8f); }
            var nclouds = night.Add<VolumetricClouds>(true); nclouds.enable.Override(true); nclouds.cloudPreset = VolumetricClouds.CloudPresets.Sparse;
            var nfog = night.Add<Fog>(true); nfog.enabled.Override(true); nfog.enableVolumetricFog.Override(true); nfog.meanFreePath.Override(700f);
            nfog.anisotropy.Override(0.8f); nfog.albedo.Override(new Color(0.75f, 0.84f, 1f));
            var nex = night.Add<Exposure>(true); nex.mode.Override(ExposureMode.Automatic); nex.compensation.Override(-0.5f); nex.limitMin.Override(-4f); nex.limitMax.Override(16f);
            var nssr = night.Add<ScreenSpaceReflection>(true); nssr.enabled.Override(true); nssr.tracing.Override(RayCastingMode.RayTracing);
            var ngi = night.Add<GlobalIllumination>(true); ngi.enable.Override(true); ngi.tracing.Override(RayCastingMode.RayTracing);
            night.Add<ScreenSpaceAmbientOcclusion>(true).rayTracing.Override(true);
            night.Add<RayTracingSettings>(true);
            night.Add<Tonemapping>(true).mode.Override(TonemappingMode.ACES);
            var nca = night.Add<ColorAdjustments>(true); nca.saturation.Override(-5f); nca.contrast.Override(12f); nca.colorFilter.Override(new Color(0.8f, 0.88f, 1f));
            var nbl = night.Add<Bloom>(true); nbl.intensity.Override(0.3f); nbl.scatter.Override(0.75f);
            night.Add<ContactShadows>(true).enable.Override(true);
            AssetDatabase.DeleteAsset("Assets/Settings/HDRP_SunsetNight_Volume.asset"); AssetDatabase.CreateAsset(night, "Assets/Settings/HDRP_SunsetNight_Volume.asset");
            foreach (var vc in night.components) AssetDatabase.AddObjectToAsset(vc, night);
            var nvol = new GameObject("HDRP Volume Night").AddComponent<Volume>(); nvol.isGlobal = true; nvol.sharedProfile = night; nvol.priority = 1f; nvol.weight = 0f;
            var dnt = new GameObject("Day Night Toggle (N)").AddComponent<DayNightToggle>();
            dnt.skyLight = sun; dnt.dayVolume = vol; dnt.nightVolume = nvol; dnt.startAtNight = false;
            dnt.sunTravelDir = sun.transform.forward; dnt.sunLux = sun.intensity; dnt.sunKelvin = sun.colorTemperature;
            dnt.moonTravelDir = Quaternion.Euler(22f, 200f, 0f) * Vector3.forward;   // full moon well up over the sea, a little to the left
            dnt.moonLux = 4f; dnt.moonKelvin = 8500f; dnt.horizonElevation = -1f; dnt.horizonKelvin = 2000f; dnt.seconds = 10f;
            dnt.sunDiscDeg = hd.angularDiameter; dnt.moonDiscDeg = 1.4f; dnt.nightShaftBoost = 2f;
            dnt.sunHalo = hd.flareSize; dnt.sunHaloTint = hd.flareTint; dnt.moonHalo = 0.3f;
            dnt.dayOnly = new[] { rgo, flock.gameObject };

            EditorSceneManager.SaveScene(scene, Scene);
            var list = EditorBuildSettings.scenes.ToList(); if (!list.Any(s => s.path == Scene)) list.Add(new EditorBuildSettingsScene(Scene, true));
            EditorBuildSettings.scenes = list.ToArray();
            AssetDatabase.SaveAssets();
            Debug.Log($"[Sunset] built, knight at {spawn} (water depth {-spawn.y:0.00} m)"); EditorApplication.Exit(0);
        }
        catch (System.Exception e) { Debug.LogError("[Sunset] " + e); EditorApplication.Exit(1); }
    }
}
