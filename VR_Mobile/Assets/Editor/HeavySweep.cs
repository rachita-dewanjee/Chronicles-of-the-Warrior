using System.Linq; using UnityEditor; using UnityEditor.Animations; using UnityEngine;
// Heavy (fire) attack: a wide horizontal sweep instead of the cramped overhead chop.
public static class HeavySweep
{
    public static void RunBatch()
    {
        var path = AssetDatabase.FindAssets("Standing Melee Attack Horizontal t:Model").Select(AssetDatabase.GUIDToAssetPath).FirstOrDefault();
        var clip = path == null ? null : AssetDatabase.LoadAllAssetsAtPath(path).OfType<AnimationClip>().FirstOrDefault(c => !c.name.StartsWith("__preview"));
        Debug.Log($"[Heavy] clip {(clip ? clip.name + " human " + clip.isHumanMotion + " len " + clip.length : "none")} at {path}");
        if (!clip) { EditorApplication.Exit(1); return; }
        foreach (var g in AssetDatabase.FindAssets("t:AnimatorController"))
        {
            var ac = AssetDatabase.LoadAssetAtPath<AnimatorController>(AssetDatabase.GUIDToAssetPath(g));
            if (ac.name == "DarkKnight") { var orig = AssetDatabase.FindAssets("sword and shield attack t:Model").Select(AssetDatabase.GUIDToAssetPath).SelectMany(pp => AssetDatabase.LoadAllAssetsAtPath(pp).OfType<AnimationClip>()).FirstOrDefault(x => x.name == "sword and shield attack");
                foreach (var l in ac.layers) foreach (var s in All(l.stateMachine)) if (s.name == "Heavy" && orig) { s.motion = orig; EditorUtility.SetDirty(ac); Debug.Log($"[Heavy] boss restored {orig.name}"); } continue; }   // boss keeps its own
            foreach (var l in ac.layers) foreach (var s in All(l.stateMachine))
                if (s.name == "Heavy") { Debug.Log($"[Heavy] {ac.name}: {(s.motion ? s.motion.name : "-")} -> {clip.name}"); s.motion = clip; s.speed = 1.35f; EditorUtility.SetDirty(ac); }
        }
        AssetDatabase.SaveAssets(); EditorApplication.Exit(0);
    }
    static System.Collections.Generic.IEnumerable<AnimatorState> All(AnimatorStateMachine sm)
    { foreach (var s in sm.states) yield return s.state; foreach (var c in sm.stateMachines) foreach (var s in All(c.stateMachine)) yield return s; }
}
