using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.SceneManagement;
using UnityEngine;

// Builds the knight's Animator Controller from the Great Sword Pack, wires the prefab and creates a test scene.
// Menu: Tools/Characters/Build Knight Animator. Batch: -executeMethod KnightAnimatorBuilder.RunBatch
public static class KnightAnimatorBuilder
{
    const string AnimDir = "Assets/Animations/GreatSword";
    const string ControllerPath = "Assets/Characters/ForgottenKnight/Knight.controller";
    const string PrefabPath = "Assets/Characters/ForgottenKnight/ForgottenKnight.prefab";
    const string ScenePath = "Assets/Scenes/KnightCombatTest.unity";

    static AnimationClip Clip(string file)
    {
        var c = AssetDatabase.LoadAllAssetsAtPath($"{AnimDir}/{file}.fbx")
            .Concat(AssetDatabase.LoadAllAssetsAtPath($"{MixamoAnimationSetup.LocoDir}/{file}.fbx"))
            .Concat(AssetDatabase.LoadAllAssetsAtPath($"{MixamoAnimationSetup.StaffDir}/{file}.fbx")).OfType<AnimationClip>()
            .FirstOrDefault(x => !x.name.StartsWith("__preview"));
        if (!c) Debug.LogWarning("[AnimBuilder] missing clip " + file);
        return c;
    }

    [MenuItem("Tools/Characters/Build Knight Animator")]
    public static void Run()
    {
        var controller = BuildController();
        WirePrefab(controller);
        BuildScene();
        AssetDatabase.SaveAssets();
        Debug.Log("[AnimBuilder] Done");
    }

    public static void RunBatch()
    {
        try { Run(); EditorApplication.Exit(0); }
        catch (System.Exception e) { Debug.LogError("[AnimBuilder] " + e); EditorApplication.Exit(1); }
    }

    static AnimatorController BuildController()
    {
        AssetDatabase.DeleteAsset(ControllerPath);
        var ac = AnimatorController.CreateAnimatorControllerAtPath(ControllerPath);
        ac.AddParameter("Speed", AnimatorControllerParameterType.Float);
        ac.AddParameter("MoveX", AnimatorControllerParameterType.Float);
        ac.AddParameter("MoveY", AnimatorControllerParameterType.Float);
        ac.AddParameter("Block", AnimatorControllerParameterType.Bool);
        var sm = ac.layers[0].stateMachine;

        // Locomotion: idle -> walk -> run
        var loco = sm.AddState("Locomotion");
        var tree1 = new BlendTree { name = "Locomotion", blendParameter = "Speed", blendType = BlendTreeType.Simple1D, hideFlags = HideFlags.HideInHierarchy };
        AssetDatabase.AddObjectToAsset(tree1, ac);
        tree1.useAutomaticThresholds = false;
        tree1.AddChild(Clip("great sword idle"), 0f);
        tree1.AddChild(Clip("Walk Forward"), 0.5f);   // natural legs; the upper-body layer holds the sword guard
        tree1.AddChild(Clip("Run Forward"), 1f);
        loco.motion = tree1;
        sm.defaultState = loco;

        // Strafe: classify walk/strafe clips by their root-motion direction
        var strafe = sm.AddState("Strafe");
        var tree2 = new BlendTree { name = "Strafe", blendType = BlendTreeType.FreeformDirectional2D, blendParameter = "MoveX", blendParameterY = "MoveY", hideFlags = HideFlags.HideInHierarchy };
        AssetDatabase.AddObjectToAsset(tree2, ac);
        tree2.AddChild(Clip("great sword idle"), Vector2.zero);
        var used = new List<Vector2>();
        foreach (var name in new[] { "Walk Forward", "Walk Backward", "great sword strafe", "great sword strafe (2)", "great sword strafe (3)", "great sword strafe (4)" })
        {
            var c = Clip(name); if (!c) continue;
            var v = c.averageSpeed; var dir = new Vector2(v.x, v.z);
            if (dir.magnitude < 0.2f) { Debug.Log($"[AnimBuilder] {name} has no travel, skipped"); continue; }
            dir.Normalize();
            if (used.Any(u => Vector2.Dot(u, dir) > 0.9f)) continue;
            used.Add(dir);
            tree2.AddChild(c, dir);
            Debug.Log($"[AnimBuilder] strafe {name} -> {dir}");
        }
        strafe.motion = tree2;

        AnimatorState Add(string state, string clip)
        {
            var s = sm.AddState(state); s.motion = Clip(clip); return s;
        }
        var actions = new[]
        {
            Add("Light1", "great sword slash"), Add("Light2", "great sword slash (2)"), Add("Light3", "great sword slash (3)"),
            Add("Heavy", "great sword high spin attack"), Add("SprintAttack", "great sword slide attack"),
            Add("Hit", "great sword impact"),
            Add("Special", "great sword power up"),
            Add("Spin", "Standing Melee Attack 360 High"),   // R: looping spin (staff overrides with the low 360 sweep)   // sword special; the staff overrides it with the staff-tip spin
        };
        // Fallback exit so a finished action never freezes on its last frame
        foreach (var s in actions)
        {
            var t = s.AddTransition(loco); t.hasExitTime = true; t.exitTime = 0.98f; t.duration = 0.15f;
        }
        var block = Add("Block", "great sword blocking");
        var blockHit = Add("BlockHit", "great sword blocking (2)");
        var bh = blockHit.AddTransition(block); bh.hasExitTime = true; bh.exitTime = 0.85f; bh.duration = 0.1f;
        foreach (var from in new[] { loco, strafe })
        {
            var t = from.AddTransition(block); t.hasExitTime = false; t.duration = 0.12f;
            t.AddCondition(AnimatorConditionMode.If, 0, "Block");
        }
        var back = block.AddTransition(loco); back.hasExitTime = false; back.duration = 0.15f;
        back.AddCondition(AnimatorConditionMode.IfNot, 0, "Block");
        Add("Death", "two handed sword death");

        // Upper-body layer: two-handed sword guard over the natural walk/run legs.
        // Its weight is driven by KnightController (1 while moving/idle, 0 during attacks, block, hits, death).
        AssetDatabase.DeleteAsset("Assets/Characters/ForgottenKnight/UpperBody.mask");
        var mask = new AvatarMask { name = "UpperBody" };
        for (int i = 0; i < (int)AvatarMaskBodyPart.LastBodyPart; i++)
        {
            var part = (AvatarMaskBodyPart)i;
            bool upper = part == AvatarMaskBodyPart.Body || part == AvatarMaskBodyPart.Head
                || part == AvatarMaskBodyPart.LeftArm || part == AvatarMaskBodyPart.RightArm
                || part == AvatarMaskBodyPart.LeftFingers || part == AvatarMaskBodyPart.RightFingers
                || part == AvatarMaskBodyPart.LeftHandIK || part == AvatarMaskBodyPart.RightHandIK;
            mask.SetHumanoidBodyPartActive(part, upper);
        }
        AssetDatabase.CreateAsset(mask, "Assets/Characters/ForgottenKnight/UpperBody.mask");
        ac.AddLayer("UpperBody");
        var layers = ac.layers;
        layers[1].avatarMask = mask;
        layers[1].defaultWeight = 1f;
        layers[1].iKPass = true;           // OnAnimatorIK puts the left hand on the grip
        layers[0].iKPass = true;           // base layer owns the legs: needed for stirrup foot IK while riding
        layers[1].blendingMode = AnimatorLayerBlendingMode.Override;
        var guard = layers[1].stateMachine.AddState("Guard");
        guard.motion = Clip("great sword idle (2)");   // two-handed diagonal ready guard (chosen from the stance contact sheet)
        layers[1].stateMachine.defaultState = guard;
        ac.layers = layers;
        EditorUtility.SetDirty(ac);
        return ac;
    }

    static void WirePrefab(AnimatorController ac)
    {
        var root = PrefabUtility.LoadPrefabContents(PrefabPath);
        var anim = root.GetComponent<Animator>();
        anim.runtimeAnimatorController = ac;
        anim.applyRootMotion = true;
        anim.cullingMode = AnimatorCullingMode.AlwaysAnimate;
        var cc = root.GetComponent<CharacterController>();
        if (!cc) cc = root.AddComponent<CharacterController>();
        cc.height = 1.85f; cc.radius = 0.35f; cc.center = new Vector3(0, 0.93f, 0); cc.stepOffset = 0.35f; cc.skinWidth = 0.03f;
        if (!root.GetComponent<KnightInput>()) root.AddComponent<KnightInput>();
        if (!root.GetComponent<KnightController>()) root.AddComponent<KnightController>();
        PrefabUtility.SaveAsPrefabAsset(root, PrefabPath);
        PrefabUtility.UnloadPrefabContents(root);
    }

    static void BuildScene()
    {
        if (System.IO.File.Exists(ScenePath)) return;   // keep the existing test scene (and any edits) on rebuilds
        if (!AssetDatabase.IsValidFolder("Assets/Scenes")) AssetDatabase.CreateFolder("Assets", "Scenes");
        var scene = EditorSceneManager.NewScene(NewSceneSetup.DefaultGameObjects, NewSceneMode.Single);
        var oldCam = Camera.main; // reuse default camera

        var ground = GameObject.CreatePrimitive(PrimitiveType.Plane);
        ground.name = "Ground"; ground.transform.localScale = new Vector3(6, 1, 6);
        var gm = new Material(Shader.Find("Universal Render Pipeline/Lit")) { color = new Color(0.32f, 0.3f, 0.27f) };
        AssetDatabase.CreateAsset(gm, "Assets/Scenes/KnightTestGround.mat");
        ground.GetComponent<Renderer>().sharedMaterial = gm;

        var knight = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath));
        knight.transform.position = Vector3.zero;

        oldCam.name = "Main Camera";
        var tpc = oldCam.gameObject.AddComponent<ThirdPersonCamera>();
        tpc.target = knight.transform; tpc.input = knight.GetComponent<KnightInput>();
        oldCam.nearClipPlane = 0.05f; oldCam.fieldOfView = 55f;
        knight.GetComponent<KnightController>().cam = tpc;

        var dm = new Material(Shader.Find("Universal Render Pipeline/Lit")) { color = new Color(0.55f, 0.42f, 0.28f) };
        AssetDatabase.CreateAsset(dm, "Assets/Scenes/KnightTestDummy.mat");
        for (int i = 0; i < 3; i++)
        {
            var d = GameObject.CreatePrimitive(PrimitiveType.Capsule);
            d.name = "Training Dummy " + (i + 1);
            d.transform.position = new Vector3(-3f + i * 3f, 1f, 4f);
            d.GetComponent<Renderer>().sharedMaterial = dm;
            d.AddComponent<TrainingDummy>();
        }
        EditorSceneManager.SaveScene(scene, ScenePath);
    }
}
