using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Animations;
using UnityEngine.Playables;
using UnityEngine.Rendering;

// Imports the Mixamo Great Sword Pack as Humanoid clips and renders preview poses on the knight.
// Menu: Tools/Characters/Setup Great Sword Animations. Batch: -executeMethod MixamoAnimationSetup.RunBatch
public static class MixamoAnimationSetup
{
    const string Dir = "Assets/Animations/GreatSword";
    const string SourceRig = Dir + "/X Bot.fbx";
    // Natural (non-sword) walk/run clips used for the legs; the sword guard is layered on the upper body
    public const string LocoDir = "Assets/Animations/Locomotion";
    public const string StaffDir = "Assets/Animations/Staff";   // Mixamo polearm/staff attacks
    const string KnightPrefab = "Assets/Characters/ForgottenKnight/ForgottenKnight.prefab";
    static readonly string[] LoopWords = { "idle", "walk", "run", "strafe", "crouching", "blocking" };

    [MenuItem("Tools/Characters/Setup Great Sword Animations")]
    public static void Run()
    {
        // 1. Source rig -> Humanoid avatar
        var rig = (ModelImporter)AssetImporter.GetAtPath(SourceRig);
        rig.animationType = ModelImporterAnimationType.Human;
        rig.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
        rig.importAnimation = false;
        rig.materialImportMode = ModelImporterMaterialImportMode.None;
        rig.SaveAndReimport();
        var avatar = AssetDatabase.LoadAllAssetsAtPath(SourceRig).OfType<Avatar>().First();
        Debug.Log($"[AnimSetup] X Bot avatar valid={avatar.isValid}");

        // 2. Every clip FBX -> Humanoid using that avatar, named after the file
        int count = 0;
        var files = Directory.GetFiles(Dir, "*.fbx")
            .Concat(Directory.Exists(LocoDir) ? Directory.GetFiles(LocoDir, "*.fbx") : new string[0])
            .Concat(Directory.Exists(StaffDir) ? Directory.GetFiles(StaffDir, "*.fbx") : new string[0]);
        foreach (var path in files.Select(p => p.Replace('\\', '/')))
        {
            if (path == SourceRig) continue;
            var mi = (ModelImporter)AssetImporter.GetAtPath(path);
            mi.animationType = ModelImporterAnimationType.Human;
            mi.avatarSetup = ModelImporterAvatarSetup.CopyFromOther;
            mi.sourceAvatar = avatar;
            mi.materialImportMode = ModelImporterMaterialImportMode.None;
            mi.importAnimation = true;
            var name = Path.GetFileNameWithoutExtension(path);
            bool loop = LoopWords.Any(w => name.ToLower().Contains(w)) && !name.Contains("turn");
            var clips = mi.defaultClipAnimations;
            foreach (var c in clips)
            {
                c.name = name;
                c.loopTime = loop;
                c.loopPose = loop;                  // blend last frame into first: removes the once-per-cycle hitch ("limp")
                c.lockRootRotation = loop;          // locomotion keeps facing; attacks may rotate via root motion
                c.keepOriginalOrientation = true;
                c.lockRootHeightY = !name.Contains("jump");
                c.keepOriginalPositionY = true;
                c.heightFromFeet = false;
                c.lockRootPositionXZ = false;       // root motion drives movement for attacks, dodges, walks
                c.keepOriginalPositionXZ = true;
            }
            mi.clipAnimations = clips;
            mi.SaveAndReimport();
            count++;
        }
        Debug.Log($"[AnimSetup] Imported {count} humanoid clips");
        MatchSpeeds();
        if (Application.isBatchMode) RenderPreviews(); // never replace the user's open scene from the menu
    }

    // Movement speeds = the clips' own root-motion speed, so feet don't slide
    static void MatchSpeeds()
    {
        float Speed(string f) { var c = Clip(f); return c ? new Vector2(c.averageSpeed.x, c.averageSpeed.z).magnitude : 0f; }
        float walk = Speed("Walk Forward"), run = Speed("Run Forward"), strafe = Speed("great sword strafe");
        Debug.Log($"[AnimSetup] clip speeds walk={walk:0.00} run={run:0.00} strafe={strafe:0.00} walkBack={Speed("Walk Backward"):0.00} runBack={Speed("Run Backward"):0.00} m/s");
        var root = PrefabUtility.LoadPrefabContents(KnightPrefab);
        var kc = root.GetComponent<KnightController>();
        if (kc && walk > 0.3f && run > walk)
        {
            // Clip pace is stored so the controller can speed up playback to match faster movement
            kc.walkAnimSpeed = walk; kc.runAnimSpeed = run;
            // Natural walk/run clips already have realistic pace: move at their speed, sprint plays run 1.3x faster
            kc.walkSpeed = walk; kc.runSpeed = run; kc.sprintSpeed = run * 1.3f;
            if (strafe > 0.3f) kc.strafeSpeed = strafe * 1.2f;
            PrefabUtility.SaveAsPrefabAsset(root, KnightPrefab);
        }
        PrefabUtility.UnloadPrefabContents(root);
    }

    public static void RunBatch()
    {
        try { Run(); EditorApplication.Exit(0); }
        catch (System.Exception e) { Debug.LogError("[AnimSetup] " + e); EditorApplication.Exit(1); }
    }

    static AnimationClip Clip(string file) =>
        AssetDatabase.LoadAllAssetsAtPath($"{Dir}/{file}.fbx").Concat(AssetDatabase.LoadAllAssetsAtPath($"{LocoDir}/{file}.fbx"))
            .OfType<AnimationClip>().FirstOrDefault(c => !c.name.StartsWith("__preview"));

    static void RenderPreviews()
    {
        EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        var knight = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(KnightPrefab));
        var animator = knight.GetComponent<Animator>();
        animator.applyRootMotion = false;

        RenderSettings.ambientMode = AmbientMode.Trilight;
        RenderSettings.ambientSkyColor = new Color(0.55f, 0.58f, 0.62f);
        RenderSettings.ambientEquatorColor = new Color(0.35f, 0.33f, 0.31f);
        RenderSettings.ambientGroundColor = new Color(0.15f, 0.14f, 0.13f);
        var key = new GameObject("Key").AddComponent<Light>();
        key.type = LightType.Directional; key.intensity = 1.6f; key.shadows = LightShadows.Soft;
        key.transform.rotation = Quaternion.Euler(35, -35, 0);
        var rim = new GameObject("Rim").AddComponent<Light>();
        rim.type = LightType.Directional; rim.intensity = 1.1f; rim.color = new Color(0.75f, 0.85f, 1f);
        rim.transform.rotation = Quaternion.Euler(20, 160, 0);

        var cam = new GameObject("Cam").AddComponent<Camera>();
        cam.clearFlags = CameraClearFlags.SolidColor; cam.backgroundColor = new Color(0.18f, 0.18f, 0.2f);
        cam.fieldOfView = 35f;
        var rt = new RenderTexture(512, 512, 24) { antiAliasing = 4 };
        cam.targetTexture = rt;
        cam.transform.position = new Vector3(2.4f, 1.4f, 3.2f);
        cam.transform.LookAt(new Vector3(0, 1.0f, 0));

        var outDir = Path.GetFullPath(Path.Combine(Application.dataPath, "../Renders"));
        var shots = new (string clip, float t)[]
        {
            ("great sword idle", 0.3f), ("great sword slash", 0.45f), ("great sword high spin attack", 0.5f),
            ("great sword blocking", 0.5f), ("great sword run", 0.25f), ("great sword impact", 0.4f)
        };
        var sheet = new Texture2D(512 * 3, 512 * 2, TextureFormat.RGB24, false);
        for (int i = 0; i < shots.Length; i++)
        {
            var clip = Clip(shots[i].clip);
            if (!clip) { Debug.LogWarning("[AnimSetup] missing " + shots[i].clip); continue; }
            var graph = PlayableGraph.Create();
            var output = AnimationPlayableOutput.Create(graph, "out", animator);
            var play = AnimationClipPlayable.Create(graph, clip);
            play.SetApplyFootIK(true);
            output.SetSourcePlayable(play);
            play.SetTime(clip.length * shots[i].t);
            graph.Evaluate();
            knight.transform.position = Vector3.zero;
            // Batch mode does not re-skin meshes before a manual render, so bake the pose for the snapshot
            var baked = new System.Collections.Generic.List<GameObject>();
            foreach (var smr in knight.GetComponentsInChildren<SkinnedMeshRenderer>())
            {
                var m = new Mesh(); smr.BakeMesh(m, true);
                var go = new GameObject("baked");
                go.transform.SetPositionAndRotation(smr.transform.position, smr.transform.rotation);
                go.AddComponent<MeshFilter>().sharedMesh = m;
                go.AddComponent<MeshRenderer>().sharedMaterials = smr.sharedMaterials;
                smr.enabled = false; baked.Add(go);
            }
            cam.Render();
            foreach (var go in baked) Object.DestroyImmediate(go);
            foreach (var smr in knight.GetComponentsInChildren<SkinnedMeshRenderer>()) smr.enabled = true;
            RenderTexture.active = rt;
            sheet.ReadPixels(new Rect(0, 0, 512, 512), (i % 3) * 512, (1 - i / 3) * 512);
            graph.Destroy();
        }
        sheet.Apply();
        RenderTexture.active = null;
        File.WriteAllBytes(Path.Combine(outDir, "knight_animations.png"), sheet.EncodeToPNG());
        Debug.Log("[AnimSetup] Preview sheet written");
    }
}
