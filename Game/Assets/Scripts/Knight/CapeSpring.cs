using System.Linq;
using UnityEngine;

// Lightweight cape physics on the rig's tail bones (c_tail_00..03, which skin the cape):
// verlet points with gravity, drag, a spring back to the animated pose, wind from movement
// (the cape lifts when running / galloping) and sphere collisions with the legs and hips.
public class CapeSpring : MonoBehaviour
{
    public string[] boneNames = { "c_tail_00.x", "c_tail_01.x", "c_tail_02.x", "c_tail_03.x" };
    [Range(0, 1)] public float stiffness = 0.12f, damping = 0.12f;
    public float gravity = 6f, windFromMotion = 0.9f, legRadius = 0.16f;
    public Vector3 ambientWind = new Vector3(0f, 0f, -0.3f);
    public float maxSide = 0.12f;

    Transform[] bones; Vector3[] pos, prev; float[] len;
    Transform[] colliders; Vector3 lastRoot;

    void Start()
    {
        bones = new Transform[boneNames.Length];
        for (int i = 0; i < boneNames.Length; i++) bones[i] = Find(transform, boneNames[i]);
        if (System.Array.Exists(bones, b => !b)) { enabled = false; Debug.LogWarning("CapeSpring: cape bones not found"); return; }
        int n = bones.Length; pos = new Vector3[n]; prev = new Vector3[n]; len = new float[n];
        for (int i = 0; i < n; i++)
        {
            pos[i] = prev[i] = Tip(i);
            len[i] = Vector3.Distance(bones[i].position, pos[i]);
        }
        var a = GetComponent<Animator>();
        colliders = new[] { HumanBodyBones.Hips, HumanBodyBones.LeftUpperLeg, HumanBodyBones.RightUpperLeg, HumanBodyBones.LeftLowerLeg, HumanBodyBones.RightLowerLeg }
            .Select(b => a.GetBoneTransform(b)).Where(t => t).ToArray();
        lastRoot = transform.position;
        // rigid props (the staff) also push the cape: find the longest mesh and use its long axis as a capsule
        foreach (var mf in GetComponentsInChildren<MeshFilter>(true))
            if (mf.sharedMesh && mf.name.ToLower().Contains("staff")) { staff = mf; break; }
    }

    MeshFilter staff;
    public float staffRadius = 0.07f;

    bool StaffSegment(out Vector3 a, out Vector3 b)
    {
        a = b = Vector3.zero;
        if (!staff || !staff.gameObject.activeInHierarchy) return false;
        var bnd = staff.sharedMesh.bounds; var e = bnd.extents;
        var axis = e.x > e.y && e.x > e.z ? Vector3.right * e.x : e.y > e.z ? Vector3.up * e.y : Vector3.forward * e.z;
        a = staff.transform.TransformPoint(bnd.center - axis); b = staff.transform.TransformPoint(bnd.center + axis); return true;
    }

    // Animated end point of bone i (child bone, or extrapolated for the last one)
    Vector3 Tip(int i) => i + 1 < bones.Length ? bones[i + 1].position
        : bones[i].position + (bones[i].position - bones[i - 1].position);

    void LateUpdate()
    {
        float dt = Mathf.Min(Time.deltaTime, 0.033f); if (dt <= 0f) return;
        var vel = (transform.position - lastRoot) / dt; lastRoot = transform.position;
        // ambient wind is in the knight's local space (gentle push straight back), not a fixed world direction
        var wind = -vel * windFromMotion + transform.TransformDirection(ambientWind) * (1f + Mathf.Sin(Time.time * 1.7f) * 0.5f);

        for (int i = 0; i < bones.Length; i++)
        {
            var target = Tip(i);
            var v = (pos[i] - prev[i]) * (1f - damping); prev[i] = pos[i];
            pos[i] += v + (Vector3.down * gravity + wind) * dt * dt;
            pos[i] = Vector3.Lerp(pos[i], target, stiffness);                     // spring to the animated pose

            foreach (var c in colliders)                                           // keep the cape off the legs
            {
                // Collide against the segment from this bone to its child (capsule-ish)
                var seg = c.childCount > 0 ? c.GetChild(0).position : c.position;
                var closest = ClosestOnSegment(c.position, seg, pos[i]);
                var d = pos[i] - closest; float r = legRadius + 0.04f;
                if (d.sqrMagnitude < r * r) pos[i] = closest + (d.sqrMagnitude > 1e-6f ? d.normalized : -transform.forward) * r;
            }
            // Limit sideways swing and never let the cape pass forward through the legs (stops tangling)
            var off = transform.InverseTransformVector(pos[i] - target);
            off.x = Mathf.Clamp(off.x, -maxSide, maxSide); off.z = Mathf.Min(off.z, 0.02f);
            pos[i] = target + transform.TransformVector(off);
            if (StaffSegment(out var sa, out var sbp))                                // drape over the staff instead of cutting through it
            {
                var cl = ClosestOnSegment(sa, sbp, pos[i]); var dd = pos[i] - cl; float rr = staffRadius + 0.04f;
                if (dd.sqrMagnitude < rr * rr) pos[i] = cl + (dd.sqrMagnitude > 1e-6f ? dd.normalized : -transform.forward) * rr;
            }
            var root = bones[i].position;                                         // keep bone length
            pos[i] = root + (pos[i] - root).normalized * len[i];

            // Rotate the bone so its child lands on the simulated point
            var from = target - root; var to = pos[i] - root;
            if (from.sqrMagnitude > 1e-8f && to.sqrMagnitude > 1e-8f)
                bones[i].rotation = Quaternion.FromToRotation(from, to) * bones[i].rotation;
        }
    }

    static Vector3 ClosestOnSegment(Vector3 a, Vector3 b, Vector3 p)
    {
        var ab = b - a; float t = Mathf.Clamp01(Vector3.Dot(p - a, ab) / Mathf.Max(ab.sqrMagnitude, 1e-6f));
        return a + ab * t;
    }

    static Transform Find(Transform t, string n)
    {
        if (t.name == n) return t;
        foreach (Transform c in t) { var r = Find(c, n); if (r) return r; }
        return null;
    }
}
