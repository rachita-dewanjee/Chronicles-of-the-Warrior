using UnityEngine;

// Grounded feet: each foot is ray-cast onto the terrain/rocks under it; the hips drop so the lower foot can reach,
// both legs are solved with an analytic two-bone IK, and the feet tilt to the ground slope. Runs after the animator
// and before CharacterForm copies the pose, so the samurai form gets planted feet too.
[DefaultExecutionOrder(500)]
public class FootIK : MonoBehaviour
{
    public float maxStep = 0.35f, smoothing = 14f, slopeAlign = 0.8f;
    public LayerMask ground = ~0;

    Animator anim; CharacterController cc; KnightController kc;
    Transform hips, lT, lC, lF, rT, rC, rF;
    float lOff, rOff, hipOff, ankleL, ankleR; float weight; Renderer hipsRenderer;

    void Start()
    {
        anim = GetComponent<Animator>(); cc = GetComponent<CharacterController>(); kc = GetComponent<KnightController>();
        hips = anim.GetBoneTransform(HumanBodyBones.Hips);
        lT = anim.GetBoneTransform(HumanBodyBones.LeftUpperLeg); lC = anim.GetBoneTransform(HumanBodyBones.LeftLowerLeg); lF = anim.GetBoneTransform(HumanBodyBones.LeftFoot);
        rT = anim.GetBoneTransform(HumanBodyBones.RightUpperLeg); rC = anim.GetBoneTransform(HumanBodyBones.RightLowerLeg); rF = anim.GetBoneTransform(HumanBodyBones.RightFoot);
        ankleL = lF ? lF.position.y - transform.position.y : 0.08f; ankleR = rF ? rF.position.y - transform.position.y : 0.08f;
        if (!hips || !lF || !rF) enabled = false;
        hipsRenderer = GetComponentInChildren<SkinnedMeshRenderer>();
    }

    bool Probe(Transform foot, out float delta, out Vector3 normal)
    {
        var p = foot.position; var from = new Vector3(p.x, transform.position.y + 0.6f, p.z);
        delta = 0f; normal = Vector3.up;
        if (!Physics.Raycast(from, Vector3.down, out var hit, 0.6f + maxStep + 0.2f, ground, QueryTriggerInteraction.Ignore)) return false;
        if (hit.transform.root == transform.root) return false;
        delta = Mathf.Clamp(hit.point.y - transform.position.y, -maxStep, maxStep); normal = hit.normal; return true;
    }

    void LateUpdate()
    {
        float dt = Time.deltaTime; if (dt <= 0f) return;
        // only when the animator rewrote the pose this frame (a culled animator leaves bones as-is: offsets would accumulate)
        bool active = (!cc || (cc.enabled && cc.isGrounded)) && anim.enabled && !(kc && kc.Attacking)   /* off during attacks: kicks keep a straight leg */ && (anim.cullingMode == AnimatorCullingMode.AlwaysAnimate || hipsRenderer == null || hipsRenderer.isVisible);
        weight = Mathf.MoveTowards(weight, active ? 1f : 0f, dt * 5f);
        if (weight <= 0.001f) { lOff = rOff = hipOff = 0f; return; }

        Probe(lF, out var dl, out var nl); Probe(rF, out var dr, out var nr);
        float k = 1f - Mathf.Exp(-smoothing * dt);
        lOff = Mathf.Lerp(lOff, dl, k); rOff = Mathf.Lerp(rOff, dr, k);
        hipOff = Mathf.Lerp(hipOff, Mathf.Min(0f, Mathf.Min(lOff, rOff)), k);          // drop the hips for the lower foot

        var lTarget = lF.position + Vector3.up * lOff * weight;
        var rTarget = rF.position + Vector3.up * rOff * weight;
        hips.position += Vector3.up * hipOff * weight;
        Solve(lT, lC, lF, lTarget); Solve(rT, rC, rF, rTarget);
        Align(lF, nl); Align(rF, nr);
    }

    void Align(Transform foot, Vector3 n)
    {
        var tilt = Quaternion.FromToRotation(Vector3.up, Vector3.Slerp(Vector3.up, n, slopeAlign * weight));
        foot.rotation = tilt * foot.rotation;
    }

    // analytic two-bone IK (thigh A, knee B, foot C -> target T), bending in the leg's current plane
    static void Solve(Transform A, Transform B, Transform C, Vector3 T)
    {
        Vector3 a = A.position, b = B.position, c = C.position;
        float lab = (b - a).magnitude, lcb = (c - b).magnitude;
        float lat = Mathf.Clamp((T - a).magnitude, 0.01f, lab + lcb - 0.001f);
        float ac_ab0 = Mathf.Acos(Mathf.Clamp(Vector3.Dot((c - a).normalized, (b - a).normalized), -1f, 1f));
        float ba_bc0 = Mathf.Acos(Mathf.Clamp(Vector3.Dot((a - b).normalized, (c - b).normalized), -1f, 1f));
        float ac_ab1 = Mathf.Acos(Mathf.Clamp((lcb * lcb - lab * lab - lat * lat) / (-2f * lab * lat), -1f, 1f));
        float ba_bc1 = Mathf.Acos(Mathf.Clamp((lat * lat - lab * lab - lcb * lcb) / (-2f * lab * lcb), -1f, 1f));
        var axis = Vector3.Cross(c - a, b - a); if (axis.sqrMagnitude < 1e-8f) axis = A.right; axis.Normalize();
        A.rotation = Quaternion.AngleAxis((ac_ab1 - ac_ab0) * Mathf.Rad2Deg, axis) * A.rotation;
        B.rotation = Quaternion.AngleAxis((ba_bc1 - ba_bc0) * Mathf.Rad2Deg, axis) * B.rotation;
        A.rotation = Quaternion.FromToRotation(C.position - a, T - a) * A.rotation;
    }
}
