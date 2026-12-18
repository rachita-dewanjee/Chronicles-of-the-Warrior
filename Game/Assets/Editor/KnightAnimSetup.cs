using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;

// Knight move-set from the free DoubleL "RPG Animations Pack": one-handed sword combos, idle, block and hit reactions
// replace the Mixamo great-sword clips via an override controller (Resources/KnightMoves), loaded by KnightController.
public static class KnightAnimSetup
{
    public static void RunBatch()
    {
        var all = AssetDatabase.FindAssets("t:AnimationClip", new[] { "Assets/DoubleL" }).Select(AssetDatabase.GUIDToAssetPath)
                   .Where(p => p.EndsWith(".anim")).ToDictionary(p => System.IO.Path.GetFileNameWithoutExtension(p), p => p);
        AnimationClip C(string n) => all.TryGetValue(n, out var p) ? AssetDatabase.LoadAssetAtPath<AnimationClip>(p) : null;
        var ctl = AssetDatabase.LoadAssetAtPath<AnimatorController>("Assets/Characters/ForgottenKnight/Knight.controller");
        var map = new Dictionary<string, string> {
            { "Light1", "OneHand_Up_Attack_1" }, { "Light2", "OneHand_Up_Attack_2" }, { "Light3", "OneHand_Up_Attack_3" },
            { "Heavy", "OneHand_Up_Attack_B_3" }, { "SprintAttack", "OneHand_Up_Attack_B_1" }, { "Special", "OneHand_Up_Attack_B_2" },
            { "Hit", "Hit_F_1" }, { "BlockHit", "OneHand_Up_Shield_Block_Hit_1" }, { "Block", "OneHand_Up_Shield_Block_Idle" } };   // idle/guard keep the upright two-handed great-sword stance
        var stateClip = new Dictionary<AnimationClip, string>();
        foreach (var layer in ctl.layers)
            foreach (var s in layer.stateMachine.states)
            {
                if (s.state.motion is AnimationClip ac) stateClip[ac] = s.state.name;
                else if (s.state.motion is BlendTree bt) foreach (var ch in bt.children) if (ch.motion is AnimationClip bc && bc.name.ToLower().Contains("idle")) stateClip[bc] = "Idle";
            }
        var ov = new AnimatorOverrideController(ctl) { name = "KnightMoves" };
        var pairs = new List<KeyValuePair<AnimationClip, AnimationClip>>(); ov.GetOverrides(pairs); int n = 0;
        for (int i = 0; i < pairs.Count; i++)
        {
            if (!stateClip.TryGetValue(pairs[i].Key, out var st) || !map.TryGetValue(st, out var pick) || !C(pick)) continue;
            pairs[i] = new KeyValuePair<AnimationClip, AnimationClip>(pairs[i].Key, C(pick)); n++;
            Debug.Log($"[KnightAnim] {st} -> {pick} ({C(pick).length:0.00}s human={C(pick).humanMotion})");
        }
        ov.ApplyOverrides(pairs);
        AssetDatabase.DeleteAsset("Assets/Resources/KnightMoves.overrideController"); AssetDatabase.CreateAsset(ov, "Assets/Resources/KnightMoves.overrideController");
        AssetDatabase.SaveAssets(); Debug.Log($"[KnightAnim] {n} clips"); EditorApplication.Exit(0);
    }
}
