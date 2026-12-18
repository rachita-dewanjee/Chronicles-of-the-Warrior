using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.Rendering.HighDefinition;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.HighDefinition;
using UnityEngine.SceneManagement;

// "Show stopper": a ruined colonnaded hall. Fluted columns, arcades, tall arched windows with leaded glass (some panes broken,
// shards on the floor), a collapsed barrel vault, mossy rubble, ferns, a statue. Low sun streams through the windows and roof
// holes as volumetric god rays. Ray-traced GI / reflections (incl. on glass) / AO / shadows.
public static class RuinedTempleBuilder
{
    const string ScenePath = "Assets/Scenes/KnightRuinedTemple.unity", R = "Assets/Environment/Ruins";
    const float HalfW = 11f, Len = 48f, WallH = 18f, ColX = 6f, ColH = 11f, Bay = 6f;
    static System.Random rng = new System.Random(7);
    static float Rnd(float a, float b) => a + (float)rng.NextDouble() * (b - a);
    static Transform root;

    public static void RunBatch()
    {
        try
        {
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            root = new GameObject("Ruined Temple").transform;

            // ---------- materials ----------
            var wall = Stone("castle_wall_varriation", 3f); var block = Stone("large_sandstone_blocks_01", 2.5f); var floor = Stone("grassy_cobblestone", 3f);
            var grass = new Material(Shader.Find("HDRP/Lit")) { name = "Ruins_Grass" };
            grass.SetTexture("_BaseColorMap", AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/TerrainSampleAssets/Textures/Terrain/Grass_Moss_BaseColor.tif"));
            grass.SetTexture("_NormalMap", AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/TerrainSampleAssets/Textures/Terrain/Grass_Moss_Normal.tif"));
            grass.SetFloat("_UVBase", 5f); grass.SetFloat("_TexWorldScale", 1f / 4f); grass.SetFloat("_Smoothness", 0.25f); Save(grass);
            var glass = Glass("Ruins_Glass", new Color(0.78f, 0.84f, 0.8f, 0.16f), 0.97f);
            var grime = Glass("Ruins_GlassGrimy", new Color(0.55f, 0.6f, 0.48f, 0.42f), 0.86f);
            var amber = Glass("Ruins_GlassAmber", new Color(0.95f, 0.62f, 0.25f, 0.38f), 0.92f);
            var lead = new Material(Shader.Find("HDRP/Lit")) { name = "Ruins_Lead" };
            lead.SetColor("_BaseColor", new Color(0.12f, 0.12f, 0.12f)); lead.SetFloat("_Metallic", 0.9f); lead.SetFloat("_Smoothness", 0.45f); Save(lead);

            // ---------- floor, outside ground ----------
            Box("Floor", new Vector3(0, -0.5f, Len / 2f), new Vector3(HalfW * 2f + 2f, 1f, Len + 2f), floor);
            Box("Ground", new Vector3(0, -0.52f, Len / 2f), new Vector3(400f, 1f, 400f), grass);

            // ---------- columns + arcades ----------
            var broken = new HashSet<int> { 3, 9 };   // column indices that have collapsed
            int ci = 0;
            foreach (float side in new[] { -1f, 1f })
                for (float z = Bay; z < Len - 1f; z += Bay, ci++)
                {
                    var p = new Vector3(side * ColX, 0, z);
                    if (broken.Contains(ci))
                    {
                        float h = Rnd(3.5f, 6f); Column(p, h, block, true);
                        for (int d = 0; d < 3; d++)                                            // fallen drums
                        {
                            var dp = p + new Vector3(-side * Rnd(1.5f, 4f), 0.75f, Rnd(-2.5f, 2.5f));
                            var g = Drum(dp, 0.78f, Rnd(1.2f, 1.8f), block); g.transform.rotation = Quaternion.Euler(0, Rnd(0, 180), 90f);
                        }
                    }
                    else Column(p, ColH, block, false);
                    bool nextBroken = broken.Contains(ci + 1) || broken.Contains(ci);
                    if (z + Bay < Len - 1f && !nextBroken) Arch(new Vector3(side * ColX, ColH, z + Bay / 2f), Bay, block);
                }
            // entablature beams on the intact stretches
            Box("Entablature L", new Vector3(-ColX, ColH + 3.4f, 36f), new Vector3(1.6f, 1.1f, 13f), block);   // left broken at z=24
            Box("Entablature R", new Vector3(ColX, ColH + 3.4f, 33f), new Vector3(1.6f, 1.1f, 19f), block);    // right broken at z=18

            // ---------- side walls with tall arched windows ----------
            var wallMesh = ArchPanel(Bay, WallH, 2.8f, 5f, 13f, 1.2f, out var hole);
            AssetDatabase.CreateAsset(wallMesh, R + "/WallBay.asset");
            int wi = 0;
            foreach (float side in new[] { -1f, 1f })
                for (float z = Bay / 2f; z < Len; z += Bay, wi++)
                {
                    var bay = Mesh("Wall Bay", wallMesh, new Vector3(side * HalfW, 0, z), Quaternion.Euler(0, 90, 0), wall, true);
                    bool shattered = wi % 3 == 1;                               // every third window mostly blown out
                    Window(bay.transform, 2.8f, 5f, 13f, shattered ? 0.75f : 0.25f, wi % 4 == 2 ? amber : glass, grime, lead, side);
                }

            // ---------- end walls: entrance (z=0) and great window (z=Len) ----------
            var endMesh = ArchPanel(HalfW * 2f, WallH, 6f, 3.5f, 13f, 1.4f, out _); AssetDatabase.CreateAsset(endMesh, R + "/EndWall.asset");
            var frontMesh = ArchPanel(HalfW * 2f, WallH, 4.5f, 0f, 6f, 1.4f, out _); AssetDatabase.CreateAsset(frontMesh, R + "/FrontWall.asset");
            var endW = Mesh("Great Window Wall", endMesh, new Vector3(0, 0, Len), Quaternion.identity, wall, true);
            Window(endW.transform, 6f, 3.5f, 13f, 0.45f, glass, amber, lead, 1f);
            Mesh("Entrance Wall", frontMesh, new Vector3(0, 0, 0), Quaternion.identity, wall, true);
            var tymp = Tympanum(HalfW, 1.4f); AssetDatabase.CreateAsset(tymp, R + "/Tympanum.asset");
            Mesh("Tympanum Front", tymp, new Vector3(0, WallH, 0), Quaternion.identity, wall, false);
            Mesh("Tympanum Back", tymp, new Vector3(0, WallH, Len), Quaternion.identity, wall, false);

            // ---------- collapsed barrel vault ----------
            var vault = Vault(); AssetDatabase.CreateAsset(vault, R + "/Vault.asset");
            var vg = Mesh("Collapsed Vault", vault, new Vector3(0, WallH, 0), Quaternion.identity, wall, false);
            vg.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.TwoSided;

            // ---------- rubble, ferns, plants, statue ----------
            var rockMat = ModelMat("rock_moss_set_01", false); var fernMat = ModelMat("fern_02", true); var statueMat = ModelMat("gothic_statue", false);
            var rocks = Meshes("rock_moss_set_01");
            for (int i = 0; i < 26; i++)
            {
                var m = rocks[rng.Next(rocks.Length)];
                float x = Rnd(0, 1) < 0.5f ? Rnd(-HalfW + 0.8f, -ColX + 1f) : Rnd(ColX - 1f, HalfW - 0.8f);
                if (i > 18) x = Rnd(-3f, 3f);                                     // a few in the nave, under the roof collapse
                var g = Mesh("Rubble", m, new Vector3(x, 0, Rnd(4f, Len - 4f)), Quaternion.Euler(Rnd(-10, 10), Rnd(0, 360), Rnd(-10, 10)), rockMat, true);
                g.transform.localScale = Vector3.one * (i % 5 == 0 ? Rnd(0.5f, 0.75f) : Rnd(0.15f, 0.4f));   // mostly broken blocks, a few big chunks
            }
            var ferns = Meshes("fern_02");
            for (int i = 0; i < 70; i++)
            {
                float x = rng.NextDouble() < 0.5 ? Rnd(-HalfW + 0.7f, -HalfW + 2.5f) : Rnd(HalfW - 2.5f, HalfW - 0.7f);
                if (i % 4 == 0) x = (rng.NextDouble() < 0.5 ? -1f : 1f) * Rnd(ColX - 1.2f, ColX + 1.2f);   // around column bases
                var g = Mesh("Fern", ferns[rng.Next(ferns.Length)], new Vector3(x, 0, Rnd(2f, Len - 2f)), Quaternion.Euler(0, Rnd(0, 360), 0), fernMat, false);
                g.transform.localScale = Vector3.one * Rnd(0.7f, 1.4f);
            }
            foreach (var n in new[] { "Grass_A", "Grass_C", "Plant_A", "Plant_C", "Fern_A", "Fern_B" })
            {
                var pf = AssetDatabase.LoadAssetAtPath<GameObject>($"Assets/TerrainSampleAssets/Prefabs/{n}.prefab"); if (!pf) continue;
                for (int i = 0; i < 18; i++)
                {
                    var g = (GameObject)PrefabUtility.InstantiatePrefab(pf, scene); g.transform.SetParent(root);
                    g.transform.position = new Vector3(Rnd(-HalfW + 1f, HalfW - 1f), 0, Rnd(2f, Len - 2f));
                    g.transform.rotation = Quaternion.Euler(0, Rnd(0, 360), 0); g.transform.localScale = Vector3.one * Rnd(0.7f, 1.3f);
                }
            }
            Box("Plinth", new Vector3(0, 0.6f, Len - 5f), new Vector3(2.4f, 1.2f, 2.4f), block);
            var statue = Meshes("gothic_statue");
            var sg = new GameObject("Statue"); sg.transform.SetParent(root);
            foreach (var m in statue) { var c = Mesh("Statue Part", m, Vector3.zero, Quaternion.identity, statueMat, false); c.transform.SetParent(sg.transform, false); }
            var sb = statue.Aggregate(new Bounds(statue[0].bounds.center, Vector3.zero), (b, m) => { b.Encapsulate(m.bounds); return b; });
            float ss = 3.4f / Mathf.Max(sb.size.y, 0.01f); sg.transform.localScale = Vector3.one * ss;
            sg.transform.position = new Vector3(0, 1.2f - sb.min.y * ss, Len - 5f); sg.transform.rotation = Quaternion.Euler(0, 180, 0);

            // ---------- sun, sky, god rays, ray tracing ----------
            var sun = new GameObject("Sun").AddComponent<Light>(); sun.type = LightType.Directional; RenderSettings.sun = sun;
            sun.transform.rotation = Quaternion.LookRotation(new Vector3(-0.78f, -0.55f, -0.3f));   // low sun from the right, slanting toward the camera
            sun.lightUnit = LightUnit.Lux; sun.intensity = 100000f; sun.useColorTemperature = true; sun.colorTemperature = 4300f; sun.shadows = LightShadows.Soft;
            var hd = sun.gameObject.AddComponent<HDAdditionalLightData>(); hd.useRayTracedShadows = true;
            hd.SetShadowResolution(4096); hd.volumetricDimmer = 1f;

            var prof = ScriptableObject.CreateInstance<VolumeProfile>();
            prof.Add<VisualEnvironment>(true).skyType.Override((int)SkyType.PhysicallyBased);
            prof.Add<PhysicallyBasedSky>(true);
            var clouds = prof.Add<VolumetricClouds>(true); clouds.enable.Override(true); clouds.cloudPreset = VolumetricClouds.CloudPresets.Sparse;
            var fog = prof.Add<Fog>(true); fog.enabled.Override(true); fog.enableVolumetricFog.Override(true);
            fog.meanFreePath.Override(38f); fog.baseHeight.Override(0f); fog.maximumHeight.Override(45f);
            fog.anisotropy.Override(0.8f); fog.albedo.Override(new Color(1f, 0.93f, 0.82f));
            var ex = prof.Add<Exposure>(true); ex.mode.Override(ExposureMode.Automatic); ex.compensation.Override(0.6f);
            ex.limitMin.Override(5f); ex.limitMax.Override(14f);
            var ssr = prof.Add<ScreenSpaceReflection>(true); ssr.enabled.Override(true); ssr.enabledTransparent.Override(true); ssr.tracing.Override(RayCastingMode.RayTracing);
            var gi = prof.Add<GlobalIllumination>(true); gi.enable.Override(true); gi.tracing.Override(RayCastingMode.RayTracing);
            prof.Add<ScreenSpaceAmbientOcclusion>(true).rayTracing.Override(true);
            prof.Add<RayTracingSettings>(true);
            prof.Add<Tonemapping>(true).mode.Override(TonemappingMode.ACES);
            var ca = prof.Add<ColorAdjustments>(true); ca.saturation.Override(6f); ca.contrast.Override(10f); ca.colorFilter.Override(new Color(1f, 0.97f, 0.9f));
            prof.Add<Bloom>(true).intensity.Override(0.18f);
            prof.Add<ContactShadows>(true).enable.Override(true);
            AssetDatabase.DeleteAsset("Assets/Settings/HDRP_Ruins_Volume.asset"); AssetDatabase.CreateAsset(prof, "Assets/Settings/HDRP_Ruins_Volume.asset"); foreach (var vc in prof.components) AssetDatabase.AddObjectToAsset(vc, prof);   // save each effect inside the profile file
            var vol = new GameObject("HDRP Volume").AddComponent<Volume>(); vol.isGlobal = true; vol.sharedProfile = prof;

            // ---------- NIGHT look: starry sky, blue glowing haze, fireflies (N = cinematic time-lapse, see DayNightToggle) ----------
            var stars = new Cubemap(1024, TextureFormat.RGBA32, true);   // fine pixels: stars are pin-points, not blocks
            foreach (CubemapFace face in System.Enum.GetValues(typeof(CubemapFace)))
            {
                if (face == CubemapFace.Unknown) continue;
                var px = new Color[1024 * 1024]; for (int q = 0; q < px.Length; q++) px[q] = Color.black;
                for (int s = 0; s < 2600; s++)
                {
                    float b = 0.06f + Mathf.Pow(Rnd(0f, 1f), 9f) * 0.94f;           // mostly faint, a few bright
                    px[rng.Next(1024) * 1024 + rng.Next(1024)] = Color.Lerp(new Color(0.75f, 0.85f, 1f), new Color(1f, 0.9f, 0.75f), Rnd(0f, 1f)) * b;
                }
                stars.SetPixels(px, face);
            }
            stars.Apply(); AssetDatabase.DeleteAsset(R + "/NightStars.cubemap"); AssetDatabase.CreateAsset(stars, R + "/NightStars.cubemap");

            var night = ScriptableObject.CreateInstance<VolumeProfile>();
            night.Add<VisualEnvironment>(true).skyType.Override((int)SkyType.PhysicallyBased);
            var npbs = night.Add<PhysicallyBasedSky>(true);
            SetParam(npbs, "spaceEmissionTexture", stars); SetParam(npbs, "spaceEmissionMultiplier", 1.6f);
            var nclouds = night.Add<VolumetricClouds>(true); nclouds.enable.Override(true); nclouds.cloudPreset = VolumetricClouds.CloudPresets.Sparse;
            var nfog = night.Add<Fog>(true); nfog.enabled.Override(true); nfog.enableVolumetricFog.Override(true);
            nfog.meanFreePath.Override(20f); nfog.baseHeight.Override(0f); nfog.maximumHeight.Override(40f);
            nfog.anisotropy.Override(0.82f); nfog.albedo.Override(new Color(0.72f, 0.82f, 1f));
            var nex = night.Add<Exposure>(true); nex.mode.Override(ExposureMode.Automatic); nex.compensation.Override(-0.6f);
            nex.limitMin.Override(-4f); nex.limitMax.Override(14f);
            var nssr = night.Add<ScreenSpaceReflection>(true); nssr.enabled.Override(true); nssr.enabledTransparent.Override(true); nssr.tracing.Override(RayCastingMode.RayTracing);
            var ngi = night.Add<GlobalIllumination>(true); ngi.enable.Override(true); ngi.tracing.Override(RayCastingMode.RayTracing);
            night.Add<ScreenSpaceAmbientOcclusion>(true).rayTracing.Override(true);
            night.Add<RayTracingSettings>(true);
            night.Add<Tonemapping>(true).mode.Override(TonemappingMode.ACES);
            var nca = night.Add<ColorAdjustments>(true); nca.saturation.Override(-8f); nca.contrast.Override(14f); nca.colorFilter.Override(new Color(0.78f, 0.87f, 1f));
            var nb = night.Add<Bloom>(true); nb.intensity.Override(0.4f); nb.scatter.Override(0.8f);
            night.Add<ContactShadows>(true).enable.Override(true);
            AssetDatabase.DeleteAsset("Assets/Settings/HDRP_RuinsNight_Volume.asset"); AssetDatabase.CreateAsset(night, "Assets/Settings/HDRP_RuinsNight_Volume.asset");
            foreach (var vc in night.components) AssetDatabase.AddObjectToAsset(vc, night);
            var nvol = new GameObject("HDRP Volume Night").AddComponent<Volume>(); nvol.isGlobal = true; nvol.sharedProfile = night; nvol.priority = 1f;

            var ff = new GameObject("Fireflies").AddComponent<ParticleSystem>(); ff.Stop();
            var fm = ff.main; fm.loop = true; fm.startLifetime = new ParticleSystem.MinMaxCurve(6f, 12f); fm.startSpeed = 0.15f; fm.startSize = new ParticleSystem.MinMaxCurve(0.03f, 0.06f); fm.maxParticles = 300; fm.prewarm = true;
            var fsh = ff.shape; fsh.shapeType = ParticleSystemShapeType.Box; fsh.scale = new Vector3(HalfW * 2f - 2f, 3f, Len - 4f);
            ff.transform.position = new Vector3(0, 1.8f, Len / 2f);
            var fe = ff.emission; fe.rateOverTime = 14f;
            var fnz = ff.noise; fnz.enabled = true; fnz.strength = 0.6f; fnz.frequency = 0.25f;
            var fsz = ff.sizeOverLifetime; fsz.enabled = true;
            fsz.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0, 0), new Keyframe(0.2f, 1), new Keyframe(0.5f, 0.3f), new Keyframe(0.7f, 1), new Keyframe(1, 0)));
            var fmat = new Material(Shader.Find("HDRP/Unlit")) { name = "Ruins_Firefly" };
            fmat.SetFloat("_SurfaceType", 1f); fmat.SetFloat("_BlendMode", 1f); fmat.SetColor("_UnlitColor", Color.black);
            fmat.SetTexture("_EmissiveColorMap", AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/Settings/SoftDot.png"));
            fmat.SetColor("_EmissiveColor", new Color(1f, 0.85f, 0.35f) * 3f); fmat.SetFloat("_EmissiveExposureWeight", 0f); fmat.SetFloat("_UseEmissiveIntensity", 0f);
            Save(fmat);
            var ffr = ff.GetComponent<ParticleSystemRenderer>(); ffr.sharedMaterial = fmat; ffr.shadowCastingMode = ShadowCastingMode.Off;
            ff.Play();

            var dnt = new GameObject("Day Night Toggle (N)").AddComponent<DayNightToggle>();
            dnt.skyLight = sun; dnt.dayVolume = vol; dnt.nightVolume = nvol; dnt.fireflies = ff; dnt.startAtNight = true;
            dnt.sunTravelDir = sun.transform.forward; dnt.sunLux = sun.intensity; dnt.sunKelvin = sun.colorTemperature;
            // saved state = night, so the scene also opens at night in the editor
            sun.transform.rotation = Quaternion.LookRotation(dnt.moonTravelDir); sun.intensity = dnt.moonLux; sun.colorTemperature = dnt.moonKelvin;
            vol.weight = 0f; nvol.weight = 1f;

            // floating dust motes: only visible where the beams catch them
            var dust = new GameObject("Dust Motes").AddComponent<ParticleSystem>(); dust.Stop();
            var dm = dust.main; dm.loop = true; dm.startLifetime = 14f; dm.startSpeed = 0.05f; dm.startSize = new ParticleSystem.MinMaxCurve(0.012f, 0.03f); dm.maxParticles = 9000; dm.prewarm = true;
            var dsh = dust.shape; dsh.shapeType = ParticleSystemShapeType.Box; dsh.scale = new Vector3(HalfW * 2f, 14f, Len);
            dust.transform.position = new Vector3(0, 7f, Len / 2f);
            var de = dust.emission; de.rateOverTime = 600f;
            var dn = dust.noise; dn.enabled = true; dn.strength = 0.08f; dn.frequency = 0.2f;
            var dmat = new Material(Shader.Find("HDRP/Lit")) { name = "Ruins_Dust" };
            dmat.SetFloat("_SurfaceType", 1f); dmat.SetFloat("_BlendMode", 0f); dmat.SetFloat("_EnableBlendModePreserveSpecularLighting", 0f);
            dmat.SetColor("_BaseColor", new Color(1f, 0.95f, 0.85f, 0.8f)); dmat.SetFloat("_Smoothness", 0.2f);
            dmat.SetTexture("_BaseColorMap", AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/Settings/SoftDot.png")); Save(dmat);
            var dr = dust.GetComponent<ParticleSystemRenderer>(); dr.sharedMaterial = dmat; dr.shadowCastingMode = ShadowCastingMode.Off;
            dust.Play();

            // ---------- knight, camera, wolf, dummies ----------
            var spawn = new Vector3(0, 0, 5f);
            var knight = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Characters/ForgottenKnight/ForgottenKnight.prefab"), scene);
            knight.transform.SetPositionAndRotation(spawn, Quaternion.identity);
            var camGo = new GameObject("Main Camera") { tag = "MainCamera" };
            var cam = camGo.AddComponent<Camera>(); cam.nearClipPlane = 0.05f; cam.farClipPlane = 2000f; camGo.AddComponent<AudioListener>();
            var cd = camGo.AddComponent<HDAdditionalCameraData>(); cd.customRenderingSettings = true;
            foreach (var f in new[] { FrameSettingsField.VolumetricClouds, FrameSettingsField.TransparentSSR, FrameSettingsField.Volumetrics })
            { cd.renderingPathCustomFrameSettingsOverrideMask.mask[(uint)f] = true; cd.renderingPathCustomFrameSettings.SetEnabled(f, true); }
            var tpc = camGo.AddComponent<ThirdPersonCamera>(); tpc.target = knight.transform; tpc.input = knight.GetComponent<KnightInput>();
            knight.GetComponent<KnightController>().cam = tpc;
            var forest = EditorSceneManager.OpenScene("Assets/Scenes/KnightRealForest.unity", OpenSceneMode.Additive);
            var wolfSrc = forest.GetRootGameObjects().FirstOrDefault(g => g.name == "Companion Wolf");
            if (wolfSrc)
            {
                var w = Object.Instantiate(wolfSrc); w.name = "Companion Wolf"; SceneManager.MoveGameObjectToScene(w, scene);
                w.transform.position = spawn + new Vector3(1.4f, 0, 0.5f); var wf = w.GetComponent<WolfFollow>(); if (wf) wf.target = knight.transform;
            }
            EditorSceneManager.CloseScene(forest, true);
            for (int i = 0; i < 3; i++)
            {
                var d = GameObject.CreatePrimitive(PrimitiveType.Capsule); d.name = "Training Dummy " + (i + 1);
                d.transform.position = new Vector3(-2.5f + i * 2.5f, 1f, 13f); d.GetComponent<Renderer>().sharedMaterial = block; d.AddComponent<TrainingDummy>();
            }

            // stone hall acoustics (Steam Audio / Unity reverb)
            var rz = new GameObject("Hall Reverb").AddComponent<AudioReverbZone>(); rz.transform.position = new Vector3(0, 5, Len / 2f);
            rz.reverbPreset = AudioReverbPreset.StoneCorridor; rz.minDistance = 20f; rz.maxDistance = 40f;

            EditorSceneManager.SaveScene(scene, ScenePath);
            var list = EditorBuildSettings.scenes.ToList(); if (!list.Any(s => s.path == ScenePath)) list.Add(new EditorBuildSettingsScene(ScenePath, true));
            EditorBuildSettings.scenes = list.ToArray(); AssetDatabase.SaveAssets();
            Debug.Log($"[Ruins] built. rocks={rocks.Length} ferns={ferns.Length} statueParts={statue.Length} statueBounds={sb.size}"); EditorApplication.Exit(0);
        }
        catch (System.Exception e) { Debug.LogError("[Ruins] " + e); EditorApplication.Exit(1); }
    }

    static void SetParam(VolumeComponent c, string field, object v)
    {
        try
        {
            var p = c.GetType().GetField(field)?.GetValue(c) as VolumeParameter;
            if (p == null) { Debug.LogWarning("[Ruins] no field " + field); return; }
            p.overrideState = true; p.GetType().GetProperty("value").SetValue(p, v);
        }
        catch (System.Exception e) { Debug.LogWarning($"[Ruins] {field}: {e.Message}"); }
    }

    // ================= materials =================
    static void Save(Material m)
    {
        HDShaderUtils.ResetMaterialKeywords(m);
        var p = $"{R}/{m.name}.mat"; AssetDatabase.DeleteAsset(p); AssetDatabase.CreateAsset(m, p);
    }

    static Texture2D Tex(string path, bool normal = false, bool linear = false)
    {
        var ti = (TextureImporter)AssetImporter.GetAtPath(path);
        bool dirty = false;
        if (normal && ti.textureType != TextureImporterType.NormalMap) { ti.textureType = TextureImporterType.NormalMap; dirty = true; }
        if (linear && ti.sRGBTexture) { ti.sRGBTexture = false; dirty = true; }
        if (!ti.isReadable) { ti.isReadable = true; dirty = true; }
        if (dirty) ti.SaveAndReimport();
        return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
    }

    // HDRP mask map: R metallic, G AO, B detail, A smoothness
    static Texture2D Mask(string outPath, Texture2D ao, Texture2D rough, Texture2D metal, int aoCh, int roughCh, int metalCh)
    {
        int w = rough.width, h = rough.height; var o = new Texture2D(w, h, TextureFormat.RGBA32, false, true);
        var rp = rough.GetPixels(); var ap = ao ? ao.GetPixels() : null; var mp = metal ? metal.GetPixels() : null;
        var px = new Color[rp.Length];
        for (int i = 0; i < px.Length; i++)
            px[i] = new Color(mp != null ? mp[i][metalCh] : 0f, ap != null ? ap[i][aoCh] : 1f, 0f, 1f - Mathf.Clamp01(rp[i][roughCh]));
        o.SetPixels(px); System.IO.File.WriteAllBytes(outPath, o.EncodeToPNG()); AssetDatabase.ImportAsset(outPath);
        var ti = (TextureImporter)AssetImporter.GetAtPath(outPath); ti.sRGBTexture = false; ti.SaveAndReimport();
        return AssetDatabase.LoadAssetAtPath<Texture2D>(outPath);
    }

    static Material Stone(string id, float worldSize)
    {
        string d = $"{R}/Textures/{id}/{id}";
        var arm = Tex(d + "_arm_2k.jpg", false, true);
        var m = new Material(Shader.Find("HDRP/Lit")) { name = "Ruins_" + id };
        m.SetTexture("_BaseColorMap", Tex(d + "_diff_2k.jpg"));
        m.SetTexture("_NormalMap", Tex(d + "_nor_gl_2k.jpg", true)); m.SetFloat("_NormalScale", 1.2f);
        m.SetTexture("_MaskMap", Mask(d + "_mask.png", arm, arm, arm, 0, 1, 2));
        m.SetFloat("_UVBase", 5f); m.SetFloat("_TexWorldScale", 1f / worldSize);                // triplanar: no UVs needed on procedural meshes
        m.SetFloat("_SmoothnessRemapMax", 0.6f);
        Save(m); return m;
    }

    static Material ModelMat(string id, bool cutout)
    {
        string d = $"{R}/Models/{id}/textures/{id}";
        var diff = Tex(d + "_diff_2k.jpg");
        var roughPath = System.IO.File.Exists(d + "_rough_2k.jpg") ? d + "_rough_2k.jpg" : d + "_rough_2k.exr";
        var m = new Material(Shader.Find("HDRP/Lit")) { name = "Ruins_" + id };
        if (cutout)
        {
            // combine diffuse + alpha into one texture for alpha clipping
            var a = Tex(d + "_alpha_2k.png"); var dp = diff.GetPixels(); var ap = a.GetPixels();
            if (dp.Length == ap.Length)
            {
                for (int i = 0; i < dp.Length; i++) dp[i].a = ap[i].r;
                var t = new Texture2D(diff.width, diff.height, TextureFormat.RGBA32, true); t.SetPixels(dp);
                System.IO.File.WriteAllBytes(d + "_diffalpha.png", t.EncodeToPNG()); AssetDatabase.ImportAsset(d + "_diffalpha.png");
                diff = AssetDatabase.LoadAssetAtPath<Texture2D>(d + "_diffalpha.png");
            }
            m.SetFloat("_AlphaCutoffEnable", 1f); m.SetFloat("_AlphaCutoff", 0.45f); m.SetFloat("_DoubleSidedEnable", 1f);
        }
        m.SetTexture("_BaseColorMap", diff);
        m.SetTexture("_NormalMap", Tex(d + "_nor_gl_2k.exr", true));
        m.SetTexture("_MaskMap", Mask(d + "_mask.png", null, Tex(roughPath, false, true), null, 0, 0, 0));
        Save(m); return m;
    }

    static Material Glass(string name, Color c, float smooth)
    {
        var m = new Material(Shader.Find("HDRP/Lit")) { name = name };
        m.SetFloat("_SurfaceType", 1f); m.SetFloat("_BlendMode", 0f); m.SetFloat("_DoubleSidedEnable", 1f);
        m.SetColor("_BaseColor", c); m.SetFloat("_Smoothness", smooth); m.SetFloat("_Metallic", 0f);
        m.SetFloat("_EnableBlendModePreserveSpecularLighting", 1f); m.SetFloat("_ReceivesSSRTransparent", 1f);
        Save(m); return m;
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
        if (collide) g.AddComponent<MeshCollider>().sharedMesh = mesh;
        return g;
    }

    static Mesh[] Meshes(string id)
    {
        var path = $"{R}/Models/{id}/{id}_2k.fbx";
        var mi = (ModelImporter)AssetImporter.GetAtPath(path);
        if (mi.materialImportMode != ModelImporterMaterialImportMode.None) { mi.materialImportMode = ModelImporterMaterialImportMode.None; mi.SaveAndReimport(); }
        var ms = AssetDatabase.LoadAllAssetsAtPath(path).OfType<Mesh>().ToArray();
        if (ms.Length > 0 && ms.Max(m => m.bounds.size.magnitude) < 0.2f) { mi.globalScale = 100f; mi.SaveAndReimport(); ms = AssetDatabase.LoadAllAssetsAtPath(path).OfType<Mesh>().ToArray(); }   // Poly Haven FBX come in at 1/100
        Debug.Log($"[Ruins] {id} mesh sizes: " + string.Join(" ", ms.Select(m => m.bounds.size.ToString("0.00"))));
        return ms;
    }

    // Lathe a profile (radius, height) around Y; 'flutes' cut concave grooves into rows marked as shaft.
    static Mesh Lathe(List<Vector3> prof, int seg, int flutes)
    {
        var v = new List<Vector3>(); var t = new List<int>();
        for (int i = 0; i < prof.Count; i++)
            for (int s = 0; s <= seg; s++)
            {
                float a = s / (float)seg * Mathf.PI * 2f, r = prof[i].x;
                if (prof[i].z > 0.5f && flutes > 0) r *= 1f - 0.045f * Mathf.Pow(Mathf.Abs(Mathf.Cos(a * flutes / 2f)), 0.6f);
                v.Add(new Vector3(Mathf.Cos(a) * r, prof[i].y, Mathf.Sin(a) * r));
            }
        for (int i = 0; i < prof.Count - 1; i++)
            for (int s = 0; s < seg; s++)
            {
                int a = i * (seg + 1) + s, b = a + seg + 1;
                t.AddRange(new[] { a, b, a + 1, a + 1, b, b + 1 });
            }
        var m = new Mesh { indexFormat = UnityEngine.Rendering.IndexFormat.UInt32 }; m.SetVertices(v); m.SetTriangles(t, 0);
        m.RecalculateNormals(); m.RecalculateBounds(); return m;
    }

    static readonly Dictionary<string, Mesh> cache = new();
    static void Column(Vector3 p, float h, Material m, bool brokenTop)
    {
        string key = $"col_{h:0.0}_{brokenTop}";
        if (!cache.TryGetValue(key, out var mesh))
        {
            var pr = new List<Vector3> { new(0f, 0f), new(1.3f, 0f), new(1.3f, 0.35f), new(1.08f, 0.45f), new(1.12f, 0.6f), new(0.92f, 0.75f) };
            float top = brokenTop ? h : h - 1.2f;
            for (int i = 0; i <= 12; i++) { float u = i / 12f; pr.Add(new Vector3(Mathf.Lerp(0.85f, 0.74f, u * (top / (ColH - 1.2f))), Mathf.Lerp(0.8f, top, u), 1f)); }
            if (brokenTop) { pr.Add(new Vector3(0.5f, h + 0.25f)); pr.Add(new Vector3(0.15f, h + 0.1f)); pr.Add(new Vector3(0f, h - 0.05f)); }
            else { pr.Add(new(0.8f, h - 1.05f)); pr.Add(new(0.95f, h - 0.75f)); pr.Add(new(1.2f, h - 0.35f)); pr.Add(new(1.4f, h - 0.32f)); pr.Add(new(1.4f, h)); pr.Add(new(0f, h)); }
            mesh = Lathe(pr, 64, 20); mesh.name = key; AssetDatabase.CreateAsset(mesh, $"{R}/{key}.asset"); cache[key] = mesh;
        }
        var g = Mesh(brokenTop ? "Broken Column" : "Column", mesh, p, Quaternion.Euler(0, Rnd(0, 360), 0), m, false);
        var cc = g.AddComponent<CapsuleCollider>(); cc.radius = 1f; cc.height = h; cc.center = new Vector3(0, h / 2f, 0);
    }

    static GameObject Drum(Vector3 p, float r, float len, Material m)
    {
        string key = $"drum_{len:0.0}";
        if (!cache.TryGetValue(key, out var mesh))
        {
            var pr = new List<Vector3> { new(0, -len / 2), new(r * 0.97f, -len / 2), new(r, -len / 2 + 0.05f, 1), new(r, len / 2 - 0.05f, 1), new(r * 0.97f, len / 2), new(0, len / 2) };
            mesh = Lathe(pr, 48, 20); mesh.name = key; AssetDatabase.CreateAsset(mesh, $"{R}/{key}.asset"); cache[key] = mesh;
        }
        var g = Mesh("Fallen Drum", mesh, p, Quaternion.identity, m, false);
        var cc = g.AddComponent<CapsuleCollider>(); cc.radius = r; cc.height = len; return g;
    }

    // Semicircular arch (half annulus, extruded) between two columns, plus spandrel fill to a flat top
    static void Arch(Vector3 c, float span, Material m)
    {
        if (!cache.TryGetValue("arch", out var mesh))
        {
            float ri = span / 2f - 0.95f, ro = span / 2f - 0.15f, top = ro + 1.2f, th = 1.3f; int n = 24;
            var v = new List<Vector3>(); var t = new List<int>();
            void Quad(Vector3 a, Vector3 b, Vector3 cc, Vector3 d) { int i = v.Count; v.AddRange(new[] { a, b, cc, d }); t.AddRange(new[] { i, i + 1, i + 2, i, i + 2, i + 3 }); }
            for (int k = 0; k < n; k++)
            {
                float a0 = Mathf.PI * k / n, a1 = Mathf.PI * (k + 1) / n;
                Vector3 I(float a, float z) => new Vector3(z, Mathf.Sin(a) * ri, Mathf.Cos(a) * ri);
                // outer boundary is the rectangle top/sides projected radially (spandrel)
                Vector3 O(float a, float z) { var d = new Vector2(Mathf.Cos(a), Mathf.Sin(a)); float s = Mathf.Min(Mathf.Abs(span / 2f / Mathf.Max(Mathf.Abs(d.x), 1e-4f)), top / Mathf.Max(d.y, 1e-4f)); return new Vector3(z, d.y * s, d.x * s); }
                Quad(I(a0, th / 2), I(a1, th / 2), O(a1, th / 2), O(a0, th / 2));     // face +x
                Quad(O(a0, -th / 2), O(a1, -th / 2), I(a1, -th / 2), I(a0, -th / 2)); // face -x
                Quad(I(a1, th / 2), I(a0, th / 2), I(a0, -th / 2), I(a1, -th / 2));  // intrados
            }
            mesh = new Mesh(); mesh.SetVertices(v); mesh.SetTriangles(t, 0); mesh.RecalculateNormals(); mesh.RecalculateBounds();
            mesh.name = "Arch"; AssetDatabase.CreateAsset(mesh, R + "/Arch.asset"); cache["arch"] = mesh;
        }
        Mesh("Arcade Arch", mesh, c, Quaternion.identity, m, false);
    }

    // Wall panel (w x h, thickness th) centred on x, base at y=0, with a round-headed window hole.
    static Mesh ArchPanel(float w, float h, float holeW, float sill, float spring, float th, out Vector2[] hole)
    {
        int n = 96; float hw = holeW / 2f; var cen = new Vector2(0, (sill + spring + hw) / 2f);
        var hl = new List<Vector2>();
        // hole loop (counter-clockwise from bottom centre)
        float straight = spring - sill, perim = 2 * straight + Mathf.PI * hw + holeW;
        for (int i = 0; i < n; i++)
        {
            float s = i / (float)n * perim; Vector2 p;
            if (s < hw) p = new(s, sill);
            else if ((s -= hw) < straight) p = new(hw, sill + s);
            else if ((s -= straight) < Mathf.PI * hw) { float a = s / hw; p = new(Mathf.Cos(a) * hw, spring + Mathf.Sin(a) * hw); }
            else if ((s -= Mathf.PI * hw) < straight) p = new(-hw, spring - s);
            else { s -= straight; p = new(-hw + s, sill); }
            hl.Add(p);
        }
        hole = hl.ToArray();
        // outer points: ray from centre through hole point to the rectangle
        var ol = hl.Select(p =>
        {
            var d = (p - cen).normalized; float tx = d.x > 1e-4f ? (w / 2 - cen.x) / d.x : d.x < -1e-4f ? (-w / 2 - cen.x) / d.x : 1e9f;
            float ty = d.y > 1e-4f ? (h - cen.y) / d.y : d.y < -1e-4f ? (0 - cen.y) / d.y : 1e9f; return cen + d * Mathf.Min(tx, ty);
        }).ToList();
        // corners would be cut off: snap the outer point nearest each corner onto it
        foreach (var corner in new[] { new Vector2(-w / 2, 0), new Vector2(w / 2, 0), new Vector2(w / 2, h), new Vector2(-w / 2, h) })
        { int bi = 0; float bd = 1e9f; for (int i = 0; i < ol.Count; i++) { float dd = (ol[i] - corner).sqrMagnitude; if (dd < bd) { bd = dd; bi = i; } } ol[bi] = corner; }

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
        Ring(hl, ol, -th / 2, -th / 2, true); Ring(hl, ol, th / 2, th / 2, false);   // faces
        Ring(hl, hl, -th / 2, th / 2, false);                                        // window reveal
        Ring(ol, ol, -th / 2, th / 2, true);                                         // outer edge
        var m = new Mesh(); m.SetVertices(v); m.SetTriangles(t, 0); m.RecalculateNormals(); m.RecalculateBounds(); return m;
    }

    // Glazing inside a round-headed opening: lead grid of panes, some missing (broken), shards on the floor below.
    static void Window(Transform wallT, float holeW, float sill, float spring, float brokenFrac, Material g1, Material g2, Material leadM, float side)
    {
        float hw = holeW / 2f; int cols = holeW > 4f ? 6 : 3, rows = Mathf.RoundToInt((spring - sill) / 0.9f);
        float cw = holeW / cols, rh = (spring - sill) / rows; var parent = new GameObject("Window").transform; parent.SetParent(wallT, false);
        int missing = 0;
        for (int r = 0; r < rows; r++) for (int c = 0; c < cols; c++)
        {
            if (rng.NextDouble() < brokenFrac) { missing++; continue; }
            var q = GameObject.CreatePrimitive(PrimitiveType.Quad); Object.DestroyImmediate(q.GetComponent<Collider>());
            q.name = "Pane"; q.transform.SetParent(parent, false);
            q.transform.localPosition = new Vector3(-hw + cw * (c + 0.5f), sill + rh * (r + 0.5f), Rnd(-0.03f, 0.03f));
            q.transform.localScale = new Vector3(cw * 0.98f, rh * 0.98f, 1f); q.transform.localRotation = Quaternion.Euler(Rnd(-2, 2), Rnd(-3, 3), Rnd(-1, 1));
            var mr = q.GetComponent<MeshRenderer>(); mr.sharedMaterial = rng.NextDouble() < 0.3 ? g2 : g1; mr.shadowCastingMode = ShadowCastingMode.Off;
        }
        // arched head: wedges
        int wedges = cols * 2;
        for (int k = 0; k < wedges; k++)
        {
            if (rng.NextDouble() < brokenFrac) { missing++; continue; }
            float a0 = Mathf.PI * k / wedges, a1 = Mathf.PI * (k + 1) / wedges;
            var m = new Mesh { vertices = new[] { new Vector3(0, spring, 0), new Vector3(Mathf.Cos(a0) * hw, spring + Mathf.Sin(a0) * hw, 0), new Vector3(Mathf.Cos(a1) * hw, spring + Mathf.Sin(a1) * hw, 0) }, triangles = new[] { 0, 2, 1 } };
            m.RecalculateNormals();
            var go = new GameObject("Head Pane"); go.transform.SetParent(parent, false);
            go.AddComponent<MeshFilter>().sharedMesh = m; var mr = go.AddComponent<MeshRenderer>(); mr.sharedMaterial = g1; mr.shadowCastingMode = ShadowCastingMode.Off;
        }
        // lead cames (cast thin shadows into the beams)
        for (int c = 1; c < cols; c++) Bar(parent, new Vector3(-hw + cw * c, (sill + spring) / 2f, 0), new Vector3(0.05f, spring - sill, 0.06f), leadM);
        for (int r = 1; r < rows; r++) Bar(parent, new Vector3(0, sill + rh * r, 0), new Vector3(holeW, 0.05f, 0.06f), leadM);
        // shards on the floor inside the hall
        for (int i = 0; i < missing * 3; i++)
        {
            var s = GameObject.CreatePrimitive(PrimitiveType.Quad); Object.DestroyImmediate(s.GetComponent<Collider>()); s.name = "Glass Shard";
            s.transform.SetParent(root);
            var lp = new Vector3(Rnd(-hw - 1f, hw + 1f), 0.01f, Rnd(-0.8f, -3.5f) * side * 0f + Rnd(0.8f, 3.5f));
            s.transform.position = wallT.TransformPoint(new Vector3(lp.x, 0, 0)) + new Vector3(-side * lp.z, 0.015f, 0);
            s.transform.rotation = Quaternion.Euler(90 + Rnd(-8, 8), Rnd(0, 360), 0); s.transform.localScale = new Vector3(Rnd(0.06f, 0.25f), Rnd(0.05f, 0.18f), 1f);
            var mr = s.GetComponent<MeshRenderer>(); mr.sharedMaterial = g1; mr.shadowCastingMode = ShadowCastingMode.Off;
        }
    }

    static void Bar(Transform p, Vector3 lp, Vector3 s, Material m)
    {
        var b = GameObject.CreatePrimitive(PrimitiveType.Cube); Object.DestroyImmediate(b.GetComponent<Collider>()); b.name = "Lead";
        b.transform.SetParent(p, false); b.transform.localPosition = lp; b.transform.localScale = s; b.GetComponent<Renderer>().sharedMaterial = m;
    }

    // Half-disc gable that closes the vault at each end
    static Mesh Tympanum(float r, float th)
    {
        int n = 32; var v = new List<Vector3>(); var t = new List<int>();
        foreach (float z in new[] { -th / 2, th / 2 })
        {
            int c = v.Count; v.Add(new Vector3(0, 0, z));
            for (int i = 0; i <= n; i++) { float a = Mathf.PI * i / n; v.Add(new Vector3(Mathf.Cos(a) * (r + 0.6f), Mathf.Sin(a) * (r + 0.6f), z)); }
            for (int i = 0; i < n; i++) { if (z < 0) t.AddRange(new[] { c, c + i + 2, c + i + 1 }); else t.AddRange(new[] { c, c + i + 1, c + i + 2 }); }
        }
        var m = new Mesh(); m.SetVertices(v); m.SetTriangles(t, 0); m.RecalculateNormals(); m.RecalculateBounds(); return m;
    }

    // Barrel vault over the nave with collapsed sections (holes) for light shafts. Inner + outer skin.
    static Mesh Vault()
    {
        int na = 28, nz = 48; float rIn = HalfW, rOut = HalfW + 0.8f;
        var v = new List<Vector3>(); var t = new List<int>();
        bool Hole(int ia, int iz)
        {
            float a = ia / (float)na, z = iz / (float)nz * Len;
            float n = Mathf.PerlinNoise(z * 0.12f + 4f, a * 4f);
            bool collapse = z > 18f && z < 31f && a > 0.25f && a < 0.8f;    // big collapse mid-nave
            return collapse || n > 0.66f;
        }
        for (int iz = 0; iz < nz; iz++)
            for (int ia = 0; ia < na; ia++)
            {
                if (Hole(ia, iz)) continue;
                float a0 = Mathf.PI * ia / na, a1 = Mathf.PI * (ia + 1) / na, z0 = Len * iz / nz, z1 = Len * (iz + 1) / nz;
                foreach (var (r, flip) in new[] { (rIn, false), (rOut, true) })
                {
                    int i = v.Count;
                    v.Add(new Vector3(Mathf.Cos(a0) * r, Mathf.Sin(a0) * r, z0)); v.Add(new Vector3(Mathf.Cos(a1) * r, Mathf.Sin(a1) * r, z0));
                    v.Add(new Vector3(Mathf.Cos(a1) * r, Mathf.Sin(a1) * r, z1)); v.Add(new Vector3(Mathf.Cos(a0) * r, Mathf.Sin(a0) * r, z1));
                    if (!flip) t.AddRange(new[] { i, i + 2, i + 1, i, i + 3, i + 2 }); else t.AddRange(new[] { i, i + 1, i + 2, i, i + 2, i + 3 });
                }
            }
        var m = new Mesh { indexFormat = UnityEngine.Rendering.IndexFormat.UInt32 }; m.SetVertices(v); m.SetTriangles(t, 0); m.RecalculateNormals(); m.RecalculateBounds(); return m;
    }
}
