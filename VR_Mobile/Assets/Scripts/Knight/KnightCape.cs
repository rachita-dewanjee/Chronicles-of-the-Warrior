using UnityEngine;

// Full-length knight cape: a Unity Cloth sheet hung from the shoulders, skinned to the chest so it follows every move,
// colliding with hips / legs / spine, and blown by the scene WindZone (gusts + flutter) plus his own motion.
public class KnightCape : MonoBehaviour
{
    public float width = 0.8f, length = 1.4f; public int cols = 18, rows = 28;
    public Color cloth = new Color(0.5f, 0.05f, 0.06f);
    public float windScale = 0.7f;
    Cloth c; SkinnedMeshRenderer smr; WindZone wz; Transform chest;

    void Start()
    {
        var anim = GetComponentInChildren<Animator>(); if (!anim) { enabled = false; return; }
        chest = anim.GetBoneTransform(HumanBodyBones.UpperChest) ?? anim.GetBoneTransform(HumanBodyBones.Chest) ?? anim.GetBoneTransform(HumanBodyBones.Spine);
        Transform ls = anim.GetBoneTransform(HumanBodyBones.LeftUpperArm), rs = anim.GetBoneTransform(HumanBodyBones.RightUpperArm), neck = anim.GetBoneTransform(HumanBodyBones.Neck);
        if (!chest || !ls || !rs) { enabled = false; return; }
        foreach (var r in anim.GetComponentsInChildren<Renderer>(true)) if (r.name == "cloak") r.gameObject.SetActive(false);   // old short cloak
        var oldSpring = anim.GetComponent<CapeSpring>(); if (oldSpring) oldSpring.enabled = false;

        var root = anim.transform; Vector3 fwd = root.forward, up = root.up, right = root.right;
        Vector3 shoulderMid = (ls.position + rs.position) * 0.5f; float shoulderW = Vector3.Distance(ls.position, rs.position);
        Vector3 top = (neck ? Vector3.Lerp(shoulderMid, neck.position, 0.3f) : shoulderMid) - fwd * 0.26f;

        var go = new GameObject("Knight Cape"); go.transform.SetParent(anim.transform, false); go.transform.position = top; go.transform.rotation = root.rotation;
        go.layer = 2;
        var mesh = new Mesh { name = "Cape" }; int vc = (cols + 1) * (rows + 1);
        var v = new Vector3[vc]; var uv = new Vector2[vc]; var tris = new int[cols * rows * 6]; var bw = new BoneWeight[vc];
        for (int y = 0; y <= rows; y++) for (int x = 0; x <= cols; x++)
        {
            float u = x / (float)cols, t = y / (float)rows, s = u * 2f - 1f;
            float w = Mathf.Lerp(shoulderW * 1.05f, width * 1.15f, Mathf.Sqrt(t));                   // narrow at the shoulders, flaring out
            float wrap = (1f - t) * 0.1f * s * s + Mathf.Sin(s * Mathf.PI * 3.5f) * 0.055f * Mathf.Sqrt(t);   // shoulder wrap + pleats that deepen toward the hem                                                     // wraps round the shoulders at the top
            var wp = top + right * s * w * 0.5f - up * t * length + fwd * wrap - fwd * t * 0.18f;   // hangs clear of the armoured skirt
            int i = y * (cols + 1) + x; v[i] = go.transform.InverseTransformPoint(wp); uv[i] = new Vector2(u, 1f - t); bw[i] = new BoneWeight { boneIndex0 = 0, weight0 = 1f };
        }
        int k = 0;
        for (int y = 0; y < rows; y++) for (int x = 0; x < cols; x++)
        {
            int a = y * (cols + 1) + x, b = a + 1, c0 = a + cols + 1, d = c0 + 1;
            tris[k++] = a; tris[k++] = c0; tris[k++] = b; tris[k++] = b; tris[k++] = c0; tris[k++] = d;
        }
        mesh.vertices = v; mesh.uv = uv; mesh.triangles = tris; mesh.boneWeights = bw;
        mesh.bindposes = new[] { chest.worldToLocalMatrix * go.transform.localToWorldMatrix }; mesh.RecalculateNormals(); mesh.RecalculateTangents(); mesh.RecalculateBounds();

        smr = go.AddComponent<SkinnedMeshRenderer>(); smr.sharedMesh = mesh; smr.bones = new[] { chest }; smr.rootBone = chest; smr.updateWhenOffscreen = true;
        smr.sharedMaterial = Mat();

        c = go.AddComponent<Cloth>();
        var co = new ClothSkinningCoefficient[vc];
        for (int i = 0; i < vc; i++) { int y = i / (cols + 1); float t = y / (float)rows; co[i].maxDistance = y == 0 ? 0f : Mathf.Lerp(0.03f, 1.0f, t * t); co[i].collisionSphereDistance = 0f; }
        c.coefficients = co;
        c.stretchingStiffness = 0.98f; c.bendingStiffness = 0.35f; c.damping = 0.45f; c.friction = 0.7f;   // heavy lined silk: holds its shape, swings with weight c.sleepThreshold = 0.001f; c.useVirtualParticles = 1; c.useGravity = true;
        c.worldVelocityScale = 0.45f; c.worldAccelerationScale = 0.7f; c.useTethers = true; c.clothSolverFrequency = 180f;
        c.capsuleColliders = new[] {
            Cap(anim, HumanBodyBones.Hips, HumanBodyBones.Spine, 0.22f), Cap(anim, HumanBodyBones.Spine, HumanBodyBones.Neck, 0.21f),
            Cap(anim, HumanBodyBones.LeftUpperLeg, HumanBodyBones.LeftLowerLeg, 0.2f), Cap(anim, HumanBodyBones.RightUpperLeg, HumanBodyBones.RightLowerLeg, 0.2f),
            Cap(anim, HumanBodyBones.LeftLowerLeg, HumanBodyBones.LeftFoot, 0.15f), Cap(anim, HumanBodyBones.RightLowerLeg, HumanBodyBones.RightFoot, 0.15f) };
        c.collisionMassScale = 0.3f; c.selfCollisionDistance = 0f;
        wz = FindAnyObjectByType<WindZone>();
    }

    static CapsuleCollider Cap(Animator a, HumanBodyBones from, HumanBodyBones to, float r)
    {
        Transform A = a.GetBoneTransform(from), B = a.GetBoneTransform(to); if (!A || !B) return null;
        var g = new GameObject("CapeCol " + from); g.layer = 2; g.transform.SetParent(A, false);
        var cc = g.AddComponent<CapsuleCollider>(); cc.isTrigger = true; cc.radius = r;
        var dir = A.InverseTransformPoint(B.position); float len = dir.magnitude;
        g.transform.localRotation = Quaternion.FromToRotation(Vector3.up, dir / len); g.transform.localPosition = dir * 0.5f;
        cc.direction = 1; cc.height = len + r * 2f; return cc;
    }

    Material Mat()
    {
        // liquid-gold silk: metallic, glossy and anisotropic (stretched highlights run down the folds like real satin),
        // embossed damask filigree, black velvet hem band and cross with gold piping
        int n = 1024; var tex = new Texture2D(n, n, TextureFormat.RGBA32, true); var nrm = new Texture2D(n, n, TextureFormat.RGBA32, true, true);
        var px = new Color[n * n]; var h = new float[n * n]; var mk = new Color[n * n];
        Color gold = new Color(1f, 0.76f, 0.33f), velvet = new Color(0.62f, 0.04f, 0.05f);   /* metallic crimson */
        for (int y = 0; y < n; y++) for (int x = 0; x < n; x++)
        {
            float u = x / (float)n, v = y / (float)n;
            // damask: mirrored scroll motif tiled 6 x 9
            float du = Mathf.Abs(Mathf.Repeat(u * 6f, 1f) - 0.5f) * 2f, dv = Mathf.Repeat(v * 9f, 1f);
            float scroll = Mathf.Sin(du * 9f + Mathf.Sin(dv * 6.283f) * 2.2f) * Mathf.Cos(dv * 12.566f - du * 4f);
            float petal = Mathf.SmoothStep(0.55f, 0.75f, 1f - Mathf.Abs(new Vector2(du - 0.35f, dv - 0.5f).magnitude * 2.2f - 0.5f));
            float damask = Mathf.Clamp01(Mathf.SmoothStep(0.35f, 0.6f, scroll) + petal * 0.8f);
            float silkGrain = 0.92f + 0.08f * Mathf.PerlinNoise(u * 300f, v * 8f);                     // threads running down the length
            var col = gold * Mathf.Lerp(0.78f, 1f, damask) * silkGrain; float ht = damask * 0.55f; float metal = 1f, smooth = Mathf.Lerp(0.72f, 0.88f, damask);

            float side = Mathf.Min(u, 1f - u);
            bool hem = v < 0.2f, piping = Mathf.Abs(v - 0.235f) < 0.007f || Mathf.Abs(v - 0.265f) < 0.005f || (side > 0.072f && side < 0.082f) || Mathf.Abs(v - 0.945f) < 0.006f;   // gold piping framing the side bands and the collar
            float cu = Mathf.Abs(u - 0.5f), cv = Mathf.Abs(v - 0.68f);
            bool cross = (cu < 0.05f && cv < 0.18f) || (cv < 0.05f && cu < 0.14f);
            bool crossEdge = !cross && ((cu < 0.062f && cv < 0.192f) || (cv < 0.062f && cu < 0.152f));
            if (hem || cross) { col = velvet * (0.85f + 0.2f * Mathf.PerlinNoise(u * 40f, v * 40f)); metal = 1f; smooth = 0.86f; ht = 0.2f; }   // reflective metallic red
            if (hem && Mathf.Abs(v - 0.1f) < 0.004f) { col = gold; metal = 1f; smooth = 0.85f; ht = 0.8f; }          // thin gold line in the hem band
            if (side < 0.072f && !hem)                                                                                     // side borders: black velvet with gold embroidered scrolls
            {
                col = velvet * (0.85f + 0.2f * Mathf.PerlinNoise(u * 40f, v * 40f)); metal = 1f; smooth = 0.86f; ht = 0.2f;
                float bu = side / 0.072f, sv = Mathf.Repeat(v * 22f, 1f);
                float vine = Mathf.Abs(bu - 0.5f - 0.28f * Mathf.Sin(v * 22f * 6.283f)) < 0.07f ? 1f : 0f;                    // wavy vine
                float leaf = new Vector2((bu - 0.5f) * 1.6f, sv - 0.5f).magnitude < 0.22f && Mathf.Repeat(v * 22f + 0.25f, 1f) < 0.5f ? 1f : 0f;
                if (vine + leaf > 0f && bu > 0.12f && bu < 0.88f) { col = gold * 0.95f; metal = 1f; smooth = 0.85f; ht = 0.85f; }
            }
            if (v > 0.945f) { col = gold * Mathf.Lerp(0.85f, 1f, damask); metal = 1f; smooth = 0.88f; ht = 0.75f; }            // gold collar band
            if (piping || crossEdge) { col = gold * 1.05f; metal = 1f; smooth = 0.9f; ht = 0.9f; }
            if (side <= 0.012f) { col = gold * 0.9f; metal = 1f; smooth = 0.8f; ht = 0.7f; }                         // gold rolled edge
            float rag = 0.012f + 0.012f * Mathf.PerlinNoise(u * 30f, 1.3f);
            col.a = v < rag ? 0f : 1f; px[y * n + x] = col; h[y * n + x] = ht;
            mk[y * n + x] = new Color(metal, 1f, 0f, smooth);
        }
        var np = new Color[n * n];
        for (int y = 0; y < n; y++) for (int x = 0; x < n; x++)
        {
            float dx = h[y * n + (x + 1) % n] - h[y * n + (x + n - 1) % n], dy = h[((y + 1) % n) * n + x] - h[((y + n - 1) % n) * n + x];
            var nn = new Vector3(-dx * 2.5f, -dy * 2.5f, 1f).normalized; np[y * n + x] = new Color(nn.x * 0.5f + 0.5f, nn.y * 0.5f + 0.5f, nn.z * 0.5f + 0.5f, 1f);
        }
        tex.SetPixels(px); tex.Apply(true); nrm.SetPixels(np); nrm.Apply(true);
        var mask = new Texture2D(n, n, TextureFormat.RGBA32, true, true); mask.SetPixels(mk); mask.Apply(true);
        var m = new Material(Shader.Find("Universal Render Pipeline/Lit"));
        m.SetTexture("_BaseMap", tex); m.SetColor("_BaseColor", Color.white); m.SetTexture("_BumpMap", nrm); m.SetFloat("_NormalScale", 1f); m.EnableKeyword("_NORMALMAP");
        m.SetTexture("_MaskMap", mask); m.EnableKeyword("_MASKMAP"); m.SetFloat("_Metallic", 1f); m.SetFloat("_MetallicRemapMax", 1f); m.SetFloat("_SmoothnessRemapMin", 0f); m.SetFloat("_SmoothnessRemapMax", 1f); m.SetFloat("_AORemapMin", 0f); m.SetFloat("_AORemapMax", 1f);
        m.SetFloat("_MaterialID", 3f); m.SetFloat("_Anisotropy", 0.7f);                                                  // anisotropic satin highlights
        m.SetFloat("_AlphaCutoffEnable", 1f); m.SetFloat("_AlphaCutoff", 0.5f); m.SetFloat("_DoubleSidedEnable", 1f); m.SetFloat("_DoubleSidedNormalMode", 1f);
        m.SetFloat("_ReceivesSSR", 1f);
        UnityEngine.Rendering.HighDefinition.HDMaterial.ValidateMaterial(m); return m;
    }
    void Update()
    {
        if (!c) return;
        smr.enabled = !CharacterForm.IsSamurai;
        Vector3 dir = wz ? wz.transform.forward : new Vector3(1f, 0f, 0.4f).normalized; float main = wz ? wz.windMain : 1.5f, turb = wz ? wz.windTurbulence : 1f;
        float gust = 0.6f + 0.4f * Mathf.Sin(Time.time * 0.9f) + 0.35f * Mathf.PerlinNoise(Time.time * 0.6f, 4.2f) + 0.8f * WindAudio.Gust;   // audible gusts billow the cape
        c.externalAcceleration = dir * main * gust * windScale;
        c.randomAcceleration = dir * turb * windScale * 0.5f;   // slight ripple only, no paper flutter   // flutter
    }
}
