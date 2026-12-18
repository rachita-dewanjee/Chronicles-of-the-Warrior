using System.Linq;
using UnityEditor;
using UnityEngine;

// Imports the swagger walk + cocky idle as looping Humanoid clips and builds the dual-mode (key 3) override controller.
public static class DualSwaggerSetup
{
    const string Loco = "Assets/Animations/Locomotion";

    static AnimationClip Import(string file, Avatar avatar)
    {
        var path = $"{Loco}/{file}.fbx";
        var mi = (ModelImporter)AssetImporter.GetAtPath(path);
        mi.animationType = ModelImporterAnimationType.Human; mi.avatarSetup = ModelImporterAvatarSetup.CopyFromOther; mi.sourceAvatar = avatar;
        mi.materialImportMode = ModelImporterMaterialImportMode.None;
        var clips = mi.defaultClipAnimations;
        foreach (var c in clips) { c.name = file; c.loopTime = true; c.loopPose = true; c.lockRootRotation = true; c.keepOriginalOrientation = true; c.lockRootHeightY = true; c.keepOriginalPositionY = true; }
        mi.clipAnimations = clips; mi.SaveAndReimport();
        return AssetDatabase.LoadAllAssetsAtPath(path).OfType<AnimationClip>().First(c => !c.name.StartsWith("__preview"));
    }

    public static void RunBatch()
    {
        try
        {
            var avatar = AssetDatabase.LoadAllAssetsAtPath("Assets/Animations/GreatSword/X Bot.fbx").OfType<Avatar>().First();
            var walk = Import("Swagger Walk", avatar); var idle = Import("Being Cocky", avatar);
            var baseCtrl = AssetDatabase.LoadAssetAtPath<RuntimeAnimatorController>("Assets/Characters/ForgottenKnight/Knight.controller");
            const string ovPath = "Assets/Characters/ForgottenKnight/DualSwagger.overrideController";
            AssetDatabase.DeleteAsset(ovPath);
            var ov = new AnimatorOverrideController(baseCtrl) { name = "DualSwagger" };
            var pairs = new System.Collections.Generic.List<System.Collections.Generic.KeyValuePair<AnimationClip, AnimationClip>>();
            ov.GetOverrides(pairs);
            for (int i = 0; i < pairs.Count; i++)
            {
                var k = pairs[i].Key; if (!k) continue;
                if (k.name == "Walk Forward") pairs[i] = new(k, walk);
                // idle stays the upright great-sword stance ("Being Cocky" leaned back too far)
            }
            ov.ApplyOverrides(pairs); AssetDatabase.CreateAsset(ov, ovPath);

            const string kp = "Assets/Characters/ForgottenKnight/ForgottenKnight.prefab";
            var root = PrefabUtility.LoadPrefabContents(kp);
            root.GetComponent<KnightController>().dualController = ov;
            PrefabUtility.SaveAsPrefabAsset(root, kp); PrefabUtility.UnloadPrefabContents(root);
            AssetDatabase.SaveAssets();
            Debug.Log("[Dual] swagger walk + cocky idle override ready"); EditorApplication.Exit(0);
        }
        catch (System.Exception e) { Debug.LogError("[Dual] " + e); EditorApplication.Exit(1); }
    }
}
