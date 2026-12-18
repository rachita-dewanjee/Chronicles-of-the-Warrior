using System.Linq;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;

// Adds start / stop / turn-in-place states to the knight's controller (base layer). They are entered from code
// (KnightController.Locomotion) and hand back to Locomotion when done. Turn direction of the great-sword turn clips is
// read from their root rotation curves.
public static class LocomotionExtrasSetup
{
    static AnimationClip Import(string path, Avatar avatar, bool loop)
    {
        var mi = (ModelImporter)AssetImporter.GetAtPath(path);
        mi.animationType = ModelImporterAnimationType.Human; mi.avatarSetup = ModelImporterAvatarSetup.CopyFromOther; mi.sourceAvatar = avatar;
        mi.materialImportMode = ModelImporterMaterialImportMode.None;
        var clips = mi.defaultClipAnimations;
        foreach (var c in clips) { c.loopTime = loop; c.lockRootRotation = true; c.keepOriginalOrientation = true; c.lockRootHeightY = true; c.keepOriginalPositionY = true; c.keepOriginalPositionXZ = true; }
        mi.clipAnimations = clips; mi.SaveAndReimport();
        return AssetDatabase.LoadAllAssetsAtPath(path).OfType<AnimationClip>().First(c => !c.name.StartsWith("__preview"));
    }

    static float Yaw(AnimationClip c)
    {
        // net body yaw over the clip from the humanoid root rotation curves
        var b = AnimationUtility.GetCurveBindings(c);
        AnimationCurve Get(string p) => b.Where(x => x.propertyName == p).Select(x => AnimationUtility.GetEditorCurve(c, x)).FirstOrDefault();
        var qx = Get("RootQ.x"); var qy = Get("RootQ.y"); var qz = Get("RootQ.z"); var qw = Get("RootQ.w");
        if (qy == null) return 0f;
        Quaternion Q(float t) => new Quaternion(qx.Evaluate(t), qy.Evaluate(t), qz.Evaluate(t), qw.Evaluate(t));
        var a = Q(0f) * Vector3.forward; var e = Q(c.length) * Vector3.forward;
        return Vector3.SignedAngle(new Vector3(a.x, 0, a.z), new Vector3(e.x, 0, e.z), Vector3.up);
    }

    public static void RunBatch()
    {
        try
        {
            var avatar = AssetDatabase.LoadAllAssetsAtPath("Assets/Animations/GreatSword/X Bot.fbx").OfType<Avatar>().First();
            var start = Import("Assets/Animations/Locomotion/Start Walking.fbx", avatar, false);
            var stop = Import("Assets/Animations/Locomotion/Stop Walking.fbx", avatar, false);
            AnimationClip Load(string f) => AssetDatabase.LoadAllAssetsAtPath($"Assets/Animations/GreatSword/{f}.fbx").OfType<AnimationClip>().First(c => !c.name.StartsWith("__preview"));
            var t1 = Load("great sword turn"); var t2 = Load("great sword turn (2)");
            float y1 = Yaw(t1), y2 = Yaw(t2);
            var left = y1 < y2 ? t1 : t2; var right = y1 < y2 ? t2 : t1;
            Debug.Log($"[Loco] turn yaw: '{t1.name}'={y1:0} '{t2.name}'={y2:0} -> left='{left.name}' right='{right.name}'");

            var ac = AssetDatabase.LoadAssetAtPath<AnimatorController>("Assets/Characters/ForgottenKnight/Knight.controller");
            var sm = ac.layers[0].stateMachine;
            void Ensure(string n, Motion m)
            {
                var st = sm.states.Select(s => s.state).FirstOrDefault(s => s.name == n) ?? sm.AddState(n, new Vector3(600, sm.states.Length * 60, 0));
                st.motion = m; st.writeDefaultValues = true;
            }
            Ensure("WalkStart", start); Ensure("WalkStop", stop); Ensure("TurnLeft", left); Ensure("TurnRight", right);
            EditorUtility.SetDirty(ac); AssetDatabase.SaveAssets();
            Debug.Log($"[Loco] states added; start {start.length:0.00}s stop {stop.length:0.00}s turns {left.length:0.00}/{right.length:0.00}s");
            EditorApplication.Exit(0);
        }
        catch (System.Exception e) { Debug.LogError("[Loco] " + e); EditorApplication.Exit(1); }
    }
}
