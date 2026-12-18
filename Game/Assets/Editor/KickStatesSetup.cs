using System.Linq;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;

// Adds martial-arts kick states (EEJANAI "Free Those Who Fighter Animations") to the knight controller: Kick1-5.
public static class KickStatesSetup
{
    public static void RunBatch()
    {
        const string dir = "Assets/EEJANAI_Team/FreeFighterAnimations/Animations/";
        var ctl = AssetDatabase.LoadAssetAtPath<AnimatorController>("Assets/Characters/ForgottenKnight/Knight.controller");
        var sm = ctl.layers[0].stateMachine; var loco = sm.states.First(s => s.state.name == "Locomotion").state;
        string[] clips = { "cressent kick", "axe kick", "spinning axe kick", "jumping side kick", "back kick", "charge fist", "jumping uppercut", "webster side kick" };
        for (int i = 0; i < clips.Length; i++)
        {
            var clip = AssetDatabase.LoadAssetAtPath<AnimationClip>(dir + clips[i] + ".anim"); var name = "Kick" + (i + 1);
            var st = sm.states.Select(s => s.state).FirstOrDefault(s => s.name == name) ?? sm.AddState(name, new Vector3(800, i * 50, 0));
            st.motion = clip; st.writeDefaultValues = true;
            if (st.transitions.Length == 0) { var tr = st.AddTransition(loco); tr.hasExitTime = true; tr.exitTime = 0.92f; tr.duration = 0.2f; }
            Debug.Log($"[Kick] {name} = {clips[i]} ({(clip ? clip.length.ToString("0.00") + "s human=" + clip.humanMotion : "MISSING")})");
        }
        {   // armed knight kicks (Mixamo sword packs): sword stays in hand, weighty boot to the chest
            var armed = new[] { ("Kick9", "Assets/Animations/SwordShield/sword and shield kick.fbx"), ("Kick10", "Assets/Animations/GreatSword/great sword kick.fbx"), ("Kick11", "Assets/Animations/GreatSword/great sword kick (2).fbx") };
            for (int i = 0; i < armed.Length; i++)
            {
                var clip = AssetDatabase.LoadAllAssetsAtPath(armed[i].Item2).OfType<AnimationClip>().First(c => !c.name.StartsWith("__preview"));
                var st = sm.states.Select(s => s.state).FirstOrDefault(s => s.name == armed[i].Item1) ?? sm.AddState(armed[i].Item1, new Vector3(1050, i * 50, 0));
                st.motion = clip; st.writeDefaultValues = true; st.speed = 1.15f;
                if (st.transitions.Length == 0) { var tr = st.AddTransition(loco); tr.hasExitTime = true; tr.exitTime = 0.9f; tr.duration = 0.22f; }
                Debug.Log($"[Kick] {armed[i].Item1} = {clip.name} ({clip.length:0.00}s)");
            }
        }
        {   // the Dark Knight's leaping overhead strike, for the knight's jump slam (G)
            var leap = AssetDatabase.LoadAllAssetsAtPath("Assets/Animations/SwordShield/sword and shield attack.fbx").OfType<AnimationClip>().First(c => !c.name.StartsWith("__preview"));
            var st = sm.states.Select(s => s.state).FirstOrDefault(s => s.name == "LeapStrike") ?? sm.AddState("LeapStrike", new Vector3(800, 400, 0));
            st.motion = leap; st.writeDefaultValues = true;
            if (st.transitions.Length == 0) { var tr = st.AddTransition(loco); tr.hasExitTime = true; tr.exitTime = 0.95f; tr.duration = 0.2f; }
            Debug.Log($"[Kick] LeapStrike = {leap.name} ({leap.length:0.00}s)");
        }
        {   // backward jump (DoubleL RPG pack) for the acrobatic back-jump (Left Alt)
            var bj = AssetDatabase.FindAssets("OneHand_Up_Jump_B t:AnimationClip", new[] { "Assets/DoubleL" }).Select(AssetDatabase.GUIDToAssetPath).Where(p => p.EndsWith("OneHand_Up_Jump_B_InPlace.anim")).Select(AssetDatabase.LoadAssetAtPath<AnimationClip>).FirstOrDefault();
            var st = sm.states.Select(s => s.state).FirstOrDefault(s => s.name == "BackJump") ?? sm.AddState("BackJump", new Vector3(800, 460, 0));
            st.motion = bj; st.writeDefaultValues = true; st.speed = 1.3f;
            if (st.transitions.Length == 0) { var tr = st.AddTransition(loco); tr.hasExitTime = true; tr.exitTime = 0.9f; tr.duration = 0.15f; }
            Debug.Log($"[Kick] BackJump = {(bj ? bj.name : "MISSING")}");
        }
        EditorUtility.SetDirty(ctl); AssetDatabase.SaveAssets(); EditorApplication.Exit(0);
    }
}
