using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using UnityEditor.SceneManagement;

// One-click setup for the Forgotten Knight hero:
// textures -> URP Lit materials -> Humanoid avatar -> prefab with sword -> turntable renders.
// Menu: Tools/Characters/Setup Forgotten Knight. Batch: -executeMethod ForgottenKnightSetup.RunBatch
public static class ForgottenKnightSetup
{
    const string Root = "Assets/Characters/ForgottenKnight";
    const string BodyFbx = Root + "/ForgottenKnight.fbx";
    const string SwordFbx = Root + "/ForgottenKnight_Sword.fbx";
    const string PrefabPath = Root + "/ForgottenKnight.prefab";
    const string MatDir = Root + "/Materials";
    // Base of skull height for a ~1.85 m warrior; body and sword share the resulting scale
    const float HeadBaseHeight = 1.62f;
    static float scale = 1f;

    // Auto-Rig Pro deform bones -> Unity Humanoid bones
    static readonly Dictionary<string, string> HumanMap = new Dictionary<string, string>
    {
        {"Hips","root.x"},{"Spine","spine_01.x"},{"Neck","neck.x"},{"Head","head.x"},
        {"LeftShoulder","shoulder.l"},{"LeftUpperArm","arm_stretch.l"},{"LeftLowerArm","forearm_stretch.l"},{"LeftHand","hand.l"},
        {"RightShoulder","shoulder.r"},{"RightUpperArm","arm_stretch.r"},{"RightLowerArm","forearm_stretch.r"},{"RightHand","hand.r"},
        {"LeftUpperLeg","thigh_stretch.l"},{"LeftLowerLeg","leg_stretch.l"},{"LeftFoot","foot.l"},{"LeftToes","toes_01.l"},
        {"RightUpperLeg","thigh_stretch.r"},{"RightLowerLeg","leg_stretch.r"},{"RightFoot","foot.r"},{"RightToes","toes_01.r"},
    };
    static readonly (string unity, string arp)[] Fingers =
    {
        ("Thumb","thumb"),("Index","index"),("Middle","middle"),("Ring","ring"),("Little","pinky")
    };

    [MenuItem("Tools/Characters/Setup Forgotten Knight")]
    public static void Run()
    {
        SetupTextures();
        var mats = CreateMaterials();
        SetupModel(BodyFbx, mats, true);
        SetupModel(SwordFbx, mats, false);
        BuildPrefab();
        RenderTurntable();
        AssetDatabase.SaveAssets();
        Debug.Log("[KnightSetup] Done");
    }

    public static void RunBatch()
    {
        try { Run(); EditorApplication.Exit(0); }
        catch (System.Exception e) { Debug.LogError("[KnightSetup] " + e); EditorApplication.Exit(1); }
    }

    static void SetupTextures()
    {
        foreach (var guid in AssetDatabase.FindAssets("t:Texture2D", new[] { Root + "/Textures" }))
        {
            var path = AssetDatabase.GUIDToAssetPath(guid);
            var ti = (TextureImporter)AssetImporter.GetAtPath(path);
            bool normal = path.Contains("_Normal"), data = path.Contains("_MetallicSmoothness");
            ti.textureType = normal ? TextureImporterType.NormalMap : TextureImporterType.Default;
            ti.sRGBTexture = !(normal || data);
            ti.maxTextureSize = 2048;
            ti.mipmapEnabled = true;
            ti.SaveAndReimport();
        }
    }

    static Texture2D Tex(string file) =>
        string.IsNullOrEmpty(file) ? null : AssetDatabase.LoadAssetAtPath<Texture2D>(Root + "/Textures/" + file);

    [System.Serializable] class MatEntry { public string @base, normal, metallic, emission; }

    static Dictionary<string, Material> CreateMaterials()
    {
        if (!AssetDatabase.IsValidFolder(MatDir)) AssetDatabase.CreateFolder(Root, "Materials");
        var json = File.ReadAllText(Root + "/materials.json");
        var result = new Dictionary<string, Material>();
        var shader = Shader.Find("Universal Render Pipeline/Lit");
        foreach (var name in new[] { "bottom_armor_mat", "center_armor_mat", "cloak_mat", "details_mat", "sword_mat", "top_armor_mat", "eye_plug_mat" })
        {
            var e = ParseEntry(json, name);
            var path = $"{MatDir}/{name}.mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m == null) { m = new Material(shader); AssetDatabase.CreateAsset(m, path); }
            m.shader = shader;
            var baseTex = Tex(e.@base);
            if (baseTex) m.SetTexture("_BaseMap", baseTex);
            if (name == "eye_plug_mat") m.SetColor("_BaseColor", Color.black);
            var n = Tex(e.normal);
            if (n) { m.SetTexture("_BumpMap", n); m.SetFloat("_BumpScale", 1f); m.EnableKeyword("_NORMALMAP"); }
            var ms = Tex(e.metallic);
            if (ms)
            {
                m.SetTexture("_MetallicGlossMap", ms); m.SetFloat("_Metallic", 1f);
                m.SetFloat("_Smoothness", 1f); m.SetFloat("_SmoothnessTextureChannel", 0f);
                m.EnableKeyword("_METALLICSPECGLOSSMAP");
            }
            else { m.SetFloat("_Metallic", 0f); m.SetFloat("_Smoothness", 0.35f); }
            var em = Tex(e.emission);
            if (em)
            {
                m.SetTexture("_EmissionMap", em); m.SetColor("_EmissionColor", Color.white);
                m.EnableKeyword("_EMISSION"); m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
            }
            // Tattered cloth: alpha clip only if its colour texture really has alpha
            bool clip = false;
            if (baseTex && name == "cloak_mat")
                clip = ((TextureImporter)AssetImporter.GetAtPath(AssetDatabase.GetAssetPath(baseTex))).DoesSourceTextureHaveAlpha();
            m.SetFloat("_AlphaClip", clip ? 1f : 0f); m.SetFloat("_Cutoff", 0.5f);
            if (clip) m.EnableKeyword("_ALPHATEST_ON"); else m.DisableKeyword("_ALPHATEST_ON");
            if (name == "cloak_mat") { m.SetFloat("_Cull", (float)CullMode.Off); m.doubleSidedGI = true; }
            EditorUtility.SetDirty(m);
            result[name] = m;
        }
        return result;
    }

    // Minimal reader for the flat materials.json written by the Blender export script
    static MatEntry ParseEntry(string json, string name)
    {
        var e = new MatEntry();
        int i = json.IndexOf("\"" + name + "\"");
        if (i < 0) return e;
        int end = json.IndexOf('}', i);
        string block = json.Substring(i, end - i);
        string Get(string key)
        {
            int k = block.IndexOf("\"" + key + "\"");
            if (k < 0) return null;
            int a = block.IndexOf('"', block.IndexOf(':', k) + 1);
            int b = block.IndexOf('"', a + 1);
            return block.Substring(a + 1, b - a - 1);
        }
        e.@base = Get("base"); e.normal = Get("normal"); e.metallic = Get("metallic"); e.emission = Get("emission");
        return e;
    }

    static void SetupModel(string fbx, Dictionary<string, Material> mats, bool humanoid)
    {
        var mi = (ModelImporter)AssetImporter.GetAtPath(fbx);
        mi.materialImportMode = ModelImporterMaterialImportMode.ImportStandard;
        mi.importAnimation = false;
        mi.importCameras = false; mi.importLights = false;
        foreach (var kv in mats)
            mi.AddRemap(new AssetImporter.SourceAssetIdentifier(typeof(Material), kv.Key), kv.Value);
        if (!humanoid) { mi.globalScale = scale; mi.animationType = ModelImporterAnimationType.None; mi.SaveAndReimport(); return; }

        // First pass as Generic at scale 1: measure, then rescale so the skull base sits at human height
        mi.animationType = ModelImporterAnimationType.Generic;
        mi.globalScale = 1f;
        mi.SaveAndReimport();
        var model = AssetDatabase.LoadAssetAtPath<GameObject>(fbx);
        var headT = FindDeep(model.transform, "head.x");
        float footY = Mathf.Min(FindDeep(model.transform, "foot.l").position.y, model.transform.position.y);
        scale = HeadBaseHeight / Mathf.Max(0.01f, headT.position.y - footY);
        Debug.Log($"[KnightSetup] head height {headT.position.y - footY:0.00} m -> scale {scale:0.000}");
        mi.globalScale = scale;
        mi.SaveAndReimport();
        model = AssetDatabase.LoadAssetAtPath<GameObject>(fbx);

        var skeleton = new List<SkeletonBone>();
        foreach (var t in model.GetComponentsInChildren<Transform>(true))
            skeleton.Add(new SkeletonBone { name = t.name, position = t.localPosition, rotation = t.localRotation, scale = t.localScale });

        var human = new List<HumanBone>();
        void Add(string unity, string bone)
        {
            if (model.GetComponentsInChildren<Transform>(true).Length > 0 && FindDeep(model.transform, bone) != null)
                human.Add(new HumanBone { humanName = unity, boneName = bone, limit = new HumanLimit { useDefaultValues = true } });
            else Debug.LogWarning($"[KnightSetup] bone missing: {bone}");
        }
        foreach (var kv in HumanMap) Add(HumanTraitName(kv.Key), kv.Value);
        string[] seg = { "Proximal", "Intermediate", "Distal" };
        foreach (var side in new[] { ("Left", "l"), ("Right", "r") })
            foreach (var f in Fingers)
                for (int s = 0; s < 3; s++)
                    Add($"{side.Item1} {f.unity} {seg[s]}", $"{f.arp}{s + 1}.{side.Item2}");

        var desc = mi.humanDescription;
        desc.human = human.ToArray();
        desc.skeleton = skeleton.ToArray();
        desc.upperArmTwist = 0.5f; desc.lowerArmTwist = 0.5f; desc.upperLegTwist = 0.5f; desc.lowerLegTwist = 0.5f;
        desc.armStretch = 0.05f; desc.legStretch = 0.05f; desc.feetSpacing = 0f; desc.hasTranslationDoF = false;
        mi.animationType = ModelImporterAnimationType.Human;
        mi.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
        mi.humanDescription = desc;
        mi.SaveAndReimport();

        var avatar = AssetDatabase.LoadAllAssetsAtPath(fbx);
        foreach (var a in avatar)
            if (a is Avatar av) Debug.Log($"[KnightSetup] Avatar valid={av.isValid} human={av.isHuman}");
    }

    // HumanTrait uses spaced names ("Left Upper Arm")
    static string HumanTraitName(string key)
    {
        foreach (var n in HumanTrait.BoneName)
            if (n.Replace(" ", "") == key) return n;
        return key;
    }

    static Transform FindDeep(Transform t, string name)
    {
        if (t.name == name) return t;
        foreach (Transform c in t) { var r = FindDeep(c, name); if (r) return r; }
        return null;
    }

    static void BuildPrefab()
    {
        var body = AssetDatabase.LoadAssetAtPath<GameObject>(BodyFbx);
        var go = (GameObject)PrefabUtility.InstantiatePrefab(body);
        go.name = "ForgottenKnight";
        var anim = go.GetComponent<Animator>() ?? go.AddComponent<Animator>();
        foreach (var a in AssetDatabase.LoadAllAssetsAtPath(BodyFbx)) if (a is Avatar av) anim.avatar = av;
        anim.applyRootMotion = true;

        var hand = FindDeep(go.transform, "hand.r");
        var swordAsset = AssetDatabase.LoadAssetAtPath<GameObject>(SwordFbx);
        if (hand && swordAsset)
        {
            var sword = (GameObject)PrefabUtility.InstantiatePrefab(swordAsset);
            sword.name = "Sword";
            sword.transform.SetParent(hand, true); // keeps the artist's placement relative to the hand
        }
        foreach (var smr in go.GetComponentsInChildren<SkinnedMeshRenderer>()) smr.updateWhenOffscreen = false;
        PrefabUtility.SaveAsPrefabAsset(go, PrefabPath);
        Object.DestroyImmediate(go);
    }

    static void RenderTurntable()
    {
        var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        var knight = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath));
        var b = new Bounds(knight.transform.position, Vector3.zero);
        foreach (var r in knight.GetComponentsInChildren<Renderer>()) b.Encapsulate(r.bounds);
        Debug.Log($"[KnightSetup] Bounds size {b.size}");

        RenderSettings.ambientMode = AmbientMode.Trilight;
        RenderSettings.ambientSkyColor = new Color(0.55f, 0.58f, 0.62f);
        RenderSettings.ambientEquatorColor = new Color(0.35f, 0.33f, 0.31f);
        RenderSettings.ambientGroundColor = new Color(0.15f, 0.14f, 0.13f);
        Light L(string n, Vector3 euler, float i, Color c)
        {
            var l = new GameObject(n).AddComponent<Light>();
            l.type = LightType.Directional; l.intensity = i; l.color = c; l.shadows = LightShadows.Soft;
            l.transform.rotation = Quaternion.Euler(euler); return l;
        }
        L("Key", new Vector3(35, -35, 0), 1.6f, new Color(1f, 0.95f, 0.88f));
        L("Rim", new Vector3(20, 160, 0), 1.2f, new Color(0.75f, 0.85f, 1f)).shadows = LightShadows.None;

        var cam = new GameObject("Cam").AddComponent<Camera>();
        cam.clearFlags = CameraClearFlags.SolidColor; cam.backgroundColor = new Color(0.18f, 0.18f, 0.2f);
        cam.fieldOfView = 30f; cam.nearClipPlane = 0.05f;
        var rt = new RenderTexture(1024, 1024, 24, RenderTextureFormat.ARGB32) { antiAliasing = 4 };
        cam.targetTexture = rt;
        var outDir = Path.GetFullPath(Path.Combine(Application.dataPath, "../Renders"));
        Directory.CreateDirectory(outDir);
        float dist = b.size.y / (2f * Mathf.Tan(cam.fieldOfView * 0.5f * Mathf.Deg2Rad)) * 1.15f;
        foreach (var angle in new[] { 0f, 45f, 180f })
        {
            var dir = Quaternion.Euler(0, angle, 0) * Vector3.forward;
            cam.transform.position = b.center + dir * dist;
            cam.transform.LookAt(b.center);
            cam.Render();
            RenderTexture.active = rt;
            var tex = new Texture2D(1024, 1024, TextureFormat.RGB24, false);
            tex.ReadPixels(new Rect(0, 0, 1024, 1024), 0, 0); tex.Apply();
            File.WriteAllBytes(Path.Combine(outDir, $"knight_{angle:0}.png"), tex.EncodeToPNG());
            Object.DestroyImmediate(tex);
        }
        RenderTexture.active = null;
        EditorSceneManager.SaveScene(scene, Root + "/KnightLookDev.unity");
    }
}
