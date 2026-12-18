using System.Linq;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.HighDefinition;

// Sun lens-flare rings, straighter cape, upright standing idle.
public static class HdrpPolish
{
    public static void RunBatch()
    {
        try
        {
            // 1. Screen-space lens flare: halo rings + ghosts + streaks from the sun
            foreach (var g in AssetDatabase.FindAssets("t:VolumeProfile", new[] { "Assets/Settings" }))
            {
                var p = AssetDatabase.LoadAssetAtPath<VolumeProfile>(AssetDatabase.GUIDToAssetPath(g));
                if (!p.TryGet<ScreenSpaceLensFlare>(out var lf)) lf = p.Add<ScreenSpaceLensFlare>(true);
                lf.intensity.Override(0.8f);
                EditorUtility.SetDirty(p);
            }

            // 2. Cape: stiffer spring, gentle wind
            const string kp = "Assets/Characters/ForgottenKnight/ForgottenKnight.prefab";
            var root = PrefabUtility.LoadPrefabContents(kp);
            var cape = root.GetComponent<CapeSpring>();
            if (cape) { cape.stiffness = 0.32f; cape.damping = 0.2f; cape.ambientWind = new Vector3(0.1f, 0f, 0.05f); cape.windFromMotion = 0.55f; }
            PrefabUtility.SaveAsPrefabAsset(root, kp); PrefabUtility.UnloadPrefabContents(root);

            // 3. Upright standing idle for the legs (the guard layer keeps the two-handed sword pose)
            var ctrl = AssetDatabase.LoadAssetAtPath<AnimatorController>("Assets/Characters/ForgottenKnight/Knight.controller");
            var upright = AssetDatabase.LoadAllAssetsAtPath("Assets/Animations/GreatSword/great sword idle (5).fbx").OfType<AnimationClip>().First(c => !c.name.StartsWith("__preview"));
            var loco = ctrl.layers[0].stateMachine.states.First(s => s.state.name == "Locomotion").state;
            if (loco.motion is BlendTree bt)
            {
                var ch = bt.children; ch[0].motion = upright; bt.children = ch; EditorUtility.SetDirty(bt);
            }
            EditorUtility.SetDirty(ctrl); AssetDatabase.SaveAssets();
            Debug.Log("[Polish] lens flare, cape, upright idle"); EditorApplication.Exit(0);
        }
        catch (System.Exception e) { Debug.LogError("[Polish] " + e); EditorApplication.Exit(1); }
    }
}
