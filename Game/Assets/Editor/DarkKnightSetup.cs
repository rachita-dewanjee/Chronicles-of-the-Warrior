using System.Collections;
using System.Linq;
using UnityEditor;
using UnityEditor.Rendering.HighDefinition;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.HighDefinition;

// Spiked Dark Knight enemy (Pigcraft, CC BY): Humanoid import of the Blender-rigged mesh and an RT-tuned HDRP material.
// Black steel can't reflect much as plain metal (metal F0 = albedo), so the steel gets a dark gunmetal F0 plus a
// glossy clear coat: crisp RT reflections of the sky/fire on a still-black knight. The red crest and blue crack lines
// painted into the albedo become an emissive map, so they glow and light the surroundings through RTGI.
public static class DarkKnightSetup
{
    const string D = "Assets/Characters/DarkKnight", T = D + "/Textures";

    public static void RunBatch()
    {
        try
        {
            var fbx = D + "/DarkKnight_Rigged.fbx";
            var mi = (ModelImporter)AssetImporter.GetAtPath(fbx);
            mi.animationType = ModelImporterAnimationType.Human; mi.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
            mi.materialImportMode = ModelImporterMaterialImportMode.None; mi.importAnimation = false; mi.meshCompression = ModelImporterMeshCompression.Off;
            mi.SaveAndReimport();
            var avatar = AssetDatabase.LoadAllAssetsAtPath(fbx).OfType<Avatar>().FirstOrDefault();
            Debug.Log($"[DarkKnight] avatar valid={avatar && avatar.isValid} human={avatar && avatar.isHuman}");

            var alb = Tex("DK_Albedo", readable: true); var met = Tex("DK_Metallic", linear: true, readable: true); var rough = Tex("DK_Roughness", linear: true, readable: true);
            var nrm = Tex("DK_Normal", normal: true);
            var ap = alb.GetPixels(); var mp = met.GetPixels(); var rp = rough.GetPixels();
            var col = new Color[ap.Length]; var mask = new Color[ap.Length]; var emi = new Color[ap.Length];
            for (int i = 0; i < ap.Length; i++)
            {
                var c = ap[i]; float lum = c.r * 0.3f + c.g * 0.59f + c.b * 0.11f;
                float red = Mathf.Clamp01((c.r - Mathf.Max(c.g, c.b) * 1.8f - 0.12f) * 2.2f);                // saturated crest red
                float blue = Mathf.Clamp01((c.b - c.r - 0.07f) * 8f) * Mathf.Clamp01((lum - 0.3f) * 5f);      // only the bright blue-white crack lines
                emi[i] = new Color(1f, 0.06f, 0.02f) * (red * 0.5f) + new Color(0.35f, 0.62f, 1f) * (blue * 0.6f);
                float metal = Mathf.Clamp01(mp[i].r * 1.2f) * (1f - red);
                // steel: dark gunmetal reflectance instead of near-black, keeps the painted detail as variation
                var steel = Color.Lerp(c, new Color(0.30f, 0.31f, 0.34f) * Mathf.Lerp(0.6f, 1.2f, Mathf.Clamp01(lum * 3f)), metal * 0.85f);
                col[i] = new Color(steel.r, steel.g, steel.b, 1f);
                float smooth = Mathf.Lerp(0.55f, 0.9f, 1f - rp[i].r) * (red > 0.2f ? 0.7f : 1f);
                mask[i] = new Color(metal, 1f, 0f, smooth);
            }
            var colT = Save("DK_RT_Base", col, alb.width, false); var maskT = Save("DK_RT_Mask", mask, alb.width, true); var emiT = Save("DK_RT_Emissive", emi, alb.width, false);

            var m = new Material(Shader.Find("HDRP/Lit")) { name = "DarkKnight_Armour" };
            m.SetTexture("_BaseColorMap", colT); m.SetTexture("_NormalMap", nrm); m.SetFloat("_NormalScale", 1.2f);
            m.SetTexture("_MaskMap", maskT); m.SetFloat("_MetallicRemapMax", 1f); m.SetFloat("_SmoothnessRemapMin", 0f); m.SetFloat("_SmoothnessRemapMax", 1f);
            m.SetFloat("_CoatMask", 0.85f);                                                                    // lacquer layer = crisp RT reflections
            m.SetTexture("_EmissiveColorMap", emiT); m.SetFloat("_UseEmissiveIntensity", 1f); m.SetFloat("_EmissiveIntensityUnit", 0f);
            m.SetFloat("_EmissiveIntensity", 250f); m.SetColor("_EmissiveColorLDR", Color.white); m.SetColor("_EmissiveColor", Color.white * 250f);
            m.SetFloat("_EmissiveExposureWeight", 0.75f);
            m.SetFloat("_DoubleSidedEnable", 1f);
            HDShaderUtils.ResetMaterialKeywords(m);
            var mp2 = D + "/DarkKnight_Armour.mat"; AssetDatabase.DeleteAsset(mp2); AssetDatabase.CreateAsset(m, mp2);

            var root = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(fbx));
            foreach (var r in root.GetComponentsInChildren<SkinnedMeshRenderer>())
            { r.sharedMaterials = Enumerable.Repeat(m, r.sharedMaterials.Length).ToArray(); r.updateWhenOffscreen = true; r.rayTracingMode = UnityEngine.Experimental.Rendering.RayTracingMode.DynamicGeometry; }
            var anim = root.GetComponent<Animator>(); if (!anim) anim = root.AddComponent<Animator>();
            anim.avatar = avatar; anim.applyRootMotion = false;
            anim.runtimeAnimatorController = AssetDatabase.LoadAssetAtPath<RuntimeAnimatorController>("Assets/Characters/ForgottenKnight/Knight.controller");
            var prefab = PrefabUtility.SaveAsPrefabAsset(root, D + "/DarkKnight.prefab"); Object.DestroyImmediate(root);

            // ---- preview: dusk, wet stone floor, low warm key + cold rim, full RT ----
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var k = (GameObject)PrefabUtility.InstantiatePrefab(prefab, scene); k.transform.rotation = Quaternion.identity;
            var floor = GameObject.CreatePrimitive(PrimitiveType.Plane); floor.transform.localScale = Vector3.one * 4;
            floor.GetComponent<Renderer>().sharedMaterial = AssetDatabase.LoadAssetAtPath<Material>("Assets/Environment/Ruins/Ruins_grassy_cobblestone.mat");
            var sun = new GameObject("Sun").AddComponent<Light>(); sun.type = LightType.Directional;
            var shd = sun.gameObject.AddComponent<HDAdditionalLightData>(); shd.useRayTracedShadows = true;
            sun.transform.rotation = Quaternion.Euler(14, 140, 0);
            sun.lightUnit = LightUnit.Lux; sun.intensity = 8000; sun.useColorTemperature = true; sun.colorTemperature = 3600; sun.shadows = LightShadows.Soft;
            var prof = ScriptableObject.CreateInstance<VolumeProfile>();
            prof.Add<VisualEnvironment>(true).skyType.Override((int)SkyType.PhysicallyBased); prof.Add<PhysicallyBasedSky>(true);
            var ex = prof.Add<Exposure>(true); ex.mode.Override(ExposureMode.Fixed); ex.fixedExposure.Override(10.5f);
            var gi = prof.Add<GlobalIllumination>(true); gi.enable.Override(true); gi.tracing.Override(RayCastingMode.RayTracing);
            var ssr = prof.Add<ScreenSpaceReflection>(true); ssr.enabled.Override(true); ssr.tracing.Override(RayCastingMode.RayTracing);
            prof.Add<ScreenSpaceAmbientOcclusion>(true).rayTracing.Override(true); prof.Add<RayTracingSettings>(true);
            prof.Add<Tonemapping>(true).mode.Override(TonemappingMode.ACES);
            var bl = prof.Add<Bloom>(true); bl.intensity.Override(0.25f);
            prof.Add<MotionBlur>(true).intensity.Override(0f);
            AssetDatabase.DeleteAsset(D + "/Preview_Volume.asset"); AssetDatabase.CreateAsset(prof, D + "/Preview_Volume.asset");
            foreach (var vc in prof.components) AssetDatabase.AddObjectToAsset(vc, prof);
            var vol = new GameObject("Volume").AddComponent<Volume>(); vol.isGlobal = true; vol.sharedProfile = prof;
            var cam = new GameObject("Main Camera") { tag = "MainCamera" }.AddComponent<Camera>(); cam.gameObject.AddComponent<HDAdditionalCameraData>();
            cam.transform.SetPositionAndRotation(new Vector3(0.9f, 1.3f, 3.2f), Quaternion.Euler(4, 196, 0)); cam.fieldOfView = 40;
            EditorSceneManager.SaveScene(scene, "Assets/Scenes/DarkKnightPreview.unity");
            AssetDatabase.SaveAssets(); Debug.Log("[DarkKnight] prefab + preview ready"); EditorApplication.Exit(0);
        }
        catch (System.Exception e) { Debug.LogError("[DarkKnight] " + e); EditorApplication.Exit(1); }
    }

    public static void Probe()
    {
        EditorSceneManager.OpenScene("Assets/Scenes/DarkKnightPreview.unity");
        new GameObject("Probe").AddComponent<DarkKnightProbe>();
        EditorApplication.EnterPlaymode();
    }

    static Texture2D Tex(string n, bool normal = false, bool linear = false, bool readable = false)
    {
        var p = $"{T}/{n}.png"; var ti = (TextureImporter)AssetImporter.GetAtPath(p);
        if (normal) ti.textureType = TextureImporterType.NormalMap; ti.sRGBTexture = !linear && !normal; ti.isReadable = readable; ti.maxTextureSize = 2048; ti.SaveAndReimport();
        return AssetDatabase.LoadAssetAtPath<Texture2D>(p);
    }

    static Texture2D Save(string n, Color[] px, int size, bool lin)
    {
        var t = new Texture2D(size, size, TextureFormat.RGBA32, true, lin); t.SetPixels(px);
        var p = $"{T}/{n}.png"; System.IO.File.WriteAllBytes(p, t.EncodeToPNG()); AssetDatabase.ImportAsset(p);
        var ti = (TextureImporter)AssetImporter.GetAtPath(p); ti.sRGBTexture = !lin; ti.maxTextureSize = 2048; ti.SaveAndReimport();
        return AssetDatabase.LoadAssetAtPath<Texture2D>(p);
    }
}

public class DarkKnightProbe : MonoBehaviour
{
    IEnumerator Start()
    {
        var cam = Camera.main;
        for (int f = 0; f < 120; f++) yield return null;         // texture streaming
        var shots = new[] { (new Vector3(0.9f, 1.3f, 3.6f), new Vector3(0f, 1.05f, 0f), "a"), (new Vector3(-2.0f, 1.5f, 2.2f), new Vector3(0f, 1.2f, 0f), "b"), (new Vector3(0.35f, 1.9f, 1.3f), new Vector3(0f, 1.7f, 0f), "c") };
        foreach (var (pos, look, name) in shots)
        {
            cam.transform.position = pos; cam.transform.LookAt(look);
            for (int f = 0; f < 90; f++) yield return null;     // let RT GI/reflections converge
            var rt = new RenderTexture(1280, 720, 24); cam.targetTexture = rt; cam.Render();
            RenderTexture.active = rt; var tex = new Texture2D(1280, 720, TextureFormat.RGB24, false); tex.ReadPixels(new Rect(0, 0, 1280, 720), 0, 0);
            System.IO.File.WriteAllBytes($"Logs/darkknight_{name}.png", tex.EncodeToPNG()); cam.targetTexture = null; RenderTexture.active = null;
        }
        UnityEditor.EditorApplication.Exit(0);
    }
}
