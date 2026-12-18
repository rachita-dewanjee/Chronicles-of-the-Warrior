using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.HighDefinition;

// Renders a scene's main camera to a PNG from batch mode (for checking lighting without opening the editor) and logs diagnostics.
public static class SceneSnapshot
{
    public static void Church() => Shot("Assets/Scenes/KnightChurch.unity", new Vector3(0, 2.2f, 1.5f), new Vector3(8, 0, 0), "Logs/church_shot.png");

    public static void ChurchNight() => Shot("Assets/Scenes/KnightChurch.unity", new Vector3(0, 2.2f, 1.5f), new Vector3(8, 0, 0), "Logs/church_night.png", true);
    public static void RuinsWindow() => Shot("Assets/Scenes/KnightRuinedTemple.unity", new Vector3(6f, 3f, 14f), new Vector3(-30, 90, 0), "Logs/ruins_window.png");
    public static void SunsetDay() => Shot("Assets/Scenes/KnightSunsetShore.unity", new Vector3(0, 2.2f, 15f), new Vector3(-2, 0, 0), "Logs/sunset_day.png");
    public static void SunsetNight() => Shot("Assets/Scenes/KnightSunsetShore.unity", new Vector3(0, 2.2f, 15f), new Vector3(-6, 10, 0), "Logs/sunset_night.png", true);
    public static void ForestNight()
    {
        EditorSceneManager.OpenScene("Assets/Scenes/KnightRealForest.unity");
        var k = Object.FindAnyObjectByType<KnightController>().transform;
        Shot("Assets/Scenes/KnightRealForest.unity", k.position - k.forward * 4f + Vector3.up * 2.2f, new Vector3(-8, k.eulerAngles.y, 0), "Logs/forest_night.png", true);
    }
    public static void Samurai() => Shot("Assets/Scenes/SamuraiPreview.unity", new Vector3(0.3f, 1.25f, -2.6f), new Vector3(4, -6, 0), "Logs/samurai_shot.png");
    public static void SamuraiBack() => Shot("Assets/Scenes/SamuraiPreview.unity", new Vector3(-1.1f, 1.65f, 1.3f), new Vector3(8, 140, 0), "Logs/samurai_back.png");
    public static void SamuraiSide() => Shot("Assets/Scenes/SamuraiPreview.unity", new Vector3(-1.9f, 1.55f, 0.2f), new Vector3(6, 95, 0), "Logs/samurai_side.png");
    public static void SunsetSamurai()
    {
        EditorSceneManager.OpenScene("Assets/Scenes/KnightSunsetShore.unity");
        var f = Object.FindAnyObjectByType<CharacterForm>(); var t = f.transform;
        var start = typeof(CharacterForm).GetMethod("Start", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance); start.Invoke(f, null);
        var ka = t.GetComponent<Animator>(); ka.Rebind(); ka.Update(0f);
        f.SetSamurai(true);
        typeof(CharacterForm).GetMethod("LateUpdate", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance).Invoke(f, null);
        var sa = GameObject.Find("Samurai Form").GetComponent<Animator>();
        Debug.Log($"[Shot] knight root {t.position} scale {t.lossyScale} hips {ka.GetBoneTransform(HumanBodyBones.Hips).position} head {ka.GetBoneTransform(HumanBodyBones.Head).position}");
        Debug.Log($"[Shot] samurai root {sa.transform.position} rot {sa.transform.rotation.eulerAngles} scale {sa.transform.lossyScale} hips {sa.GetBoneTransform(HumanBodyBones.Hips).position} head {sa.GetBoneTransform(HumanBodyBones.Head).position}");
        keepOpen = true;
        Shot(null, t.position + new Vector3(3.2f, 1.6f, -3.6f), Quaternion.LookRotation(t.position + Vector3.up * 1.1f - (t.position + new Vector3(3.2f, 1.6f, -3.6f))).eulerAngles, "Logs/sunset_samurai.png");
    }
    static bool keepOpen;
    public static void SamuraiFace() => Shot("Assets/Scenes/SamuraiPreview.unity", new Vector3(0.35f, 1.55f, -0.9f), new Vector3(8, -18, 0), "Logs/samurai_face.png");
    public static void Ruins() => Shot("Assets/Scenes/KnightRuinedTemple.unity", new Vector3(0, 2.4f, 2f), new Vector3(6, 0, 0), "Logs/ruins_shot.png");

    static void Shot(string scene, Vector3 camPos, Vector3 camEuler, string outPng, bool night = false)
    {
        try
        {
            if (scene != null) EditorSceneManager.OpenScene(scene);
            Debug.Log($"[Shot] RT supported by GPU: {SystemInfo.supportsRayTracing}, device {SystemInfo.graphicsDeviceType}, pipeline {GraphicsSettings.currentRenderPipeline?.name}");
            foreach (var l in Object.FindObjectsByType<Light>(FindObjectsSortMode.None))
            {
                var hd = l.GetComponent<HDAdditionalLightData>();
                Debug.Log($"[Shot] light '{l.name}' type={l.type} shape={l.shape} unit={l.lightUnit} int={l.intensity} range={l.range} angle={l.spotAngle:0.0} cookie={(l.cookie ? l.cookie.name : "-")} enabled={l.enabled} rtShadow={(hd ? hd.useRayTracedShadows : false)}");
            }
            if (night) { var dn = Object.FindAnyObjectByType<DayNightToggle>(); dn.startAtNight = true; typeof(DayNightToggle).GetMethod("Start", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance).Invoke(dn, null); }
            var menpo = GameObject.Find("Menpo");
            if (menpo)
            {
                var an = menpo.GetComponentInParent<Animator>(); var hd2 = an ? an.GetBoneTransform(HumanBodyBones.Head) : null;
                var mr = menpo.GetComponent<MeshRenderer>();
                Debug.Log($"[Shot] menpo active={menpo.activeInHierarchy} renderer={mr && mr.enabled} mat={(mr ? mr.sharedMaterial?.shader.name : "-")} bounds={mr?.bounds} head={hd2?.position} rootFwd={an?.transform.forward} headFwd={hd2?.forward}");
            }
            var wolf = GameObject.Find("Companion Wolf");
            if (wolf) foreach (var r in wolf.GetComponentsInChildren<Renderer>()) Debug.Log($"[Shot] wolf renderer {r.name}: " + string.Join(", ", r.sharedMaterials.Select(m => m ? $"{m.name} ({AssetDatabase.GetAssetPath(m)}) {m.shader.name}" : "null")));
            var cam = Camera.main; cam.transform.SetPositionAndRotation(camPos, Quaternion.Euler(camEuler));
            var tpc = cam.GetComponent<ThirdPersonCamera>(); if (tpc) tpc.enabled = false;
            var rt = new RenderTexture(1280, 720, 24, RenderTextureFormat.ARGB32); cam.targetTexture = rt;
            for (int i = 0; i < 60; i++) cam.Render();          // let auto-exposure, volumetrics and RT accumulation settle
            var hc = HDCamera.GetOrCreate(cam); var fs = hc.frameSettings;
            var fog = hc.volumeStack.GetComponent<Fog>();
            Debug.Log($"[Shot] volumes in scene: {Object.FindObjectsByType<Volume>(FindObjectsSortMode.None).Length}, camera volume mask={cam.GetComponent<HDAdditionalCameraData>().volumeLayerMask.value}, exposure={hc.volumeStack.GetComponent<Exposure>().mode.value}");
            Debug.Log($"[Shot] frame: fog={fs.IsEnabled(FrameSettingsField.AtmosphericScattering)} volumetrics={fs.IsEnabled(FrameSettingsField.Volumetrics)} rt={fs.IsEnabled(FrameSettingsField.RayTracing)} ssShadows={fs.IsEnabled(FrameSettingsField.ScreenSpaceShadows)} ssr={fs.IsEnabled(FrameSettingsField.SSR)}");
            Debug.Log($"[Shot] fog stack: enabled={fog.enabled.value} volumetric={fog.enableVolumetricFog.value} mfp={fog.meanFreePath.value} maxH={fog.maximumHeight.value}");
            RenderTexture.active = rt; var tex = new Texture2D(1280, 720, TextureFormat.RGB24, false);
            tex.ReadPixels(new Rect(0, 0, 1280, 720), 0, 0); tex.Apply();
            System.IO.File.WriteAllBytes(outPng, tex.EncodeToPNG());
            Debug.Log("[Shot] saved " + outPng); EditorApplication.Exit(0);
        }
        catch (System.Exception e) { Debug.LogError("[Shot] " + e); EditorApplication.Exit(1); }
    }
}
