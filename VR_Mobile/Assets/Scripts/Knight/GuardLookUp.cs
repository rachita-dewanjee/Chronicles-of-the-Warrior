using UnityEngine;

// Overhead guard layer: leans the torso back, tips the head up and raises both arms so the crossed sword + staff meet a
// blow coming from above. Runs after the animator and before CharacterForm copies the pose onto the samurai.
[DefaultExecutionOrder(400)]
public class GuardLookUp : MonoBehaviour
{
    [Range(0, 1)] public float weight;
    Animator anim;
    void Awake() { anim = GetComponent<Animator>(); }

    void Rot(HumanBodyBones b, Vector3 axis, float deg) { var t = anim.GetBoneTransform(b); if (t) t.rotation = Quaternion.AngleAxis(deg * weight, axis) * t.rotation; }

    void LateUpdate()
    {
        if (weight <= 0.001f || !anim) return;
        var r = transform.right;
        Rot(HumanBodyBones.Spine, r, -10f); Rot(HumanBodyBones.Chest, r, -14f);          // lean back
        Rot(HumanBodyBones.Neck, r, -12f); Rot(HumanBodyBones.Head, r, -22f);            // look up at him
        Rot(HumanBodyBones.RightUpperArm, r, -55f); Rot(HumanBodyBones.LeftUpperArm, r, -55f);   // arms up: guard overhead
        Rot(HumanBodyBones.RightLowerArm, r, -20f); Rot(HumanBodyBones.LeftLowerArm, r, -20f);
    }
}
