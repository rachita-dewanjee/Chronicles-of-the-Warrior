using UnityEngine;

// H near the horse: mount / dismount. While riding, the knight is parented to a saddle anchor,
// his own controller is paused, the horse takes the player's input, and leg IK puts his feet in the stirrups.
[RequireComponent(typeof(KnightController))]
public class KnightRiding : MonoBehaviour
{
    public float mountRange = 3.5f;
    public float hipToRoot = 0.8f;          // knight root sits this far below the saddle so the hips rest on it
    public float stirrupDrop = 0.8f, stirrupWidth = 0.32f, ridingCamDistance = 5.5f;
    public bool IsRiding { get; private set; }

    KnightInput input; KnightController kc; CharacterController cc; Animator anim;
    HorseFollow horse; Transform saddle; float camDistance;

    void Awake()
    {
        input = GetComponent<KnightInput>(); kc = GetComponent<KnightController>();
        cc = GetComponent<CharacterController>(); anim = GetComponent<Animator>();
    }

    void Update()
    {
        if (!input.MountPressed || MountedCombat.Active) return;   // the charge duel decides when he leaves the saddle
        if (IsRiding) Dismount();
        else
        {
            if (!horse) horse = FindAnyObjectByType<HorseFollow>();
            if (horse && Vector3.Distance(transform.position, horse.transform.position) <= mountRange + 1.5f) Mount();
        }
    }

    public void Mount(HorseFollow h) { horse = h; Mount(); }
    void Mount()
    {
        if (!saddle)
        {
            // Saddle anchor from the horse's mesh bounds: centre of the back, ~62% of its height
            var b = new Bounds(horse.transform.position, Vector3.zero);
            foreach (var r in horse.GetComponentsInChildren<Renderer>()) b.Encapsulate(r.bounds);
            saddle = new GameObject("Saddle").transform; saddle.SetParent(horse.transform, false);
            saddle.position = new Vector3(b.center.x, b.min.y + b.size.y * 0.62f, b.center.z) - horse.transform.forward * b.extents.z * 0.08f;
            saddle.rotation = horse.transform.rotation;
        }
        IsRiding = true;
        kc.enabled = false; cc.enabled = false;
        anim.applyRootMotion = false; anim.speed = 1f;
        anim.SetFloat("Speed", 0f); if (anim.layerCount > 1) anim.SetLayerWeight(1, 1f);
        anim.CrossFadeInFixedTime("Locomotion", 0.2f);
        // Keep world scale (the horse model is scaled), then seat the hips on the saddle
        transform.SetParent(saddle, true);
        transform.SetPositionAndRotation(saddle.position - Vector3.up * hipToRoot, saddle.rotation);
        horse.ridden = true; horse.rider = input; horse.riderCam = kc.cam;
        if (kc.cam) { camDistance = kc.cam.distance; kc.cam.distance = ridingCamDistance; }
    }

    public void Dismount()
    {
        IsRiding = false;
        var side = horse.transform.position - horse.transform.right * 1.4f;
        transform.SetParent(null, true);
        if (Physics.Raycast(side + Vector3.up * 3f, Vector3.down, out var hit, 10f, ~0, QueryTriggerInteraction.Ignore)) side.y = hit.point.y;
        transform.SetPositionAndRotation(side, Quaternion.LookRotation(horse.transform.forward));
        horse.ridden = false;
        cc.enabled = true; kc.enabled = true; anim.applyRootMotion = true;
        if (kc.cam) kc.cam.distance = camDistance;
    }

    // seated pose (no riding clip in the project): thighs forward and apart, shins down the horse's flanks, hips on the saddle.
    // swing >= 0: one-handed naginata sweep, right arm drops low and out toward swingSide (+1 right, -1 left).
    [HideInInspector] public float swing = -1f; [HideInInspector] public int swingSide = 1;
    void LateUpdate()
    {
        if (!IsRiding || !saddle) return;
        Vector3 f = saddle.forward, r = saddle.right, u = Vector3.up;
        var hips = anim.GetBoneTransform(HumanBodyBones.Hips); if (hips) hips.position = saddle.position + u * 0.1f;
        foreach (var (thigh, shin, sd) in new[] { (HumanBodyBones.LeftUpperLeg, HumanBodyBones.LeftLowerLeg, -1f), (HumanBodyBones.RightUpperLeg, HumanBodyBones.RightLowerLeg, 1f) })
        {   var a = anim.GetBoneTransform(thigh); var b = anim.GetBoneTransform(shin); if (!a || !b) continue;
            Aim(a, b.position, (f * 0.75f + r * sd * 0.45f - u * 0.35f).normalized);
            var foot = anim.GetBoneTransform(sd < 0 ? HumanBodyBones.LeftFoot : HumanBodyBones.RightFoot); if (foot) Aim(b, foot.position, (-u * 0.9f + r * sd * 0.2f - f * 0.15f).normalized); }
        if (swing < 0f) { HoldPole((f * 0.8f + r * 0.38f + u * 0.3f).normalized); return; }   /* carried forward like a lance: out of the rider's eyeline */
        float t = swing, w = t < 0.12f ? t / 0.12f : t > 0.55f ? Mathf.Clamp01((0.8f - t) / 0.25f) : 1f;
        var chest = anim.GetBoneTransform(HumanBodyBones.Chest); if (chest) chest.rotation = Quaternion.AngleAxis(Mathf.Lerp(-20f, 30f, Mathf.Clamp01((t - 0.2f) / 0.25f)) * swingSide * w, u) * chest.rotation;
        Vector3 wind = r * 0.45f + u * 0.75f - f * 0.45f;
        Vector3 mid = swingSide > 0 ? r * 0.85f - u * 0.5f + f * 0.15f : r * 0.1f - u * 0.5f + f * 0.85f;
        Vector3 end = swingSide > 0 ? r * 0.25f - u * 0.55f + f * 0.8f : -r * 0.75f - u * 0.5f + f * 0.35f;
        Vector3 d = t < 0.22f ? wind : t < 0.34f ? Vector3.Slerp(wind, mid, (t - 0.22f) / 0.12f) : Vector3.Slerp(mid, end, Mathf.Clamp01((t - 0.34f) / 0.14f));
        var ua = anim.GetBoneTransform(HumanBodyBones.RightUpperArm); var la = anim.GetBoneTransform(HumanBodyBones.RightLowerArm); var hd = anim.GetBoneTransform(HumanBodyBones.RightHand);
        if (ua && la && hd) { Aim(ua, la.position, d.normalized, w); Aim(la, hd.position, (d.normalized + f * 0.15f).normalized, w); }
        HoldPole(Vector3.Slerp((f * 0.8f + r * 0.38f + u * 0.3f).normalized, d.normalized, w));
    }
    // the controller (which normally carries the pole) is paused while riding: seat the naginata in his right fist ourselves
    void HoldPole(Vector3 axis)
    {
        var sm = kc.StaffMeshT; var hd = anim.GetBoneTransform(HumanBodyBones.RightHand); var mp = anim.GetBoneTransform(HumanBodyBones.RightMiddleProximal);
        if (!sm || !hd) return;
        var fist = mp ? hd.position + (mp.position - hd.position) * 0.6f : hd.position;
        var A = sm.TransformPoint(kc.StaffA); var B = sm.TransformPoint(kc.StaffB);
        sm.rotation = Quaternion.FromToRotation(B - A, axis) * sm.rotation;
        A = sm.TransformPoint(kc.StaffA); B = sm.TransformPoint(kc.StaffB);
        sm.position += fist - Vector3.Lerp(A, B, 0.3f);
    }
    static void Aim(Transform bone, Vector3 child, Vector3 dir, float w = 1f) { var cur = (child - bone.position).normalized; bone.rotation = Quaternion.Slerp(Quaternion.identity, Quaternion.FromToRotation(cur, dir), w) * bone.rotation; }

    [Tooltip("Degrees to straighten the back while riding (the combat stance leans forward).")]
    public float uprightAngle = 18f;

    // Feet into the stirrups on each side of the horse, back straightened into an upright riding posture
    void OnAnimatorIK(int layer)
    {
        if (!IsRiding || !saddle) return;
        foreach (var bone in new[] { HumanBodyBones.Spine, HumanBodyBones.Chest })
        {
            var t = anim.GetBoneTransform(bone);
            if (t) anim.SetBoneLocalRotation(bone, t.localRotation * Quaternion.Euler(-uprightAngle * 0.5f, 0f, 0f));
        }
        foreach (var (goal, s) in new[] { (AvatarIKGoal.LeftFoot, -1f), (AvatarIKGoal.RightFoot, 1f) })
        {
            anim.SetIKPositionWeight(goal, 1f); anim.SetIKRotationWeight(goal, 1f);
            anim.SetIKPosition(goal, saddle.position - saddle.up * stirrupDrop + saddle.right * stirrupWidth * s + saddle.forward * 0.15f);
            anim.SetIKRotation(goal, saddle.rotation);
        }
    }
}
