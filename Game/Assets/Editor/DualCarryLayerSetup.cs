using System.Linq;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.HighDefinition;

// Left-arm swing layer (dual mode), sword+staff dual combo, softer depth of field.
public static class DualCarryLayerSetup
{
    static AnimationClip Clip(string dir, string f) =>
        AssetDatabase.LoadAllAssetsAtPath($"Assets/Animations/{dir}/{f}.fbx").OfType<AnimationClip>().First(c => !c.name.StartsWith("__preview"));

    public static void RunBatch()
    {
        try
        {
            const string cp = "Assets/Characters/ForgottenKnight/Knight.controller";
            var ac = AssetDatabase.LoadAssetAtPath<AnimatorController>(cp);
            if (!ac.layers.Any(l => l.name == "LeftArm"))
            {
                AssetDatabase.DeleteAsset("Assets/Characters/ForgottenKnight/LeftArm.mask");
                var mask = new AvatarMask { name = "LeftArm" };
                for (int i = 0; i < (int)AvatarMaskBodyPart.LastBodyPart; i++)
                {
                    var p = (AvatarMaskBodyPart)i;
                    mask.SetHumanoidBodyPartActive(p, p == AvatarMaskBodyPart.LeftArm || p == AvatarMaskBodyPart.LeftFingers || p == AvatarMaskBodyPart.LeftHandIK);
                }
                AssetDatabase.CreateAsset(mask, "Assets/Characters/ForgottenKnight/LeftArm.mask");
                ac.AddLayer("LeftArm");
                var layers = ac.layers; var L = layers[layers.Length - 1];
                L.avatarMask = mask; L.defaultWeight = 0f; L.iKPass = true; L.blendingMode = AnimatorLayerBlendingMode.Override;
                var st = L.stateMachine.AddState("ArmSwing"); st.motion = Clip("Locomotion", "Swagger Walk");
                L.stateMachine.defaultState = st; layers[layers.Length - 1] = L; ac.layers = layers;
                EditorUtility.SetDirty(ac);
            }

            // Dual override: swagger walk + a both-weapons combo (sword slash -> staff spin sweep -> staff overhead slam)
            const string ovPath = "Assets/Characters/ForgottenKnight/DualSwagger.overrideController";
            var ov = AssetDatabase.LoadAssetAtPath<AnimatorOverrideController>(ovPath);
            var pairs = new System.Collections.Generic.List<System.Collections.Generic.KeyValuePair<AnimationClip, AnimationClip>>();
            ov.GetOverrides(pairs);
            for (int i = 0; i < pairs.Count; i++)
            {
                var k = pairs[i].Key; if (!k) continue;
                if (k.name == "Walk Forward") pairs[i] = new(k, Clip("Locomotion", "Swagger Walk"));
                else if (k.name == "great sword slash (2)") pairs[i] = new(k, Clip("Staff", "Standing Melee Attack 360 Low"));
                else if (k.name == "great sword slash (3)") pairs[i] = new(k, Clip("Staff", "Standing Melee Attack Downward"));
            }
            ov.ApplyOverrides(pairs); EditorUtility.SetDirty(ov);

            foreach (var g in AssetDatabase.FindAssets("t:VolumeProfile", new[] { "Assets/Settings" }))
            {
                var p = AssetDatabase.LoadAssetAtPath<VolumeProfile>(AssetDatabase.GUIDToAssetPath(g));
                if (p.TryGet<DepthOfField>(out var d))
                { d.nearFocusStart.Override(0f); d.nearFocusEnd.Override(0f); d.farFocusStart.Override(90f); d.farFocusEnd.Override(300f); EditorUtility.SetDirty(p); }
            }
            AssetDatabase.SaveAssets();
            Debug.Log("[DualLayer] left-arm layer, dual combo, softer DOF"); EditorApplication.Exit(0);
        }
        catch (System.Exception e) { Debug.LogError("[DualLayer] " + e); EditorApplication.Exit(1); }
    }
}
