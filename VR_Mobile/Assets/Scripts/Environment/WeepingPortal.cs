using System.Collections;
using UnityEngine;
using UnityEngine.Rendering.HighDefinition; using UnityEngine.Rendering.Universal;

// The weeping portal: a ragged tear of cold light standing far out at the edge of the glade, a drooping tree silhouette
// hanging inside the glow, mist swirling across it, motes drifting out. Dormant (dim) until the boss falls to 10% health:
// then a cutscene - time slows, the portal flares open, the camera reveals it, the knight breaks off and runs for it -
// control returns, and stepping through it starts the samurai transformation (TransformationArrival) right there.
public class WeepingPortal : MonoBehaviour
{
    public static bool Held;                     // boss holds still / can't be hurt while the portal sequence runs
    public float width = 3.2f, height = 4.4f, triggerHealth = 0.1f;
    Material glowMat, mistMat, warpMat; Texture2D viewTex; float widen = 1f; bool viewOn; Transform mist, mist2, warp; Light lt; ParticleSystem motes; AudioSource hum;
    float open = 0.25f, openTarget = 0.25f; bool armed = true, crossed, cutscene; string hint; float hintA, bars, flashA;
    DarkKnightAI boss; KnightController kc;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Spawn()
    {
        if (CharacterForm.IsSamurai || !FindAnyObjectByType<DarkKnightAI>() || !FindAnyObjectByType<TransformationArrival>() || FindAnyObjectByType<WeepingPortal>()) return;
        var kc = FindAnyObjectByType<KnightController>(); if (!kc) return;
        // far out on dry ground: try a ring of spots, keep the one furthest from the knight that has land under it
        Vector3 best = Vector3.zero; float bestD = -1f; var water = FindAnyObjectByType<WaterSurface>(); float wy = water ? water.transform.position.y : -999f;
        for (int i = 0; i < 48; i++)
        {
            float a = i * Mathf.PI * 2f / 48f; var c = new Vector3(Mathf.Cos(a) * (19f + (i % 3) * 3f), 60f, Mathf.Sin(a) * (19f + (i % 3) * 3f));
                        // ground, not treetops: the terrain if there is one, otherwise the LOWEST hit straight down
            Vector3 gp; var ter = Terrain.activeTerrain;
            if (ter) gp = new Vector3(c.x, ter.SampleHeight(c) + ter.transform.position.y, c.z);
            else { var hits = Physics.RaycastAll(c, Vector3.down, 120f, ~0, QueryTriggerInteraction.Ignore); if (hits.Length == 0) continue; gp = hits[0].point; foreach (var h in hits) if (h.point.y < gp.y) gp = h.point; }
            if (gp.y > kc.transform.position.y + 3f) continue;
            if (Blocked(gp, ter)) continue;                                                                 // clear ground, no trees in the way
            float d = Vector3.Distance(gp, kc.transform.position); if (d > bestD) { bestD = d; best = gp; }
        }
        if (bestD < 0f) best = kc.transform.position + kc.transform.forward * 25f;
        var g = new GameObject("Weeping Portal"); g.transform.position = best;
        var look = Vector3.zero - best; look.y = 0f; g.transform.rotation = Quaternion.LookRotation(look.sqrMagnitude > 0.01f ? look : Vector3.forward);   // faces the glade
        g.AddComponent<WeepingPortal>();
    }

    // a spot is blocked if a tree (terrain tree or any tall object) stands within 4.5 m of it or on the line back to the glade centre
    static bool Blocked(Vector3 p, Terrain ter)
    {
        var mid = new Vector3(0f, p.y, 0f);
        bool Near(Vector3 q, float rad) { var a = new Vector2(q.x - p.x, q.z - p.z); if (a.magnitude < rad) return true; var ab = new Vector2(mid.x - p.x, mid.z - p.z); float t = Mathf.Clamp01(Vector2.Dot(a, ab) / ab.sqrMagnitude); return (a - ab * t).magnitude < 2.2f && t < 0.5f; }
        if (ter) foreach (var ti in ter.terrainData.treeInstances) { var wp = Vector3.Scale(ti.position, ter.terrainData.size) + ter.transform.position; if (Near(wp, 4.5f)) return true; }
        foreach (var r in FindObjectsByType<MeshRenderer>(FindObjectsSortMode.None)) { var b = r.bounds; if (b.size.y > 3f && b.size.y < 60f && Near(b.center, 4.5f + Mathf.Min(b.extents.x, 3f))) return true; }
        return false;
    }

    // ---------- visuals ----------
    static float Fbm(float x, float y) { float s = 0f, a = 0.5f; for (int i = 0; i < 4; i++) { s += a * Mathf.PerlinNoise(x, y); x *= 2.1f; y *= 2.1f; a *= 0.5f; } return s; }

    // rip in space: jagged vertical tear, deep nebula + stars inside, crackling white-violet rim
    static Texture2D PortalTex(Texture2D view = null)
    {
        int W = 256, H = 640; var t = new Texture2D(W, H, TextureFormat.RGBA32, true) { wrapMode = TextureWrapMode.Clamp };
        var px = new Color[W * H]; var rnd = new System.Random(7);
        for (int y = 0; y < H; y++) for (int x = 0; x < W; x++)
        {
            float v = y / (float)H, u = x / (float)W * 2f - 1f;
            float hw = 0.62f * Mathf.Pow(Mathf.Sin(Mathf.PI * v), 0.9f) * (0.7f + 0.6f * Fbm(v * 6f, 1.3f));         // tear half-width
            hw *= 0.85f + 0.3f * Mathf.PerlinNoise(v * 40f, u > 0 ? 3f : 9f);                                       // jagged edges
            float cx = 0.12f * (Fbm(v * 3f, 5f) - 0.5f) * 2f;                                                        // tear wanders
            float d = Mathf.Abs(u - cx) / Mathf.Max(hw, 0.001f);
            float a = Mathf.Clamp01((1f - d) / 0.08f);
            float neb = Fbm(u * 2.5f + 11f, v * 4f), neb2 = Fbm(u * 5f + 3f, v * 7f + 2f);
            var col = Color.Lerp(new Color(0.02f, 0.01f, 0.06f), new Color(0.35f, 0.12f, 0.7f), neb * neb * 1.6f);
            col = Color.Lerp(col, new Color(0.1f, 0.5f, 0.9f), Mathf.Clamp01(neb2 - 0.45f) * 1.8f);
            col += new Color(0.9f, 0.85f, 1f) * Mathf.Pow(Mathf.Clamp01(1f - d), 6f) * 0.8f;                          // bright seam
            float rim = Mathf.Clamp01(1f - Mathf.Abs(d - 0.9f) / 0.12f) * (0.6f + 0.8f * Mathf.PerlinNoise(v * 60f, u * 8f));
            if (view) { var vc = view.GetPixelBilinear(0.5f + u * 0.12f, v); col = vc * 1.1f + new Color(0.6f, 0.55f, 1f) * Mathf.Pow(Mathf.Clamp01(d), 4f) * 0.5f; }   // the far shore seen through the tear
            col += new Color(0.85f, 0.8f, 1f) * rim * 1.6f;
            px[y * W + x] = new Color(col.r, col.g, col.b, a);
        }
        for (int i = 0; i < (view ? 0 : 900); i++) { int x = rnd.Next(W), y = rnd.Next(H); if (px[y * W + x].a > 0.9f) { float s = 0.6f + (float)rnd.NextDouble() * 1.4f; px[y * W + x] += new Color(s, s, s, 0f); } }   // stars
        t.SetPixels(px); t.Apply(true); return t;
    }

    // swirl normal map for the warp ring (AG-packed so HDRP's unpack reads it)
    static Texture2D SwirlNormal()
    {
        int n = 256; var t = new Texture2D(n, n, TextureFormat.RGBA32, true, true) { wrapMode = TextureWrapMode.Clamp }; var px = new Color[n * n];
        for (int y = 0; y < n; y++) for (int x = 0; x < n; x++)
        {
            float u = x / (float)n * 2f - 1f, v = y / (float)n * 2f - 1f, r = Mathf.Sqrt(u * u + v * v);
            float k = Mathf.Clamp01(1f - r) * Mathf.Clamp01(r * 3f) * 1.4f; float ang = Mathf.Atan2(v, u) + 1.2f;   // tangential + inward pull
            float nx = Mathf.Cos(ang) * k, ny = Mathf.Sin(ang) * k;
            px[y * n + x] = new Color(1f, ny * 0.5f + 0.5f, 0f, nx * 0.5f + 0.5f);
        }
        t.SetPixels(px); t.Apply(true); return t;
    }

    static Material Warp()
    {
        var m = new Material(Shader.Find("Universal Render Pipeline/Lit"));
        m.SetFloat("_Surface", 1f); m.SetFloat("_BlendMode", 0f); m.SetFloat("_DoubleSidedEnable", 1f); m.SetFloat("_CullMode", 0f);
        m.SetFloat("_RefractionModel", 3f); m.SetFloat("_Ior", 1.35f); m.SetFloat("_Thickness", 0.6f);
        m.SetColor("_BaseColor", new Color(1f, 1f, 1f, 0f)); m.SetColor("_TransmittanceColor", Color.white); m.SetFloat("_Smoothness", 0.4f); m.SetFloat("_Metallic", 0f);
        m.SetTexture("_BumpMap", SwirlNormal()); m.SetFloat("_NormalScale", 2f); m.EnableKeyword("_NORMALMAP");
        HDMaterial.ValidateMaterial(m); return m;
    }
    static Texture2D MistTex()
    {
        int n = 256; var t = new Texture2D(n, n, TextureFormat.RGBA32, true) { wrapMode = TextureWrapMode.Clamp }; var px = new Color[n * n];
        for (int y = 0; y < n; y++) for (int x = 0; x < n; x++)
        {
            float u = x / (float)n * 2f - 1f, v = y / (float)n * 2f - 1f, r = Mathf.Sqrt(u * u + v * v), ang = Mathf.Atan2(v, u);
            float swirl = Fbm(Mathf.Cos(ang + r * 4f) * 2f + 5f, Mathf.Sin(ang + r * 4f) * 2f + 9f);
            float a = Mathf.Clamp01(1f - r) * swirl * swirl; px[y * n + x] = new Color(a, a, a, a);
        }
        t.SetPixels(px); t.Apply(true); return t;
    }

    static Material Unlit(Texture2D tex, bool additive, float level)
    {
        var m = new Material(Shader.Find("Universal Render Pipeline/Unlit"));
        m.SetFloat("_Surface", 1f); m.SetFloat("_BlendMode", additive ? 1f : 0f); m.SetFloat("_DoubleSidedEnable", 1f); m.SetFloat("_CullMode", 0f);
        m.SetTexture("_BaseMap", tex); m.SetColor("_BaseColor", Color.white);
        // glow via emission with exposure weight 0, so it reads as light at daylight exposure (plain unlit colour went black)
        m.SetTexture("_EmissionMap", tex); m.SetColor("_EmissiveColor", Color.white * level); m.SetFloat("_EmissiveExposureWeight", 0f); m.SetFloat("_UseEmissiveIntensity", 0f);
        m.EnableKeyword("_EMISSIVE_COLOR_MAP"); HDMaterial.ValidateMaterial(m); return m;
    }

    Transform Quad(string n, Material m, Vector3 scale, float z)
    {
        var q = GameObject.CreatePrimitive(PrimitiveType.Quad); q.name = n; Destroy(q.GetComponent<Collider>());
        q.transform.SetParent(transform, false); q.transform.localPosition = new Vector3(0f, height * 0.5f + 0.1f, z); q.transform.localScale = scale;
        var r = q.GetComponent<MeshRenderer>(); r.sharedMaterial = m; r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; return q.transform;
    }

    void Start()
    {
        boss = FindAnyObjectByType<DarkKnightAI>(); kc = FindAnyObjectByType<KnightController>();
        var sv = Resources.Load<Texture2D>("ShoreView"); if (sv && sv.isReadable) viewTex = PortalTex(sv);
        glowMat = Unlit(PortalTex(), false, 2f); var mt = MistTex(); mistMat = Unlit(mt, true, 0.6f);
        Quad("Portal Glow", glowMat, new Vector3(width, height, 1f), 0f);
        mist = Quad("Portal Mist", mistMat, new Vector3(width * 1.15f, height * 1.05f, 1f), -0.05f);
        mist2 = Quad("Portal Mist 2", Unlit(mt, true, 0.4f), new Vector3(width * 0.9f, height * 0.95f, 1f), 0.05f);
        mist.localScale = new Vector3(width * 0.7f, height * 1.1f, 1f); mist2.localScale = new Vector3(width * 0.5f, height, 1f);
        lt = new GameObject("Portal Light").AddComponent<Light>(); lt.transform.SetParent(transform, false); lt.transform.localPosition = new Vector3(0f, height * 0.5f, 1.2f);
        lt.type = LightType.Point; lt.color = new Color(0.72f, 0.6f, 1f); lt.range = 14f; lt.shadows = LightShadows.None;
        // motes drifting out of the light
        var pg = new GameObject("Portal Motes"); pg.transform.SetParent(transform, false); pg.transform.localPosition = new Vector3(0f, height * 0.5f, 0.2f);
        motes = pg.AddComponent<ParticleSystem>(); var mm = motes.main; mm.startLifetime = new ParticleSystem.MinMaxCurve(2.5f, 5f); mm.startSpeed = new ParticleSystem.MinMaxCurve(0.15f, 0.6f);
        mm.startSize = new ParticleSystem.MinMaxCurve(0.03f, 0.08f); mm.maxParticles = 400; mm.simulationSpace = ParticleSystemSimulationSpace.World;
        var sh = motes.shape; sh.shapeType = ParticleSystemShapeType.Box; sh.scale = new Vector3(width * 0.8f, height * 0.8f, 0.2f);
        var no = motes.noise; no.enabled = true; no.strength = 0.4f; no.frequency = 0.3f;
        var dot = new Texture2D(32, 32, TextureFormat.RGBA32, true); var dp = new Color[32 * 32];
        for (int y = 0; y < 32; y++) for (int x = 0; x < 32; x++) { float d = Vector2.Distance(new Vector2(x, y), new Vector2(15.5f, 15.5f)) / 16f; float a = Mathf.Clamp01(1f - d); a *= a; dp[y * 32 + x] = new Color(a, a, a, a); }
        dot.SetPixels(dp); dot.Apply(); var pr = pg.GetComponent<ParticleSystemRenderer>(); pr.sharedMaterial = Unlit(dot, true, 3f);
        // low cold hum, spatial
        hum = gameObject.AddComponent<AudioSource>(); hum.clip = Hum(); hum.loop = true; hum.spatialBlend = 1f; hum.minDistance = 3f; hum.maxDistance = 45f; hum.rolloffMode = AudioRolloffMode.Logarithmic; hum.Play();
    }

    static AudioClip Hum()
    {
        int sr = 44100, n = sr * 6; var d = new float[n]; var rnd = new System.Random(5); float lp = 0f;
        for (int i = 0; i < n; i++) { float t = i / (float)sr; lp += 0.02f * ((float)rnd.NextDouble() * 2f - 1f - lp);
            d[i] = 0.25f * Mathf.Sin(2f * Mathf.PI * 55f * t) * (0.8f + 0.2f * Mathf.Sin(t * 1.0472f * 2f)) + 0.12f * Mathf.Sin(2f * Mathf.PI * 82.5f * t) + lp * 1.5f; }
        var c = AudioClip.Create("Portal Hum", n, 1, sr, false); c.SetData(d, 0); return c;
    }

    // ---------- behaviour ----------
    void Update()
    {
        open = Mathf.MoveTowards(open, openTarget, Time.unscaledDeltaTime * 0.8f);
        float flick = 0.9f + 0.1f * Mathf.PerlinNoise(Time.time * 2f, 3f);
        glowMat.SetColor("_EmissiveColor", Color.white * (viewOn ? 1.15f : Mathf.Lerp(0.5f, 2.2f, open) * flick));
        transform.localScale = Vector3.one * Mathf.Lerp(0.55f, 1f, open) * widen;
                mist.Rotate(0f, 0f, Time.deltaTime * 9f, Space.Self); mist2.Rotate(0f, 0f, -Time.deltaTime * 14f, Space.Self);
        lt.intensity = Mathf.Lerp(3000f, 60000f, open) * flick; var em = motes.emission; em.rateOverTime = Mathf.Lerp(6f, 60f, open);
        hum.volume = Mathf.Lerp(0.15f, 0.7f, open); hum.pitch = Mathf.Lerp(0.85f, 1f, open);
        hintA = Mathf.MoveTowards(hintA, hint != null && !cutscene ? 1f : 0f, Time.unscaledDeltaTime * 2f);
        bars = Mathf.MoveTowards(bars, cutscene ? 1f : 0f, Time.unscaledDeltaTime * 2.5f);

        if (!kc || CharacterForm.IsSamurai) return;
        if (armed && boss && !boss.IsDead && boss.Health <= boss.maxHealth * triggerHealth) { armed = false; StartCoroutine(Cutscene()); }
        if (!armed && !cutscene && !crossed)
        {
            var d = kc.transform.position - transform.position; d.y = 0f;
            if (d.magnitude < 1.6f) StartCoroutine(Cross());
        }
    }

    // boss at 10%: he staggers, the rip tears open, he flees across the glade and vanishes into it - shot like a film
    IEnumerator Cutscene()
    {
        cutscene = true; Held = true; KnightInput.Locked = true; KnightInput.ScriptedDir = Vector3.zero;
        var cam = Camera.main; var tpc = cam ? cam.GetComponent<ThirdPersonCamera>() : null; if (tpc) { tpc.LockTarget = null; tpc.enabled = false; }
        float fov0 = cam.fieldOfView; var bt = boss.transform;
        Haptics.Pulse(0.9f, 0.6f, 0.5f); Haptics.Flash(new Color(0.6f, 0.5f, 1f), 1.5f);
        boss.CinematicRecoil();
        Vector3 Head(Transform t) => t.position + Vector3.up * 1.7f;
        // SHOT 1 (slow-mo): low push-in on the staggering boss, 3/4 front
        Time.timeScale = 0.3f;
        var toK = kc.transform.position - bt.position; toK.y = 0f; toK.Normalize(); var side = Vector3.Cross(Vector3.up, toK);
        Vector3 s1a = bt.position + toK * 4.2f + side * 1.6f + Vector3.up * 0.9f, s1b = bt.position + toK * 2.8f + side * 1.1f + Vector3.up * 1.1f;
        for (float t = 0; t < 1.6f; t += Time.unscaledDeltaTime)
        {
            float k = Mathf.SmoothStep(0f, 1f, t / 1.6f); cam.transform.position = Vector3.Lerp(s1a, s1b, k);
            cam.transform.rotation = Quaternion.LookRotation(Head(bt) - cam.transform.position); cam.fieldOfView = Mathf.Lerp(fov0, fov0 * 0.75f, k); yield return null;
        }
        Time.timeScale = 1f; cam.fieldOfView = fov0;
        // SHOT 2: the rip tears wide open, slow dolly toward it, he turns his head to it
        openTarget = 1f; Haptics.Pulse(0.6f, 0.9f, 0.6f);
        var toP = transform.position - bt.position; toP.y = 0f; var dir = toP.normalized; var pside = Vector3.Cross(Vector3.up, dir);
        var open2 = -transform.position; open2.y = 0f; open2.Normalize();                          // the rip-opening shot looks out from the glade centre (open water, no trees)
        Vector3 c2a = transform.position + open2 * 9f + Vector3.up * 1.2f, c2b = transform.position + open2 * 6f + Vector3.up * 1.6f;
        for (float t = 0; t < 1.8f; t += Time.unscaledDeltaTime)
        {
            float k = Mathf.SmoothStep(0f, 1f, t / 1.8f); cam.transform.position = Vector3.Lerp(c2a, c2b, k);
            if (!viewOn && t > 0.8f && viewTex) { viewOn = true; glowMat.SetTexture("_BaseMap", viewTex); glowMat.SetTexture("_EmissionMap", viewTex); flashA = 0.6f; Haptics.Pulse(0.5f, 0.8f, 0.3f); }   // the tear clears onto the sunset shore
            if (viewOn) widen = Mathf.MoveTowards(widen, 1.35f, Time.unscaledDeltaTime * 0.6f);
            cam.transform.rotation = Quaternion.LookRotation(transform.position + Vector3.up * height * 0.5f - cam.transform.position) * Quaternion.Euler(0f, 0f, -3f * k); yield return null;
        }
        // SHOT 3: he flees - tracking side-dolly alongside him, low, the rip glowing ahead in frame
        Held = false; boss.CinematicFlee(transform);
        Vector3 vel = Vector3.zero; cam.transform.position = bt.position - dir * 3.5f + pside * 3f + Vector3.up * 1.3f;
        for (float t = 0; t < 9f; t += Time.deltaTime)
        {
            var rem = transform.position - bt.position; rem.y = 0f; if (rem.magnitude < 2.6f) break;
            var d = rem.normalized; var sd = Vector3.Cross(Vector3.up, d);
            // cut between angles: side track -> his eyes (shaky) -> tight over-shoulder -> low ground pass -> his eyes to the rip
            var rip = transform.position + Vector3.up * height * 0.5f; int shot = (int)(t / 1.3f) % 5; float sh = Time.time * 22f;
            if (false)
            {   var hb = boss.GetComponent<Animator>() ? boss.GetComponent<Animator>().GetBoneTransform(HumanBodyBones.Head) : null; var eye = hb ? hb.position : Head(bt);
                var jit = new Vector3(Mathf.PerlinNoise(sh, 1f) - 0.5f, Mathf.Abs(Mathf.Sin(sh * 0.45f)) * 0.8f - 0.4f, 0f) * 0.07f;   // footfall bob + shake
                cam.transform.position = eye + d * 0.3f + jit; cam.transform.rotation = Quaternion.LookRotation(rip - cam.transform.position) * Quaternion.Euler(jit.y * 40f, 0f, (Mathf.PerlinNoise(sh * 0.3f, 4f) - 0.5f) * 6f);
                cam.fieldOfView = fov0 * 1.15f; vel = Vector3.zero;
            }
            else
            {   Vector3 want = shot == 1 ? bt.position + d * 2.6f + sd * 0.5f + Vector3.up * 1.6f + new Vector3(Mathf.PerlinNoise(sh, 1f) - 0.5f, Mathf.PerlinNoise(sh, 7f) - 0.5f, 0f) * 0.12f   // backing away in front of him, handheld shake
                             : shot == 4 ? bt.position - d * 6f + sd * 4f + Vector3.up * 6f                 // high crane: him and the rip
                             : shot == 0 ? bt.position - d * 3.2f + sd * 2.6f + Vector3.up * 1.4f          // side track
                             : shot == 2 ? bt.position - d * 1.1f + sd * 0.55f + Vector3.up * 1.85f         // close over his shoulder
                             : bt.position + d * 3.5f - sd * 1.2f + Vector3.up * 0.25f;                     // low, ahead: he charges past
                if ((int)((t - Time.deltaTime) / 1.3f) % 5 != shot) { cam.transform.position = want; vel = Vector3.zero; }   // hard cut
                cam.transform.position = Vector3.SmoothDamp(cam.transform.position, want, ref vel, 0.12f);
                var aim = shot == 2 ? rip : shot == 3 || shot == 1 ? Head(bt) : Vector3.Lerp(Head(bt), rip, 0.35f);
                cam.transform.rotation = Quaternion.Slerp(cam.transform.rotation, Quaternion.LookRotation(aim - cam.transform.position), shot == 3 || shot == 1 ? 1f : 1f - Mathf.Exp(-10f * Time.deltaTime));
                cam.fieldOfView = shot == 2 ? fov0 * 0.85f : fov0;
            }
            yield return null;
        }
        // SHOT 4: he plunges through - flash, rumble, the rip swallows him; hold on the rip
        Haptics.Pulse(1f, 1f, 0.7f); Haptics.Flash(Color.white, 0.8f); flashA = 1f;
        boss.gameObject.SetActive(false); var bh = FindAnyObjectByType<BossHud>(); if (bh) bh.gameObject.SetActive(false);
        for (float t = 0; t < 1.6f; t += Time.deltaTime)
        {
            var c = transform.position - dir * 5.5f + Vector3.up * 1.6f; cam.transform.position = Vector3.Lerp(cam.transform.position, c, Time.deltaTime * 1.5f);
            cam.transform.rotation = Quaternion.Slerp(cam.transform.rotation, Quaternion.LookRotation(transform.position + Vector3.up * height * 0.5f - cam.transform.position), Time.deltaTime * 4f);
            cam.fieldOfView = Mathf.Lerp(cam.fieldOfView, fov0, Time.deltaTime * 2f); yield return null;
        }
        // back to the player, facing the rip
        cam.fieldOfView = fov0;
        if (tpc) { var v = transform.position - kc.transform.position; tpc.SetYaw(Mathf.Atan2(v.x, v.z) * Mathf.Rad2Deg); tpc.enabled = true; }
        KnightInput.Locked = false; cutscene = false;
        hint = "Follow him through the rip";
    }
    IEnumerator Cross()
    {
        crossed = true; hint = null; Held = false;
        Haptics.Pulse(1f, 1f, 0.6f); Haptics.Flash(Color.white, 1f);
        TransformationArrival.Pending = true;                                      // he arrives through the light in the real forest and transforms there
        ScreenFader.Travel("KnightSunsetShore", new Color(0.85f, 0.8f, 1f));
        openTarget = 0f;
        for (float t = 0; t < 3f; t += Time.deltaTime) yield return null;
        gameObject.SetActive(false);   // the tear closes behind him
    }

    void OnGUI()
    {
        if (flashA > 0.001f) { flashA = Mathf.MoveTowards(flashA, 0f, Time.unscaledDeltaTime * 2.5f); GUI.color = new Color(0.85f, 0.8f, 1f, flashA); GUI.DrawTexture(new Rect(0, 0, Screen.width, Screen.height), Texture2D.whiteTexture); GUI.color = Color.white; }
        if (bars > 0.001f)
        {
            float h = Screen.height * 0.11f * Mathf.SmoothStep(0f, 1f, bars); GUI.color = Color.black;
            GUI.DrawTexture(new Rect(0, 0, Screen.width, h), Texture2D.whiteTexture); GUI.DrawTexture(new Rect(0, Screen.height - h, Screen.width, h), Texture2D.whiteTexture); GUI.color = Color.white;
        }
        if (hintA > 0.01f && hint != null)
        {
            var st = new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleCenter, fontSize = 30, fontStyle = FontStyle.Bold }; st.normal.textColor = new Color(0.85f, 0.92f, 1f, hintA);
            GUI.Label(new Rect(0, Screen.height * 0.78f, Screen.width, 50), hint, st);
        }
    }
}
