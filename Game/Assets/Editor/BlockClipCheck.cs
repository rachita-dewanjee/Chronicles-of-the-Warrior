using System.Linq;
using UnityEditor;
using UnityEngine;

// Prints hip height (crouch) and hand height for each candidate block clip, sampled on X Bot.
public static class BlockClipCheck
{
    public static void RunBatch()
    {
        var xbot = (GameObject)Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Animations/GreatSword/X Bot.fbx"));
        var an = xbot.GetComponent<Animator>(); var hips = an.GetBoneTransform(HumanBodyBones.Hips); var hand = an.GetBoneTransform(HumanBodyBones.RightHand);
        float stand = hips.position.y;
        foreach (var f in new[] { "GreatSword/great sword blocking", "GreatSword/great sword blocking (2)", "GreatSword/great sword blocking (3)", "GreatSword/great sword idle", "GreatSword/great sword impact", "SwordShield/sword and shield block", "SwordShield/sword and shield block idle", "SwordShield/sword and shield block (2)" })
        {
            var clip = AssetDatabase.LoadAllAssetsAtPath($"Assets/Animations/{f}.fbx").OfType<AnimationClip>().FirstOrDefault(c => !c.name.StartsWith("__preview"));
            if (!clip) { Debug.Log($"[Block] {f}: missing"); continue; }
            foreach (var t in new[] { 0.2f, 0.5f })
            {
                clip.SampleAnimation(xbot, clip.length * t);
                Debug.Log($"[Block] {f} @{t}: hips {hips.position.y / stand:0.00} hand y {hand.position.y:0.00} fwd {hand.position.z:0.00} len {clip.length:0.0}s");
            }
        }
        EditorApplication.Exit(0);
    }
}
