using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.Rendering.HighDefinition;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.HighDefinition;
using UnityEngine.SceneManagement;

// Stained-glass church: low sun behind a great sunburst window. Coloured light patches on the floor, pews and walls come from
// RAY-TRACED COLOURED SHADOWS (the sun's shadow rays are tinted by each glass pane's transmittance). Mirror-polished floor and
// pews give ray-traced reflections of the windows; ray-traced GI spreads the colour; volumetric fog makes the beams.
public static class ChurchBuilder
{
    const string ScenePath = "Assets/Scenes/KnightChurch.unity", D = "Assets/Environment/Church";
    const float HalfW = 8f, Len = 40f, WallH = 9f, Ridge = 17f;
    static System.Random rng = new System.Random(11);
    static float Rnd(float a, float b) => a + (float)rng.NextDouble() * (b - a);
    static Transform root;
    static Material[] palette; static Material leadM;

    public static void RunBatch()
    {
        try
        {
            System.IO.Directory.CreateDirectory(D);
            foreach (var g in AssetDatabase.FindAssets("", new[] { D }).Select(AssetDatabase.GUIDToAssetPath)
                         .Where(p => System.Text.RegularExpressions.Regex.IsMatch(System.IO.Path.GetFileName(p), "^(Panel|Glass|Lead|Cookie)_")).ToList())
                AssetDatabase.DeleteAsset(g);                                                       // clear generated meshes/cookies from earlier builds
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            root = new GameObject("Church").transform; projectors.Clear();

            // ---------- materials ----------
            var floor = Lit("Church_Floor", TileTex(), 0.94f, 0f, 1f / 2.4f);
            var plaster = Lit("Church_Plaster", NoiseTex("plaster", new Color(0.78f, 0.74f, 0.67f), 0.04f, 6f), 0.3f, 0f, 1f / 3f);
            var wood = Lit("Church_PewWood", WoodTex(), 0.78f, 0f, 1f / 1.5f);
            var beam = Lit("Church_RoofWood", NoiseTex("roofwood", new Color(0.16f, 0.1f, 0.06f), 0.05f, 30f), 0.35f, 0f, 1f / 3f);
            var cloth = Lit("Church_Cloth", null, 0.15f, 0f, 1f, new Color(0.93f, 0.92f, 0.88f));
            var brass = Lit("Church_Brass", null, 0.85f, 1f, 1f, new Color(0.95f, 0.75f, 0.38f));
            var stone = Lit("Church_Stone", NoiseTex("stone", new Color(0.6f, 0.57f, 0.52f), 0.08f, 12f), 0.55f, 0f, 1f / 2f);
            leadM = Lit("Church_Lead", null, 0.4f, 0.8f, 1f, new Color(0.05f, 0.05f, 0.05f)); leadM.SetFloat("_DoubleSidedEnable", 1f); HDShaderUtils.ResetMaterialKeywords(leadM); EditorUtility.SetDirty(leadM);
            var cols = new[] {
                new Color(0.85f, 0.08f, 0.08f), new Color(1f, 0.45f, 0.05f), new Color(1f, 0.82f, 0.15f), new Color(0.1f, 0.65f, 0.2f),
                new Color(0.08f, 0.25f, 0.95f), new Color(0.5f, 0.12f, 0.85f), new Color(0.95f, 0.15f, 0.55f), new Color(0.1f, 0.75f, 0.8f),
                new Color(1f, 0.95f, 0.7f) };
            palette = cols.Select((c, i) => StainedGlass("Church_Glass" + i, c)).ToArray(); glassCols = cols;

            // ---------- shell ----------
            Box("Floor", new Vector3(0, -0.25f, Len / 2f), new Vector3(HalfW * 2f + 1f, 0.5f, Len + 1f), floor);
            Box("Ground", new Vector3(0, -0.27f, Len / 2f), new Vector3(300f, 0.5f, 300f), stone);
            Box("Entrance Wall", new Vector3(0, Ridge / 2f, -0.4f), new Vector3(HalfW * 2f + 1.6f, Ridge, 0.8f), plaster);
            float bay = 5f;
            foreach (float side in new[] { -1f, 1f })
            {
                Box("Side Wall Base", new Vector3(side * HalfW, WallH / 2f, 2.5f / 2f), new Vector3(0.8f, WallH, 2.5f), plaster);
                for (int i = 0; i < 7; i++)
                {
                    float z = 2.5f + bay * (i + 0.5f);
                    var loop = Pointed(0.9f, 2.8f, 6.2f, 10);
                    var panel = Mesh("Side Bay", Panel(bay, WallH, 0.8f, loop), new Vector3(side * HalfW, 0, z), Quaternion.Euler(0, 90, 0), plaster, true);
                    StainedWindow(panel.transform, loop, new Vector2(0, 4.8f), 5, false);
                }
                Box("Side Wall End", new Vector3(side * HalfW, WallH / 2f, Len - 1.25f), new Vector3(0.8f, WallH, 2.5f), plaster);
            }
            // great window wall (three lancets) behind the altar
            var main = Pointed(3.2f, 2.6f, 8f, 16); var lancet = Pointed(0.65f, 3.2f, 9.5f, 10);
            var mp = Mesh("Great Window", Panel(9f, Ridge, 0.9f, main), new Vector3(0, 0, Len), Quaternion.identity, plaster, true);
            StainedWindow(mp.transform, main, new Vector2(0, 7.6f), 8, true);
            foreach (float s in new[] { -1f, 1f })
            {
                var lp = Mesh("Lancet Wall", Panel(3.5f + 0.8f, Ridge, 0.9f, lancet), new Vector3(s * (4.5f + 2.15f), 0, Len), Quaternion.identity, plaster, true);
                StainedWindow(lp.transform, lancet, new Vector2(0, 7f), 6, true);
            }
            // pitched roof + trusses
            float slope = Mathf.Atan2(Ridge - WallH, HalfW) * Mathf.Rad2Deg, rl = Mathf.Sqrt(HalfW * HalfW + (Ridge - WallH) * (Ridge - WallH)) + 0.8f;
            foreach (float s in new[] { -1f, 1f })
            {
                var r = Box("Roof", new Vector3(s * HalfW / 2f, (WallH + Ridge) / 2f + 0.3f, Len / 2f), new Vector3(rl, 0.4f, Len + 1.5f), beam);
                r.transform.rotation = Quaternion.Euler(0, 0, s * -slope);
            }
            for (float z = 4f; z < Len; z += 5f)
            {
                Box("Tie Beam", new Vector3(0, WallH + 0.2f, z), new Vector3(HalfW * 2f, 0.35f, 0.3f), beam);
                foreach (float s in new[] { -1f, 1f })
                { var b = Box("Rafter", new Vector3(s * HalfW / 2f, (WallH + Ridge) / 2f - 0.1f, z), new Vector3(rl, 0.3f, 0.3f), beam); b.transform.rotation = Quaternion.Euler(0, 0, s * -slope); }
            }

            // ---------- pews ----------
            for (int row = 0; row < 11; row++)
                foreach (float s in new[] { -1f, 1f })
                {
                    float z = 7f + row * 1.35f; var c = new Vector3(s * (1.7f + 2.4f), 0, z);
                    Box("Pew Seat", c + new Vector3(0, 0.45f, 0), new Vector3(4.6f, 0.07f, 0.48f), wood);
                    var back = Box("Pew Back", c + new Vector3(0, 0.82f, 0.26f), new Vector3(4.6f, 0.75f, 0.05f), wood); back.transform.rotation = Quaternion.Euler(-8f, 0, 0);
                    Box("Pew Kneeler", c + new Vector3(0, 0.15f, -0.45f), new Vector3(4.4f, 0.06f, 0.18f), wood);
                    foreach (float e in new[] { -1f, 1f }) Box("Pew End", c + new Vector3(e * 2.33f, 0.52f, 0.05f), new Vector3(0.07f, 1.04f, 0.62f), wood);
                }

            // ---------- sanctuary: steps, altar, candles ----------
            Box("Sanctuary Step 1", new Vector3(0, 0.15f, Len - 5f), new Vector3(HalfW * 2f, 0.3f, 10f), stone);
            Box("Sanctuary Step 2", new Vector3(0, 0.4f, Len - 3.5f), new Vector3(10f, 0.2f, 7f), floor);
            Box("Altar", new Vector3(0, 1.0f, Len - 3.2f), new Vector3(3.2f, 1.0f, 1.2f), stone);
            Box("Altar Cloth", new Vector3(0, 1.52f, Len - 3.2f), new Vector3(3.4f, 0.04f, 1.3f), cloth);
            Box("Altar Runner", new Vector3(0, 1.1f, Len - 3.84f), new Vector3(1.2f, 0.85f, 0.02f), cloth);
            foreach (float s in new[] { -1f, 1f })
            {
                var stick = Box("Candlestick", new Vector3(s * 1.2f, 1.85f, Len - 3.2f), new Vector3(0.08f, 0.6f, 0.08f), brass);
                var l = new GameObject("Candle Light").AddComponent<Light>(); l.transform.SetParent(root); l.type = LightType.Point;
                l.transform.position = new Vector3(s * 1.2f, 2.25f, Len - 3.2f); l.lightUnit = LightUnit.Lumen; l.intensity = 120f;
                l.useColorTemperature = true; l.colorTemperature = 1900f; l.range = 6f; l.gameObject.AddComponent<HDAdditionalLightData>();
            }
            Box("Cross V", new Vector3(0, 2.6f, Len - 3.4f), new Vector3(0.09f, 1.1f, 0.06f), brass);
            Box("Cross H", new Vector3(0, 2.85f, Len - 3.4f), new Vector3(0.6f, 0.09f, 0.06f), brass);

            // ---------- sun, volume ----------
            var sun = new GameObject("Sun").AddComponent<Light>(); sun.type = LightType.Directional; RenderSettings.sun = sun;
            sun.transform.rotation = Quaternion.LookRotation(SunDir);   // low, behind the great window, a little to the right (glass blocks it; projectors carry the colour in)
            sun.lightUnit = LightUnit.Lux; sun.intensity = 110000f; sun.useColorTemperature = true; sun.colorTemperature = 3600f; sun.shadows = LightShadows.Soft;
            var hd = sun.gameObject.AddComponent<HDAdditionalLightData>(); hd.useRayTracedShadows = true; hd.SetShadowResolution(4096);
            SetMember(hd, "colorShadow", false); SetMember(hd, "numRayTracingSamples", 2);

            var prof = ScriptableObject.CreateInstance<VolumeProfile>();
            prof.Add<VisualEnvironment>(true).skyType.Override((int)SkyType.PhysicallyBased);
            prof.Add<PhysicallyBasedSky>(true);
            var fog = prof.Add<Fog>(true); fog.enabled.Override(true); fog.enableVolumetricFog.Override(true);
            fog.meanFreePath.Override(42f); fog.baseHeight.Override(0f); fog.maximumHeight.Override(25f);
            fog.anisotropy.Override(0.85f); fog.albedo.Override(new Color(1f, 0.97f, 0.92f));
            var ex = prof.Add<Exposure>(true); ex.mode.Override(ExposureMode.Automatic); ex.compensation.Override(0.2f); ex.limitMin.Override(4f); ex.limitMax.Override(14f);
            var ssr = prof.Add<ScreenSpaceReflection>(true); ssr.enabled.Override(true); ssr.enabledTransparent.Override(true); ssr.tracing.Override(RayCastingMode.RayTracing);
            var gi = prof.Add<GlobalIllumination>(true); gi.enable.Override(true); gi.tracing.Override(RayCastingMode.RayTracing);
            prof.Add<ScreenSpaceAmbientOcclusion>(true).rayTracing.Override(true);
            prof.Add<RayTracingSettings>(true);
            prof.Add<Tonemapping>(true).mode.Override(TonemappingMode.ACES);
            var ca = prof.Add<ColorAdjustments>(true); ca.saturation.Override(18f); ca.contrast.Override(12f);
            prof.Add<Bloom>(true).intensity.Override(0.35f);
            prof.Add<ContactShadows>(true).enable.Override(true);
            AssetDatabase.DeleteAsset("Assets/Settings/HDRP_Church_Volume.asset"); AssetDatabase.CreateAsset(prof, "Assets/Settings/HDRP_Church_Volume.asset"); foreach (var vc in prof.components) AssetDatabase.AddObjectToAsset(vc, prof);   // save each effect inside the profile file
            var vol = new GameObject("HDRP Volume").AddComponent<Volume>(); vol.isGlobal = true; vol.sharedProfile = prof;

            // ---------- NIGHT (N toggles a cinematic time-lapse): moonlight through the glass, stars, blue haze, candles take over ----------
            var night = ScriptableObject.CreateInstance<VolumeProfile>();
            night.Add<VisualEnvironment>(true).skyType.Override((int)SkyType.PhysicallyBased);
            var npbs = night.Add<PhysicallyBasedSky>(true);
            var starsTex = AssetDatabase.LoadAssetAtPath<Cubemap>("Assets/Environment/Ruins/NightStars.cubemap");
            if (starsTex) { npbs.spaceEmissionTexture.Override(starsTex); npbs.spaceEmissionMultiplier.Override(1.6f); }
            var nfog = night.Add<Fog>(true); nfog.enabled.Override(true); nfog.enableVolumetricFog.Override(true);
            nfog.meanFreePath.Override(32f); nfog.baseHeight.Override(0f); nfog.maximumHeight.Override(25f);
            nfog.anisotropy.Override(0.85f); nfog.albedo.Override(new Color(0.75f, 0.84f, 1f));
            var nex = night.Add<Exposure>(true); nex.mode.Override(ExposureMode.Automatic); nex.compensation.Override(-0.4f); nex.limitMin.Override(-4f); nex.limitMax.Override(14f);
            var nssr = night.Add<ScreenSpaceReflection>(true); nssr.enabled.Override(true); nssr.enabledTransparent.Override(true); nssr.tracing.Override(RayCastingMode.RayTracing);
            var ngi = night.Add<GlobalIllumination>(true); ngi.enable.Override(true); ngi.tracing.Override(RayCastingMode.RayTracing);
            night.Add<ScreenSpaceAmbientOcclusion>(true).rayTracing.Override(true);
            night.Add<RayTracingSettings>(true);
            night.Add<Tonemapping>(true).mode.Override(TonemappingMode.ACES);
            var nca = night.Add<ColorAdjustments>(true); nca.saturation.Override(4f); nca.contrast.Override(14f); nca.colorFilter.Override(new Color(0.82f, 0.88f, 1f));
            var nb = night.Add<Bloom>(true); nb.intensity.Override(0.45f); nb.scatter.Override(0.8f);
            night.Add<ContactShadows>(true).enable.Override(true);
            AssetDatabase.DeleteAsset("Assets/Settings/HDRP_ChurchNight_Volume.asset"); AssetDatabase.CreateAsset(night, "Assets/Settings/HDRP_ChurchNight_Volume.asset");
            foreach (var vc in night.components) AssetDatabase.AddObjectToAsset(vc, night);
            var nvol = new GameObject("HDRP Volume Night").AddComponent<Volume>(); nvol.isGlobal = true; nvol.sharedProfile = night; nvol.priority = 1f; nvol.weight = 0f;
            var dnt = new GameObject("Day Night Toggle (N)").AddComponent<DayNightToggle>();
            dnt.skyLight = sun; dnt.dayVolume = vol; dnt.nightVolume = nvol; dnt.startAtNight = false;
            dnt.sunTravelDir = SunDir; dnt.sunLux = sun.intensity; dnt.sunKelvin = sun.colorTemperature;
            dnt.moonTravelDir = new Vector3(-0.1f, -0.55f, -0.83f); dnt.moonLux = 3f; dnt.moonKelvin = 9500f;
            dnt.linkedLights = projectors.ToArray();

            // ---------- knight, camera, wolf ----------
            var spawn = new Vector3(0, 0, 3.5f);
            var knight = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Characters/ForgottenKnight/ForgottenKnight.prefab"), scene);
            knight.transform.SetPositionAndRotation(spawn, Quaternion.identity);
            var camGo = new GameObject("Main Camera") { tag = "MainCamera" };
            var cam = camGo.AddComponent<Camera>(); cam.nearClipPlane = 0.05f; cam.farClipPlane = 1500f; camGo.AddComponent<AudioListener>();
            var cd = camGo.AddComponent<HDAdditionalCameraData>(); cd.customRenderingSettings = true;
            foreach (var f in new[] { FrameSettingsField.TransparentSSR, FrameSettingsField.Volumetrics, FrameSettingsField.Refraction, FrameSettingsField.ScreenSpaceShadows, FrameSettingsField.RayTracing })
            { cd.renderingPathCustomFrameSettingsOverrideMask.mask[(uint)f] = true; cd.renderingPathCustomFrameSettings.SetEnabled(f, true); }
            var tpc = camGo.AddComponent<ThirdPersonCamera>(); tpc.target = knight.transform; tpc.input = knight.GetComponent<KnightInput>();
            knight.GetComponent<KnightController>().cam = tpc;
            var forest = EditorSceneManager.OpenScene("Assets/Scenes/KnightRealForest.unity", OpenSceneMode.Additive);
            var wolfSrc = forest.GetRootGameObjects().FirstOrDefault(g => g.name == "Companion Wolf");
            if (wolfSrc)
            {
                var w = Object.Instantiate(wolfSrc); w.name = "Companion Wolf"; SceneManager.MoveGameObjectToScene(w, scene);
                w.transform.position = spawn + new Vector3(1.1f, 0, 0.4f); var wf = w.GetComponent<WolfFollow>(); if (wf) wf.target = knight.transform;
            }
            EditorSceneManager.CloseScene(forest, true);
            var rz = new GameObject("Church Reverb").AddComponent<AudioReverbZone>(); rz.transform.position = new Vector3(0, 6, Len / 2f);
            rz.reverbPreset = AudioReverbPreset.Concerthall; rz.minDistance = 18f; rz.maxDistance = 30f;

            EditorSceneManager.SaveScene(scene, ScenePath);
            var list = EditorBuildSettings.scenes.ToList(); if (!list.Any(s => s.path == ScenePath)) list.Add(new EditorBuildSettingsScene(ScenePath, true));
            EditorBuildSettings.scenes = list.ToArray(); AssetDatabase.SaveAssets();
            Debug.Log("[Church] built"); EditorApplication.Exit(0);
        }
        catch (System.Exception e) { Debug.LogError("[Church] " + e); EditorApplication.Exit(1); }
    }

    // ================= materials & textures =================
    static void SetMember(object o, string name, object v)
    {
        const System.Reflection.BindingFlags F = System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Instance;
        try
        {
            var pr = o.GetType().GetProperty(name, F); if (pr != null && pr.CanWrite) { pr.SetValue(o, System.Convert.ChangeType(v, pr.PropertyType)); return; }
            var fi = o.GetType().GetField(name, F); if (fi != null) { fi.SetValue(o, System.Convert.ChangeType(v, fi.FieldType)); return; }
            Debug.LogWarning("[Church] no member " + name);
        }
        catch (System.Exception e) { Debug.LogWarning($"[Church] {name}: {e.Message}"); }
    }

    static void Save(Material m) { HDShaderUtils.ResetMaterialKeywords(m); var p = $"{D}/{m.name}.mat"; AssetDatabase.DeleteAsset(p); AssetDatabase.CreateAsset(m, p); }

    static Material Lit(string n, Texture2D tex, float smooth, float metal, float worldScale, Color? col = null)
    {
        var m = new Material(Shader.Find("HDRP/Lit")) { name = n };
        if (tex) { m.SetTexture("_BaseColorMap", tex); m.SetFloat("_UVBase", 5f); m.SetFloat("_TexWorldScale", worldScale); }
        m.SetColor("_BaseColor", col ?? Color.white); m.SetFloat("_Smoothness", smooth); m.SetFloat("_Metallic", metal);
        Save(m); return m;
    }

    static Material StainedGlass(string n, Color c)
    {
        var m = new Material(Shader.Find("HDRP/Lit")) { name = n };
        m.SetFloat("_SurfaceType", 1f); m.SetFloat("_BlendMode", 0f); m.SetFloat("_DoubleSidedEnable", 1f);
        m.SetColor("_BaseColor", new Color(c.r, c.g, c.b, 0.3f)); m.SetFloat("_Smoothness", 0.93f);
        m.SetFloat("_RefractionModel", 3f);                           // Thin: background (sky/sun) is seen through, tinted
        m.SetColor("_TransmittanceColor", c); m.SetFloat("_ATDistance", 0.4f); m.SetFloat("_Ior", 1.5f);
        m.SetFloat("_EnableBlendModePreserveSpecularLighting", 1f); m.SetFloat("_ReceivesSSRTransparent", 1f);
        // back-lit glow: the sun behind the glass makes each pane shine
        m.SetColor("_EmissiveColor", c * 1.6f); m.SetFloat("_EmissiveExposureWeight", 0f); m.SetFloat("_UseEmissiveIntensity", 0f);
        Save(m); return m;
    }

    static Texture2D SaveTex(string n, Texture2D t)
    {
        var p = $"{D}/{n}.png"; System.IO.File.WriteAllBytes(p, t.EncodeToPNG()); AssetDatabase.ImportAsset(p);
        var ti = (TextureImporter)AssetImporter.GetAtPath(p); ti.wrapMode = TextureWrapMode.Repeat; ti.SaveAndReimport();
        return AssetDatabase.LoadAssetAtPath<Texture2D>(p);
    }

    // polished stone tiles: large slabs, subtle veining, thin dark joints
    static Texture2D TileTex()
    {
        int S = 512; var t = new Texture2D(S, S, TextureFormat.RGBA32, true);
        for (int y = 0; y < S; y++) for (int x = 0; x < S; x++)
        {
            float u = x / (float)S, v = y / (float)S; int tile = (u < 0.5f ? 0 : 1) + (v < 0.5f ? 0 : 2);
            float tone = new[] { 0.0f, 0.05f, 0.03f, -0.02f }[tile];
            float vein = Mathf.PerlinNoise(u * 6f + tile * 3f, v * 2f) * 0.6f + Mathf.PerlinNoise(u * 25f, v * 25f) * 0.4f;
            var c = new Color(0.36f, 0.28f, 0.22f) * (0.82f + vein * 0.35f + tone);
            float gx = Mathf.Min(Mathf.Abs(u - 0.5f), Mathf.Min(u, 1 - u)), gy = Mathf.Min(Mathf.Abs(v - 0.5f), Mathf.Min(v, 1 - v));
            if (Mathf.Min(gx, gy) < 0.003f) c *= 0.45f;
            c.a = 1; t.SetPixel(x, y, c);
        }
        return SaveTex("FloorTiles", t);
    }

    static Texture2D WoodTex()
    {
        int S = 512; var t = new Texture2D(S, S, TextureFormat.RGBA32, true);
        for (int y = 0; y < S; y++) for (int x = 0; x < S; x++)
        {
            float u = x / (float)S, v = y / (float)S;
            float g = Mathf.Sin((v * 40f + Mathf.PerlinNoise(u * 3f, v * 8f) * 6f) * Mathf.PI) * 0.5f + 0.5f;
            var c = Color.Lerp(new Color(0.18f, 0.08f, 0.035f), new Color(0.3f, 0.15f, 0.07f), g * 0.7f + Mathf.PerlinNoise(u * 40f, v * 2f) * 0.3f);
            c.a = 1; t.SetPixel(x, y, c);
        }
        return SaveTex("PewWood", t);
    }

    static Texture2D NoiseTex(string n, Color baseC, float amp, float freq)
    {
        int S = 256; var t = new Texture2D(S, S, TextureFormat.RGBA32, true);
        for (int y = 0; y < S; y++) for (int x = 0; x < S; x++)
        { float k = 1f + (Mathf.PerlinNoise(x / (float)S * freq, y / (float)S * freq) - 0.5f) * 2f * amp; var c = baseC * k; c.a = 1; t.SetPixel(x, y, c); }
        return SaveTex(n, t);
    }

    // ================= geometry =================
    static GameObject Box(string n, Vector3 c, Vector3 s, Material m)
    {
        var g = GameObject.CreatePrimitive(PrimitiveType.Cube); g.name = n; g.transform.SetParent(root);
        g.transform.position = c; g.transform.localScale = s; g.GetComponent<Renderer>().sharedMaterial = m; g.isStatic = true; return g;
    }

    static GameObject Mesh(string n, Mesh mesh, Vector3 p, Quaternion r, Material m, bool collide)
    {
        var g = new GameObject(n); g.transform.SetParent(root); g.transform.SetPositionAndRotation(p, r); g.isStatic = true;
        g.AddComponent<MeshFilter>().sharedMesh = mesh; g.AddComponent<MeshRenderer>().sharedMaterial = m;
        if (collide) g.AddComponent<MeshCollider>().sharedMesh = mesh; return g;
    }

    // Gothic (equilateral pointed) window outline, counter-clockwise from bottom centre
    static List<Vector2> Pointed(float hw, float sill, float spring, int m)
    {
        var l = new List<Vector2>(); float apexY = spring + Mathf.Sqrt(3f) * hw;
        for (int i = 0; i < m; i++) l.Add(new Vector2(hw * i / m, sill));
        for (int i = 0; i < m; i++) l.Add(new Vector2(hw, Mathf.Lerp(sill, spring, i / (float)m)));
        for (int i = 0; i < m; i++) { float a = Mathf.Lerp(0f, Mathf.PI / 3f, i / (float)m); l.Add(new Vector2(-hw + 2 * hw * Mathf.Cos(a), spring + 2 * hw * Mathf.Sin(a))); }
        for (int i = 0; i < m; i++) { float a = Mathf.Lerp(2f * Mathf.PI / 3f, Mathf.PI, i / (float)m); l.Add(new Vector2(hw + 2 * hw * Mathf.Cos(a), spring + 2 * hw * Mathf.Sin(a))); }
        for (int i = 0; i < m; i++) l.Add(new Vector2(-hw, Mathf.Lerp(spring, sill, i / (float)m)));
        for (int i = 0; i < m; i++) l.Add(new Vector2(-hw + hw * i / m, sill));
        return l;
    }

    // Solid wall panel (w x h x th, base y=0, centred x) with the given hole
    static Mesh Panel(float w, float h, float th, List<Vector2> hl)
    {
        int n = hl.Count; var cen = new Vector2(0, hl.Average(p => p.y));
        var ol = hl.Select(p =>
        {
            var d = (p - cen).normalized; float tx = d.x > 1e-4f ? (w / 2 - cen.x) / d.x : d.x < -1e-4f ? (-w / 2 - cen.x) / d.x : 1e9f;
            float ty = d.y > 1e-4f ? (h - cen.y) / d.y : d.y < -1e-4f ? -cen.y / d.y : 1e9f; return cen + d * Mathf.Min(tx, ty);
        }).ToList();
        foreach (var corner in new[] { new Vector2(-w / 2, 0), new Vector2(w / 2, 0), new Vector2(w / 2, h), new Vector2(-w / 2, h) })
        { int bi = 0; float bd = 1e9f; for (int i = 0; i < n; i++) { float dd = (ol[i] - corner).sqrMagnitude; if (dd < bd) { bd = dd; bi = i; } } ol[bi] = corner; }
        var v = new List<Vector3>(); var t = new List<int>();
        void Ring(List<Vector2> a, List<Vector2> b, float za, float zb, bool flip)
        {
            int s0 = v.Count;
            for (int i = 0; i < n; i++) { v.Add(new Vector3(a[i].x, a[i].y, za)); v.Add(new Vector3(b[i].x, b[i].y, zb)); }
            for (int i = 0; i < n; i++)
            {
                int j = (i + 1) % n, a0 = s0 + i * 2, b0 = a0 + 1, a1 = s0 + j * 2, b1 = a1 + 1;
                if (!flip) t.AddRange(new[] { a0, b0, a1, a1, b0, b1 }); else t.AddRange(new[] { a0, a1, b0, a1, b1, b0 });
            }
        }
        Ring(hl, ol, -th / 2, -th / 2, true); Ring(hl, ol, th / 2, th / 2, false); Ring(hl, hl, -th / 2, th / 2, false); Ring(ol, ol, -th / 2, th / 2, true);
        var m = new Mesh(); m.SetVertices(v); m.SetTriangles(t, 0); m.RecalculateNormals(); m.RecalculateBounds();
        m.name = "Panel"; AssetDatabase.CreateAsset(m, $"{D}/Panel_{System.Guid.NewGuid().ToString("N").Substring(0, 8)}.asset"); return m;
    }

    // Stained glass filling the opening: polar cells from a centre point to the outline (a sunburst for the great window,
    // a jewel patchwork for the others), each cell a coloured pane; lead cames along every cell edge (they cast the dark lines).
    static void StainedWindow(Transform wall, List<Vector2> loop, Vector2 c, int rings, bool burst)
    {
        int n = loop.Count, step = 2, wedges = n / step;
        var verts = new List<Vector3>(); var subs = palette.Select(_ => new List<int>()).ToArray();
        var lv = new List<Vector3>(); var lt = new List<int>();
        Vector2 P(int k, int j) => c + (loop[(j * step) % n] - c) * (k / (float)rings);
        void Lead(Vector2 a, Vector2 b)
        {
            var d = (b - a).normalized; var nn = new Vector2(-d.y, d.x) * 0.022f;
            foreach (float z in new[] { -0.03f, 0.03f })
            {
                int i = lv.Count; lv.Add(new Vector3(a.x - nn.x, a.y - nn.y, z)); lv.Add(new Vector3(a.x + nn.x, a.y + nn.y, z));
                lv.Add(new Vector3(b.x + nn.x, b.y + nn.y, z)); lv.Add(new Vector3(b.x - nn.x, b.y - nn.y, z)); lt.AddRange(new[] { i, i + 1, i + 2, i, i + 2, i + 3 });
            }
        }
        int centre = burst ? 8 : rng.Next(0, 8);
        var mats = new int[rings, wedges]; var radials = new bool[rings, wedges];
        for (int k = 0; k < rings; k++)
            for (int j = 0; j < wedges; j++)
            {
                int mat;
                if (burst) mat = k == 0 ? 8 : k == 1 ? (j % 2 == 0 ? 2 : 8) : k < rings - 2 ? new[] { 1, 0, 2, 4, 5, 1, 7, 6 }[(j + k / 3) % 8] : new[] { 4, 5, 3, 0, 7, 4, 6, 3 }[(j + k) % 8];
                else mat = k == 0 ? centre : rng.Next(0, 8);
                var a = P(k, j); var b = P(k + 1, j); var cc = P(k + 1, j + 1); var d = P(k, j + 1);
                int i = verts.Count; verts.AddRange(new[] { (Vector3)a, (Vector3)b, (Vector3)cc, (Vector3)d });
                subs[mat].AddRange(new[] { i, i + 1, i + 2, i, i + 2, i + 3 });
                // radial leads get sparser toward the centre so the middle doesn't clot into a black blob
                bool radial = k > 0 && (k >= rings / 2 || j % (k == 1 ? 6 : 3) == 0);
                if (radial) Lead(a, b);
                Lead(b, cc);
                mats[k, j] = mat; radials[k, j] = radial;
            }
        var gm = new Mesh { name = "StainedGlass", subMeshCount = palette.Length }; gm.SetVertices(verts);
        for (int s = 0; s < palette.Length; s++) gm.SetTriangles(subs[s], s);
        gm.RecalculateNormals(); gm.RecalculateBounds(); AssetDatabase.CreateAsset(gm, $"{D}/Glass_{System.Guid.NewGuid().ToString("N").Substring(0, 8)}.asset");
        var go = new GameObject("Stained Glass"); go.transform.SetParent(wall, false);
        go.AddComponent<MeshFilter>().sharedMesh = gm; var mr = go.AddComponent<MeshRenderer>(); mr.sharedMaterials = palette;
        mr.shadowCastingMode = ShadowCastingMode.On;                  // glass must cast (coloured) ray-traced shadows
        var lm = new Mesh { name = "Lead" }; lm.SetVertices(lv); lm.SetTriangles(lt, 0); lm.RecalculateNormals(); lm.RecalculateBounds();
        AssetDatabase.CreateAsset(lm, $"{D}/Lead_{System.Guid.NewGuid().ToString("N").Substring(0, 8)}.asset");
        var lg = new GameObject("Lead Cames"); lg.transform.SetParent(wall, false);
        lg.AddComponent<MeshFilter>().sharedMesh = lm; lg.AddComponent<MeshRenderer>().sharedMaterial = leadM;
        WindowProjector(wall, loop, c, rings, step, mats, radials);
    }

    // ---- Coloured sunlight through the glass: a distant spot light along the sun direction, whose cookie is this window's
    // own pane pattern (lead lines included) as seen from the light. Gives coloured floor/pew patches AND coloured volumetric shafts.
    public static readonly Vector3 SunDir = new Vector3(-0.04f, -0.34f, -0.94f).normalized;   // straight down the aisle from the great window
    static Color[] glassCols; static readonly List<Light> projectors = new();

    static void WindowProjector(Transform wall, List<Vector2> loop, Vector2 c, int rings, int step, int[,] mats, bool[,] radials)
    {
        var centreW = wall.TransformPoint(new Vector3(c.x, c.y, 0));
        var n = wall.forward; if (Vector3.Dot(n, new Vector3(0, centreW.y, Len / 2f) - centreW) < 0) n = -n;   // inward normal
        // great-window wall: the real sun direction. Side windows: an artistic steep shaft angled inward and toward the entrance,
        // so every window throws its colours onto the pews and floor (as in the reference image).
        bool burstWall = Vector3.Dot(n, Vector3.back) > 0.9f;
        var fwd = burstWall ? SunDir : (n * 0.5f + Vector3.down * 0.65f + Vector3.back * 0.45f).normalized;
        const float dist = 70f; var L = centreW - fwd * dist;
        var right = Vector3.Cross(Vector3.up, fwd).normalized; var up = Vector3.Cross(fwd, right);
        float tan = 0f;
        foreach (var p in loop)
        {
            var w = wall.TransformPoint(new Vector3(p.x, p.y, 0)) - L; float z = Vector3.Dot(w, fwd);
            tan = Mathf.Max(tan, Mathf.Abs(Vector3.Dot(w, right) / z), Mathf.Abs(Vector3.Dot(w, up) / z));
        }
        tan *= 1.04f;
        int wedges = loop.Count / step, S = 256; float lead = 0.03f;
        var ang = new float[wedges + 1]; float a0 = Mathf.Atan2(loop[0].y - c.y, loop[0].x - c.x);
        for (int j = 0; j <= wedges; j++) { var b = loop[(j * step) % loop.Count] - c; float a = Mathf.Atan2(b.y, b.x) - a0; while (a < 0) a += Mathf.PI * 2; ang[j] = j == wedges ? Mathf.PI * 2 : a; }
        var tex = new Texture2D(S, S, TextureFormat.RGBA32, false); var px = new Color[S * S];
        for (int y = 0; y < S; y++) for (int x = 0; x < S; x++)
        {
            var dir = fwd + ((x + 0.5f) / S * 2f - 1f) * tan * right + ((y + 0.5f) / S * 2f - 1f) * tan * up;
            float t = Vector3.Dot(centreW - L, wall.forward) / Vector3.Dot(dir, wall.forward);
            var q3 = wall.InverseTransformPoint(L + dir * t); var d = new Vector2(q3.x, q3.y) - c;
            float th = Mathf.Atan2(d.y, d.x) - a0; while (th < 0) th += Mathf.PI * 2;
            int j = 0; while (j < wedges - 1 && th > ang[j + 1]) j++;
            var B0 = loop[(j * step) % loop.Count]; var B1 = loop[((j + 1) * step) % loop.Count];
            // where does the ray from c along d cross the outline segment B0->B1?
            var e = B1 - B0; var cb = B0 - c; float den = d.x * e.y - d.y * e.x;
            float s = Mathf.Abs(den) < 1e-6f ? 0.5f : (cb.x * d.y - cb.y * d.x) / den; s = Mathf.Clamp01(s);
            var Q = B0 + e * s - c; float rho = d.magnitude / Mathf.Max(Q.magnitude, 1e-4f);
            Color col = Color.black;
            if (rho < 1f)
            {
                float fr = rho * rings; int k = Mathf.Min((int)fr, rings - 1); fr -= k;
                float ringLen = Q.magnitude / rings, chord = e.magnitude * rho;
                bool dark = (1f - fr) * ringLen < lead
                    || (radials[k, j] && s * chord < lead)
                    || (radials[k, (j + 1) % wedges] && (1f - s) * chord < lead);
                if (!dark) col = glassCols[mats[k, j]];
            }
            px[y * S + x] = col;
        }
        tex.SetPixels(px);
        var path = $"{D}/Cookie_{System.Guid.NewGuid().ToString("N").Substring(0, 8)}.png";
        System.IO.File.WriteAllBytes(path, tex.EncodeToPNG()); AssetDatabase.ImportAsset(path);
        var ti = (TextureImporter)AssetImporter.GetAtPath(path); ti.wrapMode = TextureWrapMode.Clamp; ti.mipmapEnabled = false; ti.SaveAndReimport();

        var lg = new GameObject("Window Sun Projector"); lg.transform.SetParent(root);
        lg.transform.SetPositionAndRotation(L, Quaternion.LookRotation(fwd, up));
        var l = lg.AddComponent<Light>(); l.type = LightType.Spot; projectors.Add(l);
        var hd = lg.AddComponent<HDAdditionalLightData>();       // add first: it re-initialises the Light's settings
        l.shape = LightShape.Pyramid; SetMember(hd, "aspectRatio", 1f);
        l.spotAngle = 2f * Mathf.Atan(tan) * Mathf.Rad2Deg; l.range = dist + 45f;
        l.cookie = AssetDatabase.LoadAssetAtPath<Texture2D>(path); l.shadows = LightShadows.None;
        // ~60,000 lux arriving at the window, 70 m away: candela = lux * d^2
        l.lightUnit = LightUnit.Candela; l.intensity = 60000f * dist * dist; l.useColorTemperature = true; l.colorTemperature = 5000f;
        hd.volumetricDimmer = burstWall ? 1.4f : 2.5f;             // visible coloured shafts without washing out the hall
    }
}
