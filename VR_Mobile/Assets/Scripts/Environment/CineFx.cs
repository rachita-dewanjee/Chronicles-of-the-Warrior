using System.Collections;
using UnityEngine;
using UnityEngine.Rendering.HighDefinition; using UnityEngine.Rendering.Universal;

// Cinematic layer for boss scenes: hit-stop on big hits, boss intro orbit + title card, phase-2 storm at 50% boss
// health, and leaf bursts that sweep past the camera on wind gusts. Boots itself in any scene with the Dread Knight.
public class CineFx : MonoBehaviour
{
    static CineFx inst;
    DarkKnightAI boss; bool introDone, phase2; float stopUntil = -1f, prevScale = 1f;
    string title, sub; float cardA, bars; Font serif; bool centered;
    ParticleSystem leaves; float nextGust;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Boot() { UnityEngine.SceneManagement.SceneManager.sceneLoaded += (s, m) => Ensure(); Ensure(); }
    static void Ensure() { if (inst || !FindAnyObjectByType<DarkKnightAI>(FindObjectsInactive.Include)) return; inst = new GameObject("Cine FX").AddComponent<CineFx>(); }

    void Start()
    {
        boss = FindAnyObjectByType<DarkKnightAI>();
        if (TimeSkip.Continuing && UnityEngine.SceneManagement.SceneManager.GetActiveScene().name != "KnightSunsetShore") { introDone = true; phase2 = true; }   // fight carried over from the shore: no second intro / phase card
        serif = CoWFonts.OS(new[] { "Georgia", "Times New Roman" }, 64);
        if (UnityEngine.SceneManagement.SceneManager.GetActiveScene().name != "KnightChurch") BuildLeaves();   // no wind indoors
    }

    // ---------- 1. hit-stop ----------
    public static void HitStop(float seconds, float scale = 0.04f) { if (inst) inst.DoStop(seconds, scale); }
    void DoStop(float seconds, float scale)
    {
        if (stopUntil < 0f) { if (Time.timeScale < 0.9f) return; prevScale = Time.timeScale; }   // never fight a slow-mo already running
        stopUntil = Time.unscaledTime + seconds; Time.timeScale = scale;
    }

    // hero intro at the very start (after the title menu): slow low orbit around the knight with his title card
    public static KnightController Hero() { foreach (var k in FindObjectsByType<KnightController>(FindObjectsSortMode.None)) if (!k.GetComponentInParent<DarkKnightAI>() && k.GetComponent<KnightInput>()) return k; foreach (var k in FindObjectsByType<KnightController>(FindObjectsSortMode.None)) if (!k.GetComponentInParent<DarkKnightAI>()) return k; return null; }   // the player, never the boss rig
    public static void PlayHeroIntro() { if (!inst) inst = new GameObject("Cine FX").AddComponent<CineFx>(); inst.heroIntro = true; inst.introDone = true; inst.StartCoroutine(inst.HeroIntro()); }
    bool heroIntro;   // the opening cutscene owns the boss reveal: the old proximity intro must not run alongside it
    // opening cutscene after New Game: shot 1 reveals the Holy Knight, shot 2 reveals the Dread Knight across the glade
    IEnumerator HeroIntro()
    {
        yield return null; while (GameMenu.IsOpen) yield return null;
        var cam = Camera.main; var kc = Hero(); if (!cam || !kc) yield break; var tpc = cam.GetComponent<ThirdPersonCamera>();
        var boss = FindAnyObjectByType<DarkKnightAI>(); introDone = boss;   // the boss reveal happens here, not again later
        if (tpc) tpc.enabled = false; KnightInput.Locked = true; KnightInput.ScriptedDir = Vector3.zero; DarkKnightAI.Scripted = true;
        var kt = kc.transform; float fov0 = cam.fieldOfView, T = boss ? 10f : 5f; Haptics.Pulse(0.5f, 0.2f, 0.5f);
        for (float t = 0; t < T; t += Time.unscaledDeltaTime)
        {
            var k = kt.position; Vector3 pos, look; float fov;
            var toB = boss ? boss.transform.position - k : kt.forward; toB.y = 0f; var d = toB.sqrMagnitude > 0.01f ? toB.normalized : kt.forward; var sd = Vector3.Cross(Vector3.up, d);
            if (t < 5f)   // 1: low front dolly rising from his gauntlets to his helm
            {   float u = t / 5f, e = u * u * (3f - 2f * u); var f = kt.forward; f.y = 0f; f.Normalize(); var s = Vector3.Cross(Vector3.up, f);
                float ang = Mathf.Lerp(10f, 35f, e) * Mathf.Deg2Rad; var dc = sd * Mathf.Cos(ang) + d * Mathf.Sin(ang);   /* side-on, facing away from the boss: he never enters this frame */
                pos = k + dc * Mathf.Lerp(2.8f, 2.1f, e) + Vector3.up * Mathf.Lerp(0.5f, 1.4f, e); look = k + Vector3.up * Mathf.Lerp(1.1f, 1.7f, e); fov = Mathf.Lerp(40f, 30f, e);
                title = "THE HOLY KNIGHT"; sub = "Sworn Blade of the Sanctum of Light"; cardA = Mathf.Clamp01((t - 1f) * 1.5f) * Mathf.Clamp01((4.7f - t) * 2f); }
            else          // 2: over his shoulder, the lens finds the Dread Knight
            {   float u = (t - 5f) / 5f, e = u * u * (3f - 2f * u); var b = boss.transform.position; float dist = Mathf.Max(2f, Vector3.Distance(k, b));
                pos = k - d * Mathf.Lerp(1.4f, 1.1f, e) + sd * 0.75f + Vector3.up * 1.75f; look = b + Vector3.up * 1.7f; fov = Mathf.Lerp(42f, Mathf.Clamp(2f * Mathf.Atan(2.2f / dist) * Mathf.Rad2Deg, 8f, 35f), e);
                title = "THE DREAD KNIGHT"; sub = "Warden of the Weeping Glade"; cardA = Mathf.Clamp01((t - 5.9f) * 1.5f) * Mathf.Clamp01((T - 0.3f - t) * 2f);
                if (u > 0.15f && u < 0.2f) Haptics.Pulse(0.7f, 0.3f, 0.6f); }
            var dv = pos - look; float best = dv.magnitude;   // keep the lens clear of trees and rocks
            foreach (var hit in Physics.RaycastAll(look, dv.normalized, best, ~0, QueryTriggerInteraction.Ignore))
                if (!hit.transform.IsChildOf(kt) && (!boss || !hit.transform.IsChildOf(boss.transform)) && hit.distance < best) best = hit.distance;
            cam.transform.position = look + dv.normalized * Mathf.Max(0.8f, best - 0.3f); cam.transform.LookAt(look); cam.fieldOfView = fov;
            if (tpc) tpc.enabled = false; bars = Mathf.MoveTowards(bars, 1f, Time.unscaledDeltaTime * 3f);
            yield return null;
        }
        cam.fieldOfView = fov0; title = null; KnightInput.Locked = false; DarkKnightAI.Scripted = false;
        if (tpc) { var toB = boss ? boss.transform.position - kt.position : kt.forward; tpc.SetYaw(Mathf.Atan2(toB.x, toB.z) * Mathf.Rad2Deg); tpc.enabled = true; }
        while (bars > 0f) { bars = Mathf.MoveTowards(bars, 0f, Time.unscaledDeltaTime * 2f); yield return null; }
    }
    // ---------- 6. boss intro ----------
    public static void BossIntro(DarkKnightAI b) { if (inst && !inst.introDone) { inst.introDone = true; inst.StartCoroutine(inst.Intro(b)); } }
    IEnumerator Intro(DarkKnightAI b)
    {
        while (GameMenu.IsOpen) yield return null;   /* the title menu first, then the Dread Knight */
        yield return null; if (heroIntro) yield break;   /* was racing the opening cutscene: boss shown under the Holy Knight title */
        Debug.Log($"[Cine] intro start t={Time.time:F1}");
        var cam = Camera.main; if (!cam) yield break; var tpc = cam.GetComponent<ThirdPersonCamera>();
        if (tpc) tpc.enabled = false; KnightInput.Locked = true; KnightInput.ScriptedDir = Vector3.zero;
        var kc = FindAnyObjectByType<KnightController>(); var bt = b.transform; float fov0 = cam.fieldOfView;
        var toK = kc ? kc.transform.position - bt.position : bt.forward; toK.y = 0f; toK.Normalize();
        float a0 = Mathf.Atan2(toK.x, toK.z) * Mathf.Rad2Deg - 35f;
        title = "THE DREAD KNIGHT"; sub = "Warden of the Weeping Glade";
        Haptics.Pulse(0.7f, 0.3f, 0.6f);
        for (float t = 0; t < 3.2f; t += Time.unscaledDeltaTime)
        {   float k = t / 3.2f, e = k * k * (3f - 2f * k);
            var dir = Quaternion.Euler(0f, a0 + e * 70f, 0f) * Vector3.forward;
            cam.transform.position = bt.position + dir * Mathf.Lerp(4.2f, 3.2f, e) + Vector3.up * Mathf.Lerp(0.6f, 1.1f, e);   // low, slow orbit
            cam.transform.LookAt(bt.position + Vector3.up * 1.8f); if (tpc) tpc.enabled = false; cam.fieldOfView = Mathf.Lerp(fov0 * 0.9f, fov0 * 0.75f, e);
            bars = Mathf.MoveTowards(bars, 1f, Time.unscaledDeltaTime * 3f); cardA = Mathf.Clamp01((t - 0.6f) * 1.5f) * Mathf.Clamp01((3.2f - t) * 2f);
            yield return null;
        }
        cam.fieldOfView = fov0; title = null; KnightInput.Locked = false;
        if (tpc) { if (kc) tpc.SetYaw(Mathf.Atan2(-toK.x, -toK.z) * Mathf.Rad2Deg); tpc.enabled = true; }
        while (bars > 0f) { bars = Mathf.MoveTowards(bars, 0f, Time.unscaledDeltaTime * 2f); yield return null; }
    }

    public static void Phase2Now()
    {
        if (TimeSkip.Continuing && UnityEngine.SceneManagement.SceneManager.GetActiveScene().name != "KnightSunsetShore") return;   // carried-over fight: no phase card
        if (!inst) inst = new GameObject("Cine FX").AddComponent<CineFx>();
        if (!inst.phase2) { inst.phase2 = true; inst.StartCoroutine(inst.Phase2()); }
    }
    // ---------- 8. phase 2 storm ----------
    IEnumerator Phase2()
    {
        Debug.Log("[Cine] phase 2"); var rs = FindAnyObjectByType<RainStorm>();
        if (rs) { rs.raining = true; rs.rainRate *= 2.5f; rs.lightningInterval = new Vector2(0.8f, 2.5f); RainStorm.Hold = true; /* no strikes under the card */ } else Debug.Log("[Cine] no RainStorm in scene");   // rapid thunder
        Haptics.Pulse(1f, 0.6f, 0.8f); Haptics.Flash(new Color(0.5f, 0.6f, 1f), 1.2f);
        // darken via a post volume (the weather / day-night scripts own the sun every frame)
        var vg = new GameObject("Phase II Grade"); vg.transform.SetParent(transform, false); var sv = FindAnyObjectByType<UnityEngine.Rendering.Volume>(); if (sv) vg.layer = sv.gameObject.layer; var vol = vg.AddComponent<UnityEngine.Rendering.Volume>(); vol.isGlobal = true; vol.priority = sv ? sv.priority + 10f : 50f; vol.weight = 0f;
        var prof = ScriptableObject.CreateInstance<UnityEngine.Rendering.VolumeProfile>(); var ca = prof.Add<ColorAdjustments>(true);
        ca.postExposure.Override(-1.1f); ca.saturation.Override(-25f); ca.colorFilter.Override(new Color(0.82f, 0.88f, 1f)); var vgn = prof.Add<Vignette>(true); vgn.intensity.Override(0.35f); vol.profile = prof;
        title = "Phase II"; sub = "The Dread Knight calls down the storm"; cardA = 0f; centered = true;
        for (float t = 0; t < 4f; t += Time.unscaledDeltaTime)
        {   vol.weight = Mathf.Clamp01(t / 3f);                                                              // sky darkens, colour drains cold
            cardA = Mathf.Clamp01(t * 2f) * Mathf.Clamp01((4f - t) * 1.5f); yield return null; }
        title = null; centered = false; RainStorm.Hold = false;
        if (rs) rs.Barrage(10);   /* card gone: the storm breaks - aggressive near-constant strikes */
    }

    // centre-screen cinematic card: wide-tracked title, gold rules either side, subtitle below, gentle scale-in
    void CenterCard()
    {
        float a = cardA, H = Screen.height, W = Screen.width, grow = Mathf.Lerp(0.92f, 1f, Mathf.SmoothStep(0f, 1f, a));
        GUI.color = new Color(0f, 0f, 0f, 0.35f * a); GUI.DrawTexture(new Rect(0, H * 0.36f, W, H * 0.28f), Texture2D.whiteTexture); GUI.color = Color.white;   // soft band behind the text
        var st = new GUIStyle(GUI.skin.label) { font = serif, fontSize = Mathf.RoundToInt(H * 0.11f * grow), alignment = TextAnchor.MiddleCenter };
        string spaced = title;
        st.normal.textColor = new Color(0f, 0f, 0f, 0.7f * a); GUI.Label(new Rect(4, H * 0.38f + 4, W, H * 0.14f), spaced, st);
        st.normal.textColor = new Color(0.92f, 0.95f, 1f, a); GUI.Label(new Rect(0, H * 0.38f, W, H * 0.14f), spaced, st);
        GUI.color = new Color(0.85f, 0.75f, 0.5f, a * 0.85f);
        GUI.DrawTexture(new Rect(W * 0.2f, H * 0.535f, W * 0.22f, 2f), Texture2D.whiteTexture); GUI.DrawTexture(new Rect(W * 0.58f, H * 0.535f, W * 0.22f, 2f), Texture2D.whiteTexture); GUI.color = Color.white;
        var s2 = new GUIStyle(st) { fontSize = Mathf.RoundToInt(H * 0.03f), fontStyle = FontStyle.Italic }; s2.normal.textColor = new Color(0.8f, 0.85f, 1f, a * 0.95f);
        GUI.Label(new Rect(0, H * 0.555f, W, H * 0.05f), sub, s2);
    }

    // ---------- 10. leaves on the gusts ----------
    void BuildLeaves()
    {
        var g = new GameObject("Gust Leaves"); g.transform.SetParent(transform, false);
        leaves = g.AddComponent<ParticleSystem>(); leaves.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        var m = leaves.main; m.loop = false; m.playOnAwake = false; m.startLifetime = new ParticleSystem.MinMaxCurve(2.5f, 4f); m.startSpeed = 0f;
        m.startSize = new ParticleSystem.MinMaxCurve(0.07f, 0.14f); m.startRotation3D = true; m.startRotationX = m.startRotationY = m.startRotationZ = new ParticleSystem.MinMaxCurve(0f, 6.28f);
        m.simulationSpace = ParticleSystemSimulationSpace.World; m.maxParticles = 1200; m.gravityModifier = 0.05f;
        var em = leaves.emission; em.rateOverTime = 0f;
        var sh = leaves.shape; sh.shapeType = ParticleSystemShapeType.Box; sh.scale = new Vector3(14f, 6f, 4f);
        var rot = leaves.rotationOverLifetime; rot.enabled = true; rot.separateAxes = true; rot.x = new ParticleSystem.MinMaxCurve(-4f, 4f); rot.y = new ParticleSystem.MinMaxCurve(-3f, 3f); rot.z = new ParticleSystem.MinMaxCurve(-5f, 5f);
        var no = leaves.noise; no.enabled = true; no.strength = 2.2f; no.frequency = 0.4f;
        var r = g.GetComponent<ParticleSystemRenderer>(); r.renderMode = ParticleSystemRenderMode.Mesh;
        var q = GameObject.CreatePrimitive(PrimitiveType.Quad); r.mesh = q.GetComponent<MeshFilter>().sharedMesh; Destroy(q);
        r.alignment = ParticleSystemRenderSpace.Local;
        // leaf sprite: pointed oval, autumn-to-green tints in one atlas-free texture (per-leaf variety comes from rotation/lighting)
        int n = 64; var tex = new Texture2D(n, n, TextureFormat.RGBA32, true); var px = new Color[n * n];
        for (int y = 0; y < n; y++) for (int x = 0; x < n; x++)
        {   float u = (x + 0.5f) / n * 2f - 1f, v = (y + 0.5f) / n * 2f - 1f;
            float w = 0.55f * Mathf.Sin(Mathf.Clamp01((v + 1f) / 2f) * Mathf.PI);                           // pointed both ends
            float a = Mathf.Abs(u) < w ? 1f : 0f; float vein = Mathf.Abs(u) < 0.04f ? 0.75f : 1f;
            var c = Color.Lerp(new Color(0.32f, 0.42f, 0.12f), new Color(0.55f, 0.42f, 0.14f), (v + 1f) * 0.35f) * vein;
            px[y * n + x] = new Color(c.r, c.g, c.b, a); }
        tex.SetPixels(px); tex.Apply(true);
        var mat = new Material(Shader.Find("Universal Render Pipeline/Particles/Unlit")); mat.SetTexture("_BaseMap", tex); mat.SetColor("_BaseColor", Color.white);
        mat.SetFloat("_AlphaCutoffEnable", 1f); mat.SetFloat("_AlphaCutoff", 0.5f); mat.SetFloat("_DoubleSidedEnable", 1f); mat.SetFloat("_CullMode", 0f); mat.SetFloat("_Smoothness", 0.3f);
        HDMaterial.ValidateMaterial(mat); r.sharedMaterial = mat; r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
    }

    void GustBurst()
    {
        var cam = Camera.main; if (!cam || !leaves) return;
        var wz = FindAnyObjectByType<WindZone>(); var wd = wz ? wz.transform.forward : cam.transform.right; wd.y = 0f; wd.Normalize();
        // spawn upwind of the camera, blow across the view
        leaves.transform.position = cam.transform.position - wd * 7f + cam.transform.forward * 3f + Vector3.up * 0.5f;
        leaves.transform.rotation = Quaternion.LookRotation(wd);
        var vel = leaves.velocityOverLifetime; vel.enabled = true; vel.space = ParticleSystemSimulationSpace.World;
        float sp = 9f + 9f * WindAudio.Gust; vel.x = new ParticleSystem.MinMaxCurve(wd.x * sp * 0.7f, wd.x * sp * 1.2f); vel.y = new ParticleSystem.MinMaxCurve(-0.3f, 0.8f); vel.z = new ParticleSystem.MinMaxCurve(wd.z * sp * 0.7f, wd.z * sp * 1.2f);
        leaves.Emit(Random.Range(140, 220));
    }

    void Update()
    {
        if (stopUntil > 0f && Time.unscaledTime >= stopUntil) { stopUntil = -1f; if (Time.timeScale < 0.5f) Time.timeScale = prevScale; }
        if (!boss) boss = FindAnyObjectByType<DarkKnightAI>();   /* boss may be inactive when the scene starts */
        if (boss && !phase2 && !boss.IsDead && boss.Health <= boss.maxHealth * 0.5f) { phase2 = true; StartCoroutine(Phase2()); }
        if (WindAudio.Gust > 0.3f && Time.time > nextGust) { nextGust = Time.time + 1.6f; GustBurst(); }
    }

    void OnGUI()
    {
        if (RainStorm.FlashAmount > 0.01f) { GUI.color = new Color(0.85f, 0.9f, 1f, RainStorm.FlashAmount * 0.3f); GUI.DrawTexture(new Rect(0, 0, Screen.width, Screen.height), Texture2D.whiteTexture); GUI.color = Color.white; }   // lightning lights the whole frame
        if (bars > 0.001f)
        {   float h = Screen.height * 0.11f * bars; GUI.color = Color.black;
            GUI.DrawTexture(new Rect(0, 0, Screen.width, h), Texture2D.whiteTexture); GUI.DrawTexture(new Rect(0, Screen.height - h, Screen.width, h), Texture2D.whiteTexture); GUI.color = Color.white; }
        if (title != null && cardA > 0.01f)
        {   if (centered) { CenterCard(); return; }
            var st = new GUIStyle(GUI.skin.label) { font = serif, fontSize = Mathf.RoundToInt(Screen.height * 0.075f), alignment = TextAnchor.MiddleRight };
            float x = Screen.width * 0.06f, y = Screen.height * 0.62f;
            st.normal.textColor = new Color(0f, 0f, 0f, 0.6f * cardA); GUI.Label(new Rect(3, y + 3, Screen.width - x, Screen.height * 0.1f), title, st);   // drop shadow
            st.normal.textColor = new Color(0.96f, 0.93f, 0.86f, cardA); GUI.Label(new Rect(0, y, Screen.width - x, Screen.height * 0.1f), title, st);
            var s2 = new GUIStyle(st) { fontSize = Mathf.RoundToInt(Screen.height * 0.03f), fontStyle = FontStyle.Italic }; s2.normal.textColor = new Color(0.85f, 0.8f, 0.7f, cardA * 0.9f);
            GUI.Label(new Rect(0, y + Screen.height * 0.085f, Screen.width - x, Screen.height * 0.05f), sub, s2);
            GUI.color = new Color(0.85f, 0.75f, 0.5f, cardA * 0.8f); GUI.DrawTexture(new Rect(Screen.width * 0.55f, y + Screen.height * 0.083f, Screen.width * 0.39f, 2f), Texture2D.whiteTexture); GUI.color = Color.white;   // thin gold rule
        }
    }
}
