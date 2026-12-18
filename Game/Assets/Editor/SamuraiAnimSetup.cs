using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;

// Samurai move-set from the free EEJANAI "Free Sword Animation" pack: an override of the knight's controller
// (battle stance idle, slash1-9 for the combo / heavy / special attacks), swapped in at runtime when he transforms.
public static class SamuraiAnimSetup
{
    const string Pack = "Assets/EEJANAI_Team/FreeSwordAnimations/Animations/";
    public static void RunBatch()
    {
        AnimationClip C(string n) => AssetDatabase.LoadAssetAtPath<AnimationClip>(Pack + n + ".anim");
        var ctl = AssetDatabase.LoadAssetAtPath<AnimatorController>("Assets/Characters/ForgottenKnight/Knight.controller");
        var map = new Dictionary<string, string> {   // state -> pack clip
            { "Light1", "slash1" }, { "Light2", "slash2" }, { "Light3", "slash3" }, { "Heavy", "slash5" },
            { "Special", "slash7" }, { "SprintAttack", "slash4" }, { "Sprint Attack", "slash4" }, { "Spin", "slash9" }, { "Guard", "battle stance" }, { "Block", "deffensive stance" }, { "Hit", "damaged (tired) stance" } };
        var ov = new AnimatorOverrideController(ctl) { name = "Samurai" };
        var pairs = new List<KeyValuePair<AnimationClip, AnimationClip>>(); ov.GetOverrides(pairs);
        var stateClip = new Dictionary<AnimationClip, string>();
        foreach (var layer in ctl.layers)
            foreach (var s in layer.stateMachine.states)
            {
                Debug.Log($"[SamAnim] {layer.name}/{s.state.name}: {(s.state.motion ? s.state.motion.name : "-")}");
                if (s.state.motion is AnimationClip ac) stateClip[ac] = s.state.name;
                else if (s.state.motion is BlendTree bt) foreach (var ch in bt.children) if (ch.motion is AnimationClip bc && bc.name.ToLower().Contains("idle")) stateClip[bc] = "Idle";
            }
        int n = 0;
        for (int i = 0; i < pairs.Count; i++)
        {
            var k = pairs[i].Key; if (!stateClip.TryGetValue(k, out var st)) continue;
            string pick = map.TryGetValue(st, out var m) ? m : st == "Idle" || k.name.ToLower().Contains("great sword idle") ? "battle stance" : null;
            if (pick == null || !C(pick)) continue;
            pairs[i] = new KeyValuePair<AnimationClip, AnimationClip>(k, C(pick)); n++;
            Debug.Log($"[SamAnim] {st} ({k.name}) -> {pick} ({C(pick).length:0.00}s, human={C(pick).humanMotion})");
        }
        ov.ApplyOverrides(pairs);
        System.IO.Directory.CreateDirectory("Assets/Resources"); const string path = "Assets/Resources/SamuraiMoves.overrideController";
        AssetDatabase.DeleteAsset(path); AssetDatabase.CreateAsset(ov, path); AssetDatabase.SaveAssets();
        Debug.Log($"[SamAnim] override with {n} clips"); EditorApplication.Exit(0);
    }
}
