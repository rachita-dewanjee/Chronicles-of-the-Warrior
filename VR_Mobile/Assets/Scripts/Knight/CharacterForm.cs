using System.Collections.Generic;
using System.Linq;
using UnityEngine;

// The hero's visible form. The knight's rig keeps running everything (controller, animator, weapons, IK); in samurai form
// the knight's body meshes are hidden and the samurai model copies the knight's full humanoid pose every frame.
// BeginBlend / BlendLevel / EndBlend give a progressive feet-to-head transformation: each body's triangles are sorted by
// their height on the body, the knight keeps the ones above the level, the samurai shows the ones below it.
[DefaultExecutionOrder(1000)]   // after the knight's own LateUpdate tweaks
public class CharacterForm : MonoBehaviour
{
    public static bool IsSamurai;
    public GameObject samuraiPrefab;

    public float heightBoost = 1.22f;
    public float headScale = 0.86f;
    public GameObject SamuraiObj => samurai;   // samurai read short next to the knight
    float sizeScale = 1f; Animator src, dst; Transform kHips, sHips; HumanPoseHandler from, to; HumanPose pose;
    GameObject samurai; SkinnedMeshRenderer[] knightBody;

    void Start()
    {
        src = GetComponent<Animator>();
        knightBody = GetComponentsInChildren<SkinnedMeshRenderer>(true);
        if (!GetComponent<FootIK>()) gameObject.AddComponent<FootIK>();               // planted feet (samurai inherits via the pose copy)
        FindWeapons();
        if (IsSamurai) SetSamurai(true);
    }

    void EnsureSamurai()
    {
        if (samurai || !samuraiPrefab) return;
        // unparented at the world origin: the copied pose is world-space, so a parent offset/turn would be applied twice
        samurai = Instantiate(samuraiPrefab, Vector3.zero, Quaternion.identity); samurai.name = "Samurai Form";
        dst = samurai.GetComponent<Animator>(); dst.enabled = false;
        from = new HumanPoseHandler(src.avatar, transform);
        to = new HumanPoseHandler(dst.avatar, samurai.transform);
        kHips = src.GetBoneTransform(HumanBodyBones.Hips); sHips = dst.GetBoneTransform(HumanBodyBones.Hips);
        sizeScale = src.humanScale / Mathf.Max(dst.humanScale, 1e-4f) * heightBoost;   // match the knight, then a touch taller
        samurai.transform.localScale = Vector3.one * sizeScale;
        var sh = samurai.GetComponent<Animator>()?.GetBoneTransform(HumanBodyBones.Head); if (sh) sh.localScale *= headScale;   // head (helmet + menpo) read too big
        samurai.SetActive(false);
    }

    // top-most rigid props only (sword, staff); a morning star's parts count as one weapon (its root)
    void FindWeapons()
    {
        var cand = GetComponentsInChildren<MeshRenderer>(true).Where(r => r.enabled || r.name.StartsWith("MS ")).Select(r => r.name.StartsWith("MS ") ? r.transform.parent : r.transform).Distinct().ToList();
        weapons = cand.Where(t => !cand.Any(o => o != t && t.IsChildOf(o))).ToList();
    }
    public void SetSamurai(bool on)
    {
        IsSamurai = on; if (on) FindWeapons();
        if (on) { EnsureSamurai(); if (!GetComponent<SamuraiWeapons>()) gameObject.AddComponent<SamuraiWeapons>(); }
        if (samurai) samurai.SetActive(on);
        foreach (var r in knightBody) if (r) r.enabled = !on;
    }

    // ---------------- progressive transformation ----------------
    class Part { public SkinnedMeshRenderer r; public Mesh original, work; public List<int>[] sorted; public float[][] heights; public bool knight; }
    List<Part> parts;
    float lastLevel = -1f;

    public void BeginBlend()
    {
        EnsureSamurai(); samurai.SetActive(true); Pose();
        parts = new List<Part>();
        foreach (var r in knightBody) if (r) { r.enabled = true; parts.Add(Prepare(r, true)); }
        foreach (var r in samurai.GetComponentsInChildren<SkinnedMeshRenderer>()) parts.Add(Prepare(r, false));
        lastLevel = -1f; BlendLevel(0f);
    }

    Part Prepare(SkinnedMeshRenderer r, bool knight)
    {
        var p = new Part { r = r, original = r.sharedMesh, knight = knight };
        p.work = Instantiate(r.sharedMesh); p.work.MarkDynamic(); r.sharedMesh = p.work;
        // height of every vertex on the body from the bones it follows (robust to any mesh/FBX axis setup),
        // normalised feet (0) -> crown (1) using that body's own head bone
        var bones = r.bones; var bw = p.original.boneWeights;
        var head = (knight ? src : dst).GetBoneTransform(HumanBodyBones.Head);
        float y0 = transform.position.y, top = head.position.y + 0.25f;
        var by = new float[bones.Length]; for (int i = 0; i < bones.Length; i++) by[i] = bones[i] ? bones[i].position.y : y0;
        var hv = new float[bw.Length];
        for (int i = 0; i < bw.Length; i++)
        {
            var w = bw[i];
            float y = by[w.boneIndex0] * w.weight0 + by[w.boneIndex1] * w.weight1 + by[w.boneIndex2] * w.weight2 + by[w.boneIndex3] * w.weight3;
            hv[i] = Mathf.InverseLerp(y0, top, y);
        }
        int subs = p.work.subMeshCount; p.sorted = new List<int>[subs]; p.heights = new float[subs][];
        for (int s = 0; s < subs; s++)
        {
            var t = p.work.GetTriangles(s); int n = t.Length / 3;
            var idx = new int[n]; var h = new float[n];
            for (int i = 0; i < n; i++) { idx[i] = i; h[i] = (hv[t[i * 3]] + hv[t[i * 3 + 1]] + hv[t[i * 3 + 2]]) / 3f; }
            System.Array.Sort(h, idx);
            var list = new List<int>(t.Length); foreach (var i in idx) { list.Add(t[i * 3]); list.Add(t[i * 3 + 1]); list.Add(t[i * 3 + 2]); }
            p.sorted[s] = list; p.heights[s] = h;
        }
        return p;
    }

    /// 0 = all knight, 1 = all samurai; the boundary sweeps up the body.
    public void BlendLevel(float level)
    {
        if (parts == null || Mathf.Abs(level - lastLevel) < 0.004f) return; lastLevel = level;
        foreach (var p in parts)
            for (int s = 0; s < p.sorted.Length; s++)
            {
                int k = System.Array.BinarySearch(p.heights[s], level); if (k < 0) k = ~k;   // triangles below the level
                int n = p.heights[s].Length;
                if (p.knight) p.work.SetTriangles(p.sorted[s], k * 3, (n - k) * 3, s, false);
                else p.work.SetTriangles(p.sorted[s], 0, k * 3, s, false);
            }
    }

    public void EndBlend()
    {
        if (parts != null) foreach (var p in parts) { p.r.sharedMesh = p.original; Destroy(p.work); }
        parts = null; SetSamurai(true);
    }

    // ---------------- pose copy ----------------
    void Pose()
    {
        from.GetHumanPose(ref pose);
        to.SetHumanPose(ref pose);
        // pin the samurai's hips under the knight's, hip height scaled to the samurai's own leg length (feet stay grounded)
        float ratio = dst.humanScale * sizeScale / Mathf.Max(src.humanScale, 1e-4f);
        var target = kHips.position; target.y = transform.position.y + (kHips.position.y - transform.position.y) * ratio;
        sHips.position = target;
    }

    void LateUpdate()
    {
        if (!samurai || !samurai.activeSelf) return;
        Pose();
        if (IsSamurai) CarryWeapons();
    }

    // ---------------- weapons in the samurai's hands ----------------
    // Each weapon stays parented to a knight bone (so equip / attacks keep working); every frame it is re-posed onto the
    // matching samurai bone, corrected for the different bone axes (calibrated from the shared pose).
    List<Transform> weapons = new();
    readonly Dictionary<Transform, (Transform parent, Vector3 lp, Quaternion lr)> rest = new();
    readonly Dictionary<Transform, (Vector3 p, Quaternion r)> written = new();   // local pose we wrote last frame
    readonly Dictionary<Transform, Quaternion> calib = new();
    readonly Dictionary<Transform, Transform> boneMap = new();

    Transform SamuraiBone(Transform kb)
    {
        if (boneMap.TryGetValue(kb, out var sb)) return sb;
        sb = null;
        for (var hb = HumanBodyBones.Hips; hb < HumanBodyBones.LastBone; hb++)
            if (src.GetBoneTransform(hb) == kb) { sb = dst.GetBoneTransform(hb); break; }
        boneMap[kb] = sb; return sb;
    }

    void CarryWeapons()
    {
        foreach (var w in weapons)
        {
            if (!w || !w.gameObject.activeInHierarchy) continue;
            // find the knight bone the weapon hangs from
            var kb = w.parent; while (kb && SamuraiBone(kb) == null && kb != transform) kb = kb.parent;
            if (!kb || kb == transform) continue;
            var sb = SamuraiBone(kb);
            // remember the weapon's pose relative to that bone (re-captured if equip moved it to another bone)
            // remember the weapon's pose relative to that bone; re-capture if equip moved it, or if the knight's own code
            // re-posed it this frame (staff spins etc.), i.e. its local pose is no longer the one we wrote
            bool touched = !written.TryGetValue(w, out var wr) || (w.localPosition - wr.p).sqrMagnitude > 1e-8f || Quaternion.Angle(w.localRotation, wr.r) > 0.01f;
            if (!rest.TryGetValue(w, out var rp) || rp.parent != kb || touched)
            { rp = (kb, Quaternion.Inverse(kb.rotation) * (w.position - kb.position), Quaternion.Inverse(kb.rotation) * w.rotation); rest[w] = rp; }
            if (!calib.TryGetValue(kb, out var c)) { c = Quaternion.Inverse(sb.rotation) * kb.rotation; calib[kb] = c; }
            var vRot = sb.rotation * c;                                                      // the knight bone's frame, carried by the samurai bone
            w.SetPositionAndRotation(sb.position + vRot * rp.lp * sizeScale, vRot * rp.lr);
            written[w] = (w.localPosition, w.localRotation);
        }
    }

    void OnDestroy() { from?.Dispose(); to?.Dispose(); if (samurai) Destroy(samurai); }
}
