using System.Linq;
using UnityEditor;
using UnityEditor.Rendering.HighDefinition;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.HighDefinition;

// Imports the rigged Saumurai (CC BY, fletcherkinnear) as a Humanoid, builds HDRP materials from its 4K texture set
// (mask maps packed from roughness/spec), makes Samurai.prefab with the knight's Animator controller, and a preview scene.
public static class SamuraiSetup
{
    const string D = "Assets/Characters/Samurai", T = D + "/Textures";

    public static void RunBatch()
    {
        try
        {
            // ---- model: Humanoid avatar from the Mixamo-named skeleton ----
            var fbx = D + "/Samurai_Rigged.fbx";
            var mi = (ModelImporter)AssetImporter.GetAtPath(fbx);
            mi.animationType = ModelImporterAnimationType.Human; mi.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
            mi.materialImportMode = ModelImporterMaterialImportMode.ImportStandard; mi.importAnimation = false;
            mi.SaveAndReimport();
            var avatar = AssetDatabase.LoadAllAssetsAtPath(fbx).OfType<Avatar>().FirstOrDefault();
            Debug.Log($"[Samurai] avatar valid={avatar && avatar.isValid} human={avatar && avatar.isHuman}");

            // ---- textures ----
            foreach (var n in new[] { "Body_NRM", "Face_NRM", "Hair_NRM", "Rope_Texture_NRM" }) Tex(n, normal: true);
            var body = Lit("Samurai_Body", Tex("Body_DIFF"), Tex("Body_NRM", normal: true), Mask("Body_Mask", "Body_Rough", "Body_SPEC"));
            var face = Lit("Samurai_Face", Tex("Face_DIFF"), Tex("Face_NRM", normal: true), Mask("Face_Mask", "Face_ROUGH", null));
            var rope = Lit("Samurai_Rope", Tex("Rope_Texture"), Tex("Rope_Texture_NRM", normal: true), null, 0.35f);
            var hair = Lit("Samurai_Fur", Tex("Hair_copy"), Tex("Hair_NRM", normal: true), null, 0.35f, cutout: true);
            var lash = Lit("Samurai_Lashes", Tex("Hair_copy"), null, null, 0.2f, cutout: true, tint: new Color(0.08f, 0.06f, 0.05f));
            var eyes = Lit("Samurai_Eyes", null, null, null, 0.85f, tint: new Color(0.06f, 0.04f, 0.03f));
            var cornea = Lit("Samurai_Cornea", null, null, null, 0.98f, tint: new Color(1, 1, 1, 0.05f), transparent: true);

            // ---- prefab: swap imported placeholder materials by slot name ----
            var root = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(fbx));
            foreach (var r in root.GetComponentsInChildren<SkinnedMeshRenderer>())
            {
                var mats = r.sharedMaterials;
                Debug.Log("[Samurai] slots: " + string.Join(", ", mats.Select(m => m ? m.name : "null")));
                for (int i = 0; i < mats.Length; i++)
                {
                    var n = mats[i] ? mats[i].name.ToLower() : "";
                    mats[i] = n.Contains("fur") ? hair : n.Contains("lash") ? lash : n.Contains("outer") ? cornea : n.Contains("eye") ? eyes
                            : n.Contains("head") || n.Contains("face") ? face : n.Contains("rope") || n.Contains("1031") ? rope : body;
                }
                r.sharedMaterials = mats; r.updateWhenOffscreen = true;
            }
            var anim = root.GetComponent<Animator>(); if (!anim) anim = root.AddComponent<Animator>();
            anim.avatar = avatar; anim.applyRootMotion = false;
            anim.runtimeAnimatorController = AssetDatabase.LoadAssetAtPath<RuntimeAnimatorController>("Assets/Characters/ForgottenKnight/Knight.controller");
            var prefab = PrefabUtility.SaveAsPrefabAsset(root, D + "/Samurai.prefab"); Object.DestroyImmediate(root);

            // ---- preview scene: samurai on a stone floor, low warm key light, HDRP sky ----
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var s = (GameObject)PrefabUtility.InstantiatePrefab(prefab, scene); s.transform.rotation = Quaternion.Euler(0, 180, 0);
            var floor = GameObject.CreatePrimitive(PrimitiveType.Plane); floor.transform.localScale = Vector3.one * 4;
            floor.GetComponent<Renderer>().sharedMaterial = AssetDatabase.LoadAssetAtPath<Material>("Assets/Environment/Ruins/Ruins_grassy_cobblestone.mat");
            var sun = new GameObject("Sun").AddComponent<Light>(); sun.type = LightType.Directional;
            var shd = sun.gameObject.AddComponent<HDAdditionalLightData>(); shd.useRayTracedShadows = true;
            sun.transform.rotation = Quaternion.Euler(32, 25, 0);   // key light from front-left sun.lightUnit = LightUnit.Lux; sun.intensity = 60000; sun.useColorTemperature = true; sun.colorTemperature = 4800; sun.shadows = LightShadows.Soft;
            var prof = ScriptableObject.CreateInstance<VolumeProfile>();
            prof.Add<VisualEnvironment>(true).skyType.Override((int)SkyType.PhysicallyBased); prof.Add<PhysicallyBasedSky>(true);
            var ex = prof.Add<Exposure>(true); ex.mode.Override(ExposureMode.Automatic);
            var gi = prof.Add<GlobalIllumination>(true); gi.enable.Override(true); gi.tracing.Override(RayCastingMode.RayTracing);
            var ssr = prof.Add<ScreenSpaceReflection>(true); ssr.enabled.Override(true); ssr.tracing.Override(RayCastingMode.RayTracing);
            prof.Add<ScreenSpaceAmbientOcclusion>(true).rayTracing.Override(true); prof.Add<RayTracingSettings>(true);
            prof.Add<Tonemapping>(true).mode.Override(TonemappingMode.ACES);
            AssetDatabase.DeleteAsset(D + "/Preview_Volume.asset"); AssetDatabase.CreateAsset(prof, D + "/Preview_Volume.asset");
            foreach (var vc in prof.components) AssetDatabase.AddObjectToAsset(vc, prof);
            var vol = new GameObject("Volume").AddComponent<Volume>(); vol.isGlobal = true; vol.sharedProfile = prof;
            var cam = new GameObject("Main Camera") { tag = "MainCamera" }.AddComponent<Camera>(); cam.gameObject.AddComponent<HDAdditionalCameraData>();
            cam.transform.SetPositionAndRotation(new Vector3(0.3f, 1.25f, -2.6f), Quaternion.Euler(4, -6, 0)); cam.fieldOfView = 40;
            EditorSceneManager.SaveScene(scene, "Assets/Scenes/SamuraiPreview.unity");
            AssetDatabase.SaveAssets(); Debug.Log("[Samurai] prefab + preview ready"); EditorApplication.Exit(0);
        }
        catch (System.Exception e) { Debug.LogError("[Samurai] " + e); EditorApplication.Exit(1); }
    }

    static Texture2D Tex(string n, bool normal = false, bool linear = false, bool readable = false)
    {
        var p = $"{T}/{n}.png"; var ti = (TextureImporter)AssetImporter.GetAtPath(p); if (!ti) { Debug.LogWarning("[Samurai] missing " + p); return null; }
        bool dirty = false;
        if (normal && ti.textureType != TextureImporterType.NormalMap) { ti.textureType = TextureImporterType.NormalMap; dirty = true; }
        if (linear && ti.sRGBTexture) { ti.sRGBTexture = false; dirty = true; }
        if (readable && !ti.isReadable) { ti.isReadable = true; dirty = true; }
        if (ti.maxTextureSize < 4096) { ti.maxTextureSize = 4096; dirty = true; }
        if (dirty) ti.SaveAndReimport();
        return AssetDatabase.LoadAssetAtPath<Texture2D>(p);
    }

    // HDRP mask: R metallic (bright spec = gilded metal), G AO, A smoothness (1 - roughness)
    static Texture2D Mask(string outName, string rough, string spec)
    {
        var r = Tex(rough, linear: true, readable: true); var sp = spec != null ? Tex(spec, linear: true, readable: true) : null;
        var rp = r.GetPixels(); var spx = sp ? sp.GetPixels() : null; var o = new Color[rp.Length];
        for (int i = 0; i < o.Length; i++)
        {
            float m = spx != null ? Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.55f, 0.85f, spx[i].r)) : 0f;
            o[i] = new Color(m, 1f, 0f, 1f - rp[i].r);
        }
        var t = new Texture2D(r.width, r.height, TextureFormat.RGBA32, true, true); t.SetPixels(o);
        var p = $"{T}/{outName}.png"; System.IO.File.WriteAllBytes(p, t.EncodeToPNG()); AssetDatabase.ImportAsset(p);
        var ti = (TextureImporter)AssetImporter.GetAtPath(p); ti.sRGBTexture = false; ti.maxTextureSize = 4096; ti.SaveAndReimport();
        return AssetDatabase.LoadAssetAtPath<Texture2D>(p);
    }

    static Material Lit(string n, Texture2D col, Texture2D nrm, Texture2D mask, float smooth = 0.5f, bool cutout = false, bool transparent = false, Color? tint = null)
    {
        var m = new Material(Shader.Find("HDRP/Lit")) { name = n };
        if (col) m.SetTexture("_BaseColorMap", col);
        if (nrm) m.SetTexture("_NormalMap", nrm);
        if (mask) { m.SetTexture("_MaskMap", mask); m.SetFloat("_SmoothnessRemapMin", 0f); m.SetFloat("_SmoothnessRemapMax", 1f); m.SetFloat("_MetallicRemapMax", 1f); }
        else m.SetFloat("_Smoothness", smooth);
        m.SetColor("_BaseColor", tint ?? Color.white);
        if (cutout) { m.SetFloat("_AlphaCutoffEnable", 1f); m.SetFloat("_AlphaCutoff", 0.4f); m.SetFloat("_DoubleSidedEnable", 1f); }
        if (transparent) { m.SetFloat("_SurfaceType", 1f); m.SetFloat("_BlendMode", 0f); }
        HDShaderUtils.ResetMaterialKeywords(m);
        var p = $"{D}/{n}.mat"; AssetDatabase.DeleteAsset(p); AssetDatabase.CreateAsset(m, p); return m;
    }
}
