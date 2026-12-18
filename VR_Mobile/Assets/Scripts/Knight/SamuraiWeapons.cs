using UnityEngine;

// In samurai form the knight's longsword becomes a katana and the staff a naginata. Built procedurally on the same weapon
// transforms (so grips, attacks and hitboxes are unchanged); the original meshes are hidden while he is the samurai.
[RequireComponent(typeof(KnightController))]
public class SamuraiWeapons : MonoBehaviour
{
    KnightController kc; GameObject katana, naginata; Renderer[] swordR, staffR; bool built, wasSamurai;

    void Start() { kc = GetComponent<KnightController>(); }

    static Material Mat(Color c, float metal, float smooth)
    {
        var m = new Material(Shader.Find("Universal Render Pipeline/Lit")); m.SetColor("_BaseColor", c); m.SetFloat("_Metallic", metal); m.SetFloat("_Smoothness", smooth); return m;
    }
    static void Piece(Transform parent, PrimitiveType t, Vector3 pos, Quaternion rot, Vector3 size, Material m)
    {
        var g = GameObject.CreatePrimitive(t); Destroy(g.GetComponent<Collider>());
        g.transform.SetPositionAndRotation(pos, rot); g.transform.localScale = size; g.GetComponent<Renderer>().sharedMaterial = m;
        g.transform.SetParent(parent, true);
    }
    // curved blade from 'from' along dir, bending toward 'edgeUp' over its length
    static void Blade(Transform p, Vector3 from, Vector3 dir, Vector3 bendAxis, float len, float width, int segs, float totalBend, Material m)
    {
        var pos = from; var d = dir;
        for (int i = 0; i < segs; i++)
        {
            float l = len / segs;
            var rot = Quaternion.LookRotation(d, Vector3.Cross(d, bendAxis).sqrMagnitude > 1e-4f ? Vector3.Cross(d, bendAxis) : Vector3.up);
            Piece(p, PrimitiveType.Cube, pos + d * l * 0.5f, rot, new Vector3(0.006f, width * Mathf.Lerp(1f, 0.6f, (float)i / segs), l * 1.04f), m);
            pos += d * l; d = Quaternion.AngleAxis(totalBend / segs, bendAxis) * d;
        }
    }

    void Build()
    {
        built = true;
        var steel = Mat(new Color(0.78f, 0.8f, 0.83f), 1f, 0.92f); var gold = Mat(new Color(1f, 0.77f, 0.34f), 1f, 0.85f);
        var black = Mat(new Color(0.03f, 0.03f, 0.035f), 0f, 0.45f); var lacquer = Mat(new Color(0.35f, 0.03f, 0.02f), 0f, 0.8f);
        if (kc.sword && kc.BladeReady)
        {   // katana: long wrapped tsuka, round gold tsuba, gently curved blade
            var A = kc.sword.TransformPoint(kc.BladeA); var B = kc.sword.TransformPoint(kc.BladeB);
            var dir = (B - A).normalized; float L = Vector3.Distance(A, B);
            var side = Vector3.Cross(dir, kc.sword.up).sqrMagnitude > 1e-3f ? Vector3.Cross(dir, kc.sword.up).normalized : Vector3.Cross(dir, kc.sword.right).normalized;
            katana = new GameObject("Katana"); katana.transform.position = A;
            Piece(katana.transform, PrimitiveType.Cube, A - dir * 0.16f, Quaternion.LookRotation(dir), new Vector3(0.032f, 0.036f, 0.3f), black);
            Piece(katana.transform, PrimitiveType.Cylinder, A, Quaternion.LookRotation(dir) * Quaternion.Euler(90, 0, 0), new Vector3(0.085f, 0.006f, 0.085f), gold);
            Blade(katana.transform, A, dir, side, Mathf.Max(L, 0.72f), 0.032f, 6, 9f, steel);
            katana.transform.SetParent(kc.sword, true);
            swordR = kc.sword.GetComponentsInChildren<Renderer>(true);
        }
        var sm = kc.StaffMeshT;
        if (sm)
        {   // naginata: lacquered pole, gold collar, long curved blade at the upper end
            var A = sm.TransformPoint(kc.StaffA); var B = sm.TransformPoint(kc.StaffB);
            var dir = (B - A).normalized; float P = Vector3.Distance(A, B);
            var side = Vector3.Cross(dir, sm.right).sqrMagnitude > 1e-3f ? Vector3.Cross(dir, sm.right).normalized : Vector3.Cross(dir, sm.forward).normalized;
            naginata = new GameObject("Naginata"); naginata.transform.position = A;
            Piece(naginata.transform, PrimitiveType.Cylinder, (A + B) * 0.5f, Quaternion.LookRotation(dir) * Quaternion.Euler(90, 0, 0), new Vector3(0.04f, P * 0.5f, 0.04f), lacquer);
            Piece(naginata.transform, PrimitiveType.Cylinder, B, Quaternion.LookRotation(dir) * Quaternion.Euler(90, 0, 0), new Vector3(0.055f, 0.035f, 0.055f), gold);
            Piece(naginata.transform, PrimitiveType.Cylinder, A, Quaternion.LookRotation(dir) * Quaternion.Euler(90, 0, 0), new Vector3(0.05f, 0.03f, 0.05f), gold);
            Blade(naginata.transform, B, dir, side, 0.6f, 0.05f, 7, 28f, steel);
            naginata.transform.SetParent(sm, true);
            staffR = sm.GetComponentsInChildren<Renderer>(true);
        }
    }

    // AAA cut feel: short gold afterimage trails on the blade tips while attacking
    // cut FX: a stream of hot golden sparks + tiny flashes thrown off the blade tip while attacking (replaces the white trail)
    readonly System.Collections.Generic.List<ParticleSystem> trails = new();
    void Trail(Transform parent, Vector3 worldTip, float width)
    {
        if (!kc.sparkMaterial) return;
        var ps = new GameObject("Cut Sparks").AddComponent<ParticleSystem>(); ps.transform.SetParent(parent, false); ps.transform.position = worldTip; ps.Stop();
        var m = ps.main; m.simulationSpace = ParticleSystemSimulationSpace.World; m.startLifetime = new ParticleSystem.MinMaxCurve(0.08f, 0.25f);
        m.startSpeed = new ParticleSystem.MinMaxCurve(0.5f, 3.5f); m.startSize = new ParticleSystem.MinMaxCurve(0.004f, 0.009f); m.gravityModifier = 0.8f; m.maxParticles = 600;
        var em = ps.emission; em.rateOverTime = 0f; em.rateOverDistance = 10f;   // more sparks the faster the blade moves
        var sh = ps.shape; sh.shapeType = ParticleSystemShapeType.Sphere; sh.radius = 0.04f;
        var r = ps.GetComponent<ParticleSystemRenderer>(); r.sharedMaterial = kc.sparkMaterial; r.renderMode = ParticleSystemRenderMode.Stretch; r.velocityScale = 0.012f; r.lengthScale = 1f;
        r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        trails.Add(ps);
    }    // Phantom-Blade combat grade: darker, desaturated, contrasty, warm-red tint, heavy vignette, thicker haze while the boss fight is live
    UnityEngine.Rendering.Volume grade; bool inFight;
    void Grade(bool on)
    {
        if (!grade)
        {
            var p = ScriptableObject.CreateInstance<UnityEngine.Rendering.VolumeProfile>();
            var ca = p.Add<UnityEngine.Rendering.Universal.ColorAdjustments>(true); ca.saturation.Override(-15f); ca.contrast.Override(16f); ca.colorFilter.Override(new Color(1f, 0.93f, 0.88f)); ca.postExposure.Override(0.35f);
            var vg = p.Add<UnityEngine.Rendering.Universal.Vignette>(true); vg.intensity.Override(0.28f); vg.smoothness.Override(0.5f);
            var fog = p.Add<UnityEngine.Rendering.HighDefinition.Fog>(true); fog.meanFreePath.Override(130f); fog.albedo.Override(new Color(0.62f, 0.55f, 0.5f));
            var sm = p.Add<UnityEngine.Rendering.Universal.ShadowsMidtonesHighlights>(true); sm.shadows.Override(new Vector4(0.9f, 0.88f, 0.95f, 0.05f));
            grade = new GameObject("Combat Grade").AddComponent<UnityEngine.Rendering.Volume>(); grade.isGlobal = true; grade.priority = 40; grade.sharedProfile = p; grade.weight = 0f;
        }
        grade.weight = Mathf.MoveTowards(grade.weight, on ? 1f : 0f, Time.unscaledDeltaTime * 0.6f);
    }
    RuntimeAnimatorController knightCtl; bool usingSamMoves;
    ThirdPersonCamera tpc; float nextFind; System.Collections.Generic.List<GameObject> companions; Light rim;

    void LateUpdate()
    {
        bool sam = CharacterForm.IsSamurai;
        // samurai move-set (EEJANAI free sword pack) swapped onto the shared animator when he transforms
        var an = GetComponent<Animator>();
        if (an && sam != usingSamMoves)
        {
            if (!knightCtl) knightCtl = an.runtimeAnimatorController;
            var ov = Resources.Load<RuntimeAnimatorController>("SamuraiMoves");
            if (ov) { an.runtimeAnimatorController = sam ? ov : knightCtl; usingSamMoves = sam; }
        }
        if (sam && built && trails.Count == 0)
        {
            if (katana && kc.sword) Trail(katana.transform, kc.sword.TransformPoint(kc.BladeB), 0.14f);
            if (naginata && kc.StaffMeshT) Trail(naginata.transform, kc.StaffMeshT.TransformPoint(kc.StaffB) + (kc.StaffMeshT.TransformPoint(kc.StaffB) - kc.StaffMeshT.TransformPoint(kc.StaffA)).normalized * 0.55f, 0.16f);
        }
        Grade(inFight);
        foreach (var t in trails) if (t) { bool on = sam && kc.Attacking; if (on && !t.isEmitting) t.Play(); else if (!on && t.isEmitting) t.Stop(true, ParticleSystemStopBehavior.StopEmitting); }
        if (rim && rim.enabled && tpc)   // rim light from behind the fighters, back toward the camera: silhouettes pop
        { var c = transform.position + Vector3.up * 1.4f; var away = (c - tpc.transform.position); away.y = 0f; rim.transform.position = c + away.normalized * 2.5f + Vector3.up * 1.6f; rim.transform.LookAt(c); }
        if (Time.time > nextFind)
        {   // soft camera framing on the nearest live enemy
            nextFind = Time.time + 0.5f; if (!tpc) tpc = FindAnyObjectByType<ThirdPersonCamera>();
            var boss = FindAnyObjectByType<DarkKnightAI>();
            if (tpc && sam) { tpc.attackZoom = 0.68f; tpc.attackFovPunch = -11f; tpc.attackSideYaw = 22f; tpc.attackRoll = 6f; tpc.lagSharpness = 6f;
                // wide duel framing (Phantom Blade style): further back, lower, player on the left third, enemy in view
                tpc.distance = 5.4f; tpc.maxDistance = Mathf.Max(tpc.maxDistance, 7f); tpc.shoulderOffset = 1.15f; tpc.pivotOffset = new Vector3(0f, 1.55f, 0f); tpc.attackZoom = 0.82f; }   // tighter, punchier action camera
            bool fight = boss && !boss.IsDead && boss.InFight;
            if (companions == null) { companions = new System.Collections.Generic.List<GameObject>(); foreach (var h in FindObjectsByType<HorseFollow>(FindObjectsSortMode.None)) companions.Add(h.gameObject); foreach (var w in FindObjectsByType<WolfFollow>(FindObjectsSortMode.None)) companions.Add(w.gameObject); }
            foreach (var g in companions) if (g && !MountedCombat.Companions && g.activeSelf == fight) g.SetActive(!fight);   // no wolf/horse in boss fights
            if (sam && fight && !rim) { rim = new GameObject("Combat Rim Light").AddComponent<Light>(); rim.type = LightType.Spot; rim.gameObject.AddComponent<UnityEngine.Rendering.HighDefinition.HDAdditionalLightData>(); rim.lightUnit = UnityEngine.Rendering.LightUnit.Lumen; rim.intensity = 16000f; rim.range = 9f; rim.spotAngle = 70f; rim.useColorTemperature = true; rim.colorTemperature = 4200f; }
            if (rim) rim.enabled = sam && fight;
            inFight = sam && fight;
            if (tpc) tpc.FrameTarget = boss && !boss.IsDead && boss.InFight ? boss.transform : null;
        }
        if (sam && !built) Build();
        if (sam == wasSamurai || !built) { wasSamurai = sam; return; }
        wasSamurai = sam;
        if (swordR != null) foreach (var r in swordR) if (r) r.enabled = !sam ^ (katana && r.transform.IsChildOf(katana.transform));
        foreach (var g in FindObjectsByType<MorningStarGrip>(FindObjectsInactive.Include, FindObjectsSortMode.None)) if (g.knight == kc && g.gameObject.activeSelf == sam) g.gameObject.SetActive(!sam);   // samurai never carries the mace
        if (kc.StaffMeshT) staffR = kc.StaffMeshT.GetComponentsInChildren<Renderer>(true);   // includes the morning star built after us
        if (staffR != null) foreach (var r in staffR) if (r)
        {   bool nag = naginata && r.transform.IsChildOf(naginata.transform), ms = r.name.StartsWith("MS ") || r.GetComponentInParent<MorningStarGrip>();
            r.enabled = sam ? nag : (kc.useMorningStar ? ms : !nag);   // samurai: naginata only; knight: mace (or staff)
        }
    }
}
