using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.HighDefinition;

// Adds the N day/night time-lapse to the existing forest scene (without rebuilding it): night profile with stars, moonlit
// clouds and blue ground haze, fireflies around the clearing, and the toggle driving the existing sun + volume.
public static class ForestNightSetup
{
    const string ScenePath = "Assets/Scenes/KnightRealForest.unity";

    public static void RunBatch()
    {
        try
        {
            var scene = EditorSceneManager.OpenScene(ScenePath);
            foreach (var n in new[] { "Day Night Toggle (N)", "HDRP Volume Night", "Fireflies" })
                foreach (var g in scene.GetRootGameObjects().Where(g => g.name == n).ToArray()) Object.DestroyImmediate(g);

            var sun = RenderSettings.sun ? RenderSettings.sun : Object.FindObjectsByType<Light>(FindObjectsSortMode.None).First(l => l.type == LightType.Directional && l.name.ToLower().Contains("sun") || l.type == LightType.Directional);
            var day = Object.FindObjectsByType<Volume>(FindObjectsSortMode.None).Where(v => v.isGlobal).OrderByDescending(v => v.priority).First();
            var knight = Object.FindAnyObjectByType<KnightController>();
            Debug.Log($"[ForestNight] sun='{sun.name}' {sun.intensity} lux, day volume='{day.name}' (priority {day.priority})");

            var night = ScriptableObject.CreateInstance<VolumeProfile>();
            night.Add<VisualEnvironment>(true).skyType.Override((int)SkyType.PhysicallyBased);
            var pbs = night.Add<PhysicallyBasedSky>(true);
            var stars = AssetDatabase.LoadAssetAtPath<Cubemap>("Assets/Environment/Ruins/NightStars.cubemap");
            if (stars) { pbs.spaceEmissionTexture.Override(stars); pbs.spaceEmissionMultiplier.Override(1.8f); }
            var clouds = night.Add<VolumetricClouds>(true); clouds.enable.Override(true); clouds.cloudPreset = VolumetricClouds.CloudPresets.Sparse;
            var fog = night.Add<Fog>(true); fog.enabled.Override(true); fog.enableVolumetricFog.Override(true);
            fog.meanFreePath.Override(60f); fog.baseHeight.Override(0f); fog.maximumHeight.Override(30f);
            fog.anisotropy.Override(0.8f); fog.albedo.Override(new Color(0.72f, 0.82f, 1f));
            var ex = night.Add<Exposure>(true); ex.mode.Override(ExposureMode.Automatic); ex.compensation.Override(-0.5f); ex.limitMin.Override(-4f); ex.limitMax.Override(16f);
            var ssr = night.Add<ScreenSpaceReflection>(true); ssr.enabled.Override(true); ssr.tracing.Override(RayCastingMode.RayTracing);
            var gi = night.Add<GlobalIllumination>(true); gi.enable.Override(true); gi.tracing.Override(RayCastingMode.RayTracing);
            night.Add<ScreenSpaceAmbientOcclusion>(true).rayTracing.Override(true);
            night.Add<RayTracingSettings>(true);
            night.Add<Tonemapping>(true).mode.Override(TonemappingMode.ACES);
            var ca = night.Add<ColorAdjustments>(true); ca.saturation.Override(-10f); ca.contrast.Override(12f); ca.colorFilter.Override(new Color(0.78f, 0.87f, 1f));
            var bl = night.Add<Bloom>(true); bl.intensity.Override(0.35f); bl.scatter.Override(0.75f);
            night.Add<ContactShadows>(true).enable.Override(true);
            AssetDatabase.DeleteAsset("Assets/Settings/HDRP_ForestNight_Volume.asset"); AssetDatabase.CreateAsset(night, "Assets/Settings/HDRP_ForestNight_Volume.asset");
            foreach (var vc in night.components) AssetDatabase.AddObjectToAsset(vc, night);
            var nvol = new GameObject("HDRP Volume Night").AddComponent<Volume>(); nvol.isGlobal = true; nvol.sharedProfile = night;
            nvol.priority = day.priority + 1f; nvol.weight = 0f;

            // fireflies drifting through the undergrowth around the knight's clearing
            var ff = new GameObject("Fireflies").AddComponent<ParticleSystem>(); ff.Stop();
            var fm = ff.main; fm.loop = true; fm.startLifetime = new ParticleSystem.MinMaxCurve(6f, 12f); fm.startSpeed = 0.15f;
            fm.startSize = new ParticleSystem.MinMaxCurve(0.035f, 0.07f); fm.maxParticles = 500; fm.prewarm = true;
            var sh = ff.shape; sh.shapeType = ParticleSystemShapeType.Box; sh.scale = new Vector3(60f, 3f, 60f);
            ff.transform.position = (knight ? knight.transform.position : Vector3.zero) + Vector3.up * 1.6f;
            var em = ff.emission; em.rateOverTime = 30f;
            var nz = ff.noise; nz.enabled = true; nz.strength = 0.6f; nz.frequency = 0.25f;
            var sz = ff.sizeOverLifetime; sz.enabled = true;
            sz.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0, 0), new Keyframe(0.2f, 1), new Keyframe(0.5f, 0.3f), new Keyframe(0.7f, 1), new Keyframe(1, 0)));
            var fr = ff.GetComponent<ParticleSystemRenderer>(); fr.sharedMaterial = AssetDatabase.LoadAssetAtPath<Material>("Assets/Environment/Ruins/Ruins_Firefly.mat");
            fr.shadowCastingMode = ShadowCastingMode.Off;
            ff.Play();

            var hd = sun.GetComponent<HDAdditionalLightData>();
            var dnt = new GameObject("Day Night Toggle (N)").AddComponent<DayNightToggle>();
            dnt.skyLight = sun; dnt.dayVolume = day; dnt.nightVolume = nvol; dnt.fireflies = ff; dnt.startAtNight = false;
            dnt.sunTravelDir = sun.transform.forward; dnt.sunLux = sun.intensity; dnt.sunKelvin = sun.useColorTemperature ? sun.colorTemperature : 5500f;
            sun.useColorTemperature = true;
            var sky = -sun.transform.forward; var moonAz = Quaternion.Euler(0, 150f, 0) * new Vector3(sky.x, 0, sky.z).normalized;
            dnt.moonTravelDir = -(moonAz * Mathf.Cos(38f * Mathf.Deg2Rad) + Vector3.up * Mathf.Sin(38f * Mathf.Deg2Rad));   // moon high on the other side of the sky
            dnt.moonLux = 3f; dnt.moonKelvin = 9000f; dnt.horizonElevation = -1f; dnt.seconds = 10f; dnt.nightShaftBoost = 2.5f;
            if (hd) { dnt.sunDiscDeg = Mathf.Max(hd.angularDiameter, 0.5f); dnt.moonDiscDeg = 1.3f; dnt.sunHalo = Mathf.Max(hd.flareSize, 0.5f); dnt.sunHaloTint = hd.flareTint; dnt.moonHalo = 0.3f; }

            EditorSceneManager.SaveScene(scene); AssetDatabase.SaveAssets();
            Debug.Log("[ForestNight] added"); EditorApplication.Exit(0);
        }
        catch (System.Exception e) { Debug.LogError("[ForestNight] " + e); EditorApplication.Exit(1); }
    }
}
