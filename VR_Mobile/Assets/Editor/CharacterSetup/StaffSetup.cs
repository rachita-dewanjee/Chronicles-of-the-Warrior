using System.IO;
using UnityEditor;
using UnityEngine;

// Imports the original fighting staff (CC0 Poly Haven textures) and attaches it to the knight prefab as weapon 2.
// Menu: Tools/Characters/Setup Staff. Batch: -executeMethod StaffSetup.RunBatch
public static class StaffSetup
{
    const string Dir = "Assets/Weapons/Staff";
    const string Fbx = Dir + "/Staff.fbx";
    const string KnightPrefab = "Assets/Characters/ForgottenKnight/ForgottenKnight.prefab";

    [MenuItem("Tools/Characters/Setup Staff")]
    public static void Run()
    {
        foreach (var f in Directory.GetFiles(Dir + "/Textures", "*.jpg"))
        {
            var ti = (TextureImporter)AssetImporter.GetAtPath(f.Replace('\\', '/'));
            bool normal = f.Contains("_nor_gl"), data = f.Contains("_Rough");
            ti.textureType = normal ? TextureImporterType.NormalMap : TextureImporterType.Default;
            ti.sRGBTexture = !(normal || data);
            ti.SaveAndReimport();
        }
        if (!AssetDatabase.IsValidFolder(Dir + "/Materials")) AssetDatabase.CreateFolder(Dir, "Materials");
        var mi = (ModelImporter)AssetImporter.GetAtPath(Fbx);
        // name, texture set, tint (matches the Blender preview), tiling, metallic, smoothness
        foreach (var (name, tex, tint, tile, metal, smooth) in new[]
        {
            ("staff_wood", "fine_grained_wood", new Color(0.62f, 0.45f, 0.33f), new Vector2(1, 6), 0f, 0.4f),
            ("staff_bronze", "metal_plate", new Color(1f, 0.68f, 0.32f), Vector2.one, 1f, 0.6f),
            ("staff_leather", "brown_leather", new Color(0.75f, 0.6f, 0.52f), new Vector2(2, 1), 0f, 0.3f),
        })
        {
            var path = $"{Dir}/Materials/{name}.mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (!m) { m = new Material(Shader.Find("Universal Render Pipeline/Lit")); AssetDatabase.CreateAsset(m, path); }
            m.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>($"{Dir}/Textures/{tex}_Diffuse.jpg"));
            m.SetTextureScale("_BaseMap", tile);
            m.SetColor("_BaseColor", tint);
            m.SetTexture("_BumpMap", AssetDatabase.LoadAssetAtPath<Texture2D>($"{Dir}/Textures/{tex}_nor_gl.jpg"));
            m.EnableKeyword("_NORMALMAP");
            m.SetFloat("_Metallic", metal); m.SetFloat("_Smoothness", smooth);
            EditorUtility.SetDirty(m);
            mi.AddRemap(new AssetImporter.SourceAssetIdentifier(typeof(Material), name), m);
        }
        mi.animationType = ModelImporterAnimationType.None;
        mi.SaveAndReimport();

        var root = PrefabUtility.LoadPrefabContents(KnightPrefab);
        var old = root.transform.Find("Staff"); if (old) Object.DestroyImmediate(old.gameObject);
        var staff = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(Fbx), root.transform);
        staff.name = "Staff"; staff.SetActive(false);   // KnightController attaches it to the hand at runtime
        foreach (var c in staff.GetComponentsInChildren<Collider>()) Object.DestroyImmediate(c);
        var kc = root.GetComponent<KnightController>();
        kc.staff = staff.transform;
        kc.staffController = BuildStaffOverride();
        PrefabUtility.SaveAsPrefabAsset(root, KnightPrefab);
        PrefabUtility.UnloadPrefabContents(root);
        AssetDatabase.SaveAssets();
        Debug.Log("[Staff] Done");
    }

    // Staff moveset from clips already in the project: thrust/sweep slashes, a kick, a leaping slam, sliding sweep
    static AnimatorOverrideController BuildStaffOverride()
    {
        var baseCtrl = AssetDatabase.LoadAssetAtPath<RuntimeAnimatorController>("Assets/Characters/ForgottenKnight/Knight.controller");
        var path = Dir + "/StaffMoves.overrideController";
        AssetDatabase.DeleteAsset(path);
        var ov = new AnimatorOverrideController(baseCtrl) { name = "StaffMoves" };
        AnimationClip C(string f)
        {
            foreach (var dir in new[] { MixamoAnimationSetup.StaffDir, "Assets/Animations/GreatSword" })
                foreach (var o in AssetDatabase.LoadAllAssetsAtPath($"{dir}/{f}.fbx")) if (o is AnimationClip c && !c.name.StartsWith("__preview")) return c;
            Debug.LogWarning("[Staff] missing " + f); return null;
        }
        // Real Mixamo two-handed polearm moves (sweeps, backhand, spin attacks, overhead slam)
        var map = new System.Collections.Generic.Dictionary<string, string>
        {
            // Light1 and Light3 and Heavy keep the sword's dramatic two-handed moves (played faster for the staff)
            { "great sword slash", "Standing Melee Attack 360 High" },          // Light1: dramatic full-spin opener
            { "great sword slash (2)", "Standing Melee Attack Backhand" },     // Light2: quick upward backhand for variety
            { "Standing Melee Attack 360 High", "Standing Melee Attack 360 Low" }, // R spin: low whirling sweep for the staff
            { "great sword slide attack", "Standing Melee Attack Downward" },  // Sprint attack: overhead slam
            { "great sword power up", "great sword jump attack" },             // Special (Q / RB): leaping overhead smash
        };
        var pairs = new System.Collections.Generic.List<System.Collections.Generic.KeyValuePair<AnimationClip, AnimationClip>>();
        ov.GetOverrides(pairs);
        for (int i = 0; i < pairs.Count; i++)
            if (pairs[i].Key && map.TryGetValue(pairs[i].Key.name, out var f)) pairs[i] = new(pairs[i].Key, C(f));
        ov.ApplyOverrides(pairs);
        AssetDatabase.CreateAsset(ov, path);
        return ov;
    }

    public static void RunBatch()
    {
        try { Run(); EditorApplication.Exit(0); }
        catch (System.Exception e) { Debug.LogError("[Staff] " + e); EditorApplication.Exit(1); }
    }
}
