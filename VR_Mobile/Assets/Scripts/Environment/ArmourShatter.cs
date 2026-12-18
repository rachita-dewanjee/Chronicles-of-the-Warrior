using System.Collections.Generic;
using UnityEngine;

// Knight armour shatters at the transformation flash: the posed knight mesh is baked, cut into chunks (triangles grouped
// by a 3D grid), and every chunk becomes a polished golden plate that bursts outward, tumbles, cools from white-gold
// glow to bare gold and shrinks away. Real meshes, so they show up in the RT reflections of the samurai's gold armour.
public class ArmourShatter : MonoBehaviour
{
    class Frag { public Transform t; public Vector3 v, w; public MeshRenderer r; public float s; }
    readonly List<Frag> frags = new();
    MaterialPropertyBlock mpb; float age;
    public float life = 2.6f, cell = 0.11f;
    static readonly Color HotGold = new Color(1f, 0.72f, 0.3f);

    public static ArmourShatter Spawn(SkinnedMeshRenderer[] body, Material mat, Vector3 centre, float power = 1f)
    {
        var root = new GameObject("Armour Shatter").AddComponent<ArmourShatter>();
        root.mpb = new MaterialPropertyBlock();
        foreach (var r in body)
        {
            if (!r || !r.enabled || !r.sharedMesh) continue;
            var baked = new Mesh(); r.BakeMesh(baked, true);
            var M = Matrix4x4.TRS(r.transform.position, r.transform.rotation, Vector3.one);
            var V = baked.vertices; var N = baked.normals; var tris = baked.triangles;
            for (int i = 0; i < V.Length; i++) { V[i] = M.MultiplyPoint3x4(V[i]); if (N.Length == V.Length) N[i] = M.MultiplyVector(N[i]); }
            var groups = new Dictionary<Vector3Int, List<int>>();
            for (int i = 0; i < tris.Length; i += 3)
            {
                var c = (V[tris[i]] + V[tris[i + 1]] + V[tris[i + 2]]) / 3f;
                var key = Vector3Int.FloorToInt(c / root.cell);
                if (!groups.TryGetValue(key, out var l)) groups[key] = l = new List<int>();
                l.Add(i);
            }
            foreach (var g in groups.Values)
            {
                if (g.Count < 4) continue;
                var cen = Vector3.zero; foreach (int i in g) cen += V[tris[i]] + V[tris[i + 1]] + V[tris[i + 2]]; cen /= g.Count * 3;
                var fv = new Vector3[g.Count * 3]; var fn = new Vector3[g.Count * 3]; var ft = new int[g.Count * 3];
                for (int k = 0; k < g.Count; k++)
                    for (int j = 0; j < 3; j++)
                    {
                        int src = tris[g[k] + j], dst = k * 3 + j;
                        fv[dst] = V[src] - cen; fn[dst] = N.Length == V.Length ? N[src] : Vector3.up; ft[dst] = dst;
                    }
                var m = new Mesh { indexFormat = fv.Length > 65000 ? UnityEngine.Rendering.IndexFormat.UInt32 : UnityEngine.Rendering.IndexFormat.UInt16 };
                m.vertices = fv; m.normals = fn; m.triangles = ft; m.RecalculateBounds();
                var go = new GameObject("Plate"); go.transform.SetParent(root.transform, false); go.transform.position = cen;
                go.AddComponent<MeshFilter>().sharedMesh = m;
                var mr = go.AddComponent<MeshRenderer>(); mr.sharedMaterial = mat; mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                var out_ = cen - centre; out_.y *= 0.4f; out_ = out_.sqrMagnitude > 1e-4f ? out_.normalized : Random.onUnitSphere;
                root.frags.Add(new Frag
                {
                    t = go.transform, r = mr, s = 1f,
                    v = (out_ * Random.Range(1.4f, 3.4f) + Vector3.up * Random.Range(0.6f, 2.0f)) * power,
                    w = Random.onUnitSphere * Random.Range(180f, 720f),
                });
            }
            Destroy(baked);
        }
        return root;
    }

    void Update()
    {
        float dt = Time.deltaTime; age += dt; float k = age / life;
        var glow = HotGold * Mathf.Lerp(2.5f, 0f, Mathf.Clamp01(k * 3f));   // brief hot rim, then bare reflective gold
        mpb.SetColor("_EmissiveColor", glow);
        float shrink = Mathf.Clamp01(1f - (k - 0.45f) / 0.55f);
        foreach (var f in frags)
        {
            f.v += Vector3.down * 5.5f * dt; f.v *= 1f - 1.1f * dt;        // gravity + air drag
            f.t.position += f.v * dt; f.t.Rotate(f.w * dt, Space.World);
            f.t.localScale = Vector3.one * shrink;
            f.r.SetPropertyBlock(mpb);
        }
        if (age >= life) Destroy(gameObject);
    }

    void OnDestroy() { foreach (var f in frags) if (f.t) Destroy(f.t.GetComponent<MeshFilter>().sharedMesh); }
}
