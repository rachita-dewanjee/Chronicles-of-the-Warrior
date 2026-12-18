using System.Collections; using System.IO; using UnityEditor; using UnityEditor.SceneManagement; using UnityEngine; using UnityEngine.Rendering;

// Trailer capture: plays scripted beats per scene with an auto-fighter and cinematic cameras, recording 2560x1440 JPG frames
// at a locked 60 fps (Time.captureFramerate) into Recordings/<segment>/. Run: -executeMethod Trailer.Run with TRAILER=shore|glade|temple|church.
public static class Trailer
{
    public static void Run()
    {
        var r = System.Environment.GetEnvironmentVariable("TRAILER") ?? "shore";
        var sc = r == "glade" ? "PondGlade" : r == "temple" ? "KnightRuinedTemple" : r == "church" ? "KnightChurch" : "KnightSunsetShore";
        EditorSceneManager.OpenScene($"Assets/Scenes/{sc}.unity"); new GameObject("Trailer").AddComponent<TrailerDirector>().run = r; EditorApplication.EnterPlaymode();
    }
}

[DefaultExecutionOrder(3000)]
public class TrailerDirector : MonoBehaviour
{
    public string run, only; const int W = 2560, H = 1440;
    RenderTexture rt; string dir; int frame, pending; bool rec, fightCam, botOn; Camera cam; KnightController kc; DarkKnightAI boss; ThirdPersonCamera tpc; Transform botTarget;
    System.Action camAction; int shot = -1; float shotEnd, shotStart, botNext, blockUntil; Vector3 camPos; Quaternion camRot; System.Random rnd = new System.Random(11);
    float R(float a, float b) => a + (float)rnd.NextDouble() * (b - a);

    void Awake() { DontDestroyOnLoad(gameObject); Application.runInBackground = true; }
    void Find()
    {
        if (!cam || !cam.isActiveAndEnabled) { cam = Camera.main; if (cam) { tpc = cam.GetComponent<ThirdPersonCamera>(); if (!rt) rt = new RenderTexture(W, H, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB); } }
        if (!kc) kc = FindAnyObjectByType<KnightController>();
        if (!boss) boss = FindAnyObjectByType<DarkKnightAI>();
    }

    IEnumerator Start()
    {
        for (int i = 0; i < 90; i++) yield return null;
        FormToggleKey.Immortal = true; Find();
        foreach (var lf in FindObjectsByType<LensFlareComponentSRP>(FindObjectsInactive.Include, FindObjectsSortMode.None)) lf.enabled = false;   // no rainbow flare rings
        { var sv = FindAnyObjectByType<Volume>(); var g = new GameObject("Trailer No Flare"); DontDestroyOnLoad(g); if (sv) g.layer = sv.gameObject.layer; var v = g.AddComponent<Volume>(); v.isGlobal = true; v.priority = 95f;
          var pr = ScriptableObject.CreateInstance<VolumeProfile>(); pr.Add<UnityEngine.Rendering.HighDefinition.ScreenSpaceLensFlare>(true).intensity.Override(0f); v.profile = pr; }
        only = System.Environment.GetEnvironmentVariable("TRAILER_ONLY");
        if (System.Environment.GetEnvironmentVariable("TRAILER_TEST") == "1") { fightCam = true; Begin("test"); yield return Wait(1.5f); End(); }
        else if (run == "shore") yield return Shore();
        else if (run == "glade") yield return Glade();
        else if (run == "temple") yield return Temple();
        else yield return Church();
        End(); while (pending > 0) yield return null;
        Debug.Log("[Trailer] done"); EditorApplication.Exit(0);
    }

    // ---------- recording ----------
    void Begin(string name)
    {
        dir = Path.GetFullPath(Path.Combine("Recordings", name)); Directory.CreateDirectory(dir); foreach (var f in Directory.GetFiles(dir)) File.Delete(f);
        frame = 0; rec = true; Time.captureFramerate = 60; Debug.Log($"[Trailer] begin {name}");
    }
    void End() { if (!rec) return; rec = false; Time.captureFramerate = 0; Debug.Log($"[Trailer] end {Path.GetFileName(dir)} {frame} frames"); }
    IEnumerator Wait(float s) { for (float t = 0; t < s; t += Time.deltaTime) yield return null; }
    IEnumerator Until(System.Func<bool> c, float max) { for (float t = 0; t < max && !c(); t += Time.deltaTime) yield return null; }

    void OnLevelWasLoadedRainbow() { foreach (var rb in FindObjectsByType<Rainbow>(FindObjectsInactive.Include, FindObjectsSortMode.None)) rb.gameObject.SetActive(false); }
    void LateUpdate()
    {
        Find(); if (!cam) return;
        var mc = FindAnyObjectByType<MountedCombat>();
        bool cut = KnightInput.Locked || (mc && mc.InPassCam);   // scripted cutscene cameras play as authored
        if (camAction != null) camAction();
        else if (fightCam && !cut && kc && boss) FightCam(mc && mc.Riding);
        if (rec) Capture();
    }

    void Capture()
    {
        cam.targetTexture = rt; cam.Render(); cam.targetTexture = null;
        int idx = frame++; string path = Path.Combine(dir, $"f_{idx:00000}.jpg"); System.Threading.Interlocked.Increment(ref pending);
        AsyncGPUReadback.Request(rt, 0, TextureFormat.RGBA32, req =>
        {   if (req.hasError) { System.Threading.Interlocked.Decrement(ref pending); return; }
            var data = req.GetData<byte>().ToArray();
            System.Threading.Tasks.Task.Run(() => { try { File.WriteAllBytes(path, ImageConversion.EncodeArrayToJPG(data, UnityEngine.Experimental.Rendering.GraphicsFormat.R8G8B8A8_SRGB, W, H, 0, 93)); } finally { System.Threading.Interlocked.Decrement(ref pending); } });
        });
    }

    // ---------- cinematic fight camera: cuts every 2-3 s between deliberate angles ----------
    void FightCam(bool mounted)
    {
        var p = kc.transform.position; var b = boss.transform.position; var to = b - p; to.y = 0f; if (to.sqrMagnitude < 0.01f) to = kc.transform.forward; var fwd = to.normalized; var side = Vector3.Cross(Vector3.up, fwd);
        var mid = (p + b) * 0.5f; float d = to.magnitude; float now = Time.time;
        if (now > shotEnd || shot == -2 && d <= 6f) { int n; do n = run == "glade" && shot != 7 && R(0f, 1f) < 0.4f ? 7 : (mounted ? new[] { 11, 12, 11, 12 } : new[] { 0, 3, 6, 8, 0, 3, 6, 8, 6, 0 })[rnd.Next(mounted ? 4 : 10)]; while (n == shot); shot = n; shotStart = now; shotEnd = now + (n == 8 ? R(2.4f, 3f) : R(3.2f, 4.6f)); }   /* wide shots only, held longer */
        float u = (now - shotStart) / Mathf.Max(0.1f, shotEnd - shotStart); Vector3 pos, look; float fov, roll = 0f;
        float s = (shot % 2 == 0 ? 1f : -1f);
        if (d > 6f && !mounted) { shot = -2; pos = p - fwd * 3.4f + side * 1.2f + Vector3.up * 1.4f; look = p + fwd * 4f + Vector3.up * 1.2f; fov = 42f; goto Place; }   // closing the gap: chase behind him
        switch (shot)
        {
            case 0: pos = mid + side * s * (d * 0.6f + 4f) + Vector3.up * 0.7f + fwd * Mathf.Lerp(-1.5f, 1.5f, u); look = mid + Vector3.up * 1.2f; fov = 38f; break;            // low side track
            case 1: pos = p - fwd * 2.6f + side * 0.8f + Vector3.up * (mounted ? 2.8f : 1.8f); look = b + Vector3.up * 1.4f; fov = 36f; break;                             // over his shoulder
            case 2: pos = mid + side * s * 15f - fwd * 3f + Vector3.up * 2.2f; look = mid + Vector3.up * 1.2f; fov = 14f; break;                                         // telephoto
            case 3: pos = mid + side * s * 4.8f + Vector3.up * Mathf.Lerp(3.2f, 2f, u) - fwd * 2.5f; look = mid + Vector3.up * 1.2f; fov = 42f; break;                                 // crane down
            case 4: pos = b + fwd * 2.4f + side * 0.9f + Vector3.up * 2f; look = p + Vector3.up * 1.3f; fov = 35f; break;                                                  // over the Dread Knight's shoulder
            case 5: pos = p + fwd * 1.8f - side * 1.5f + Vector3.up * 0.3f; look = p + Vector3.up * 1.6f; fov = 40f; roll = 7f; break;                                      // low hero, dutch
            case 11: { float a = now * 9f * s; var dir = Quaternion.Euler(0, a, 0) * Vector3.forward; pos = b + dir * 19f + Vector3.up * 5.5f; look = b + Vector3.up * 0.8f; fov = 50f; break; }   // wide high orbit: whole horse loop around the boss
            case 12: { var o = p - b; o.y = 0f; o = o.sqrMagnitude > 0.01f ? o.normalized : side; var tg = Vector3.Cross(Vector3.up, o); pos = p + o * 7f + Vector3.up * 1.6f - tg * 3f; look = (p + b) * 0.5f + Vector3.up * 1.2f; fov = 52f; break; }   // outside tracking: horse passing in front of the boss
            case 7: { var sn = SunFlat(); pos = mid - sn * 7.5f + side * s * 2f + Vector3.up * 0.9f; look = mid + sn * 3f + Vector3.up * 2.6f; fov = 44f; break; }   // backlit: god rays through the trees behind them
            case 8: { float a = Mathf.SmoothStep(0f, 1f, u) * 200f * s; pos = mid + Quaternion.Euler(0, a, 0) * side * 4.2f + Vector3.up * Mathf.Lerp(1f, 2.1f, u); look = mid + Vector3.up * 1.2f; fov = 40f; break; }   // swirl around the clash
            case 9: { float dz = Mathf.Lerp(8f, 3.2f, u); pos = mid + side * s * dz + Vector3.up * 1.3f; look = mid + Vector3.up * 1.2f; fov = 2f * Mathf.Atan(1.6f / dz) * Mathf.Rad2Deg; break; }   // dolly zoom (vertigo)
            case 10: { float t = now * 3f; pos = p - fwd * 1.8f + side * 0.6f + Vector3.up * 1.6f + new Vector3(Mathf.PerlinNoise(t, 0f) - 0.5f, Mathf.PerlinNoise(0f, t) - 0.5f, 0f) * 0.25f; look = b + Vector3.up * 1.3f; fov = 34f; roll = (Mathf.PerlinNoise(t, t) - 0.5f) * 6f; break; }   // handheld, close and shaky
            default: { float a = Mathf.Lerp(-30f, 30f, u); pos = mid + Quaternion.Euler(0, a, 0) * side * s * 5.5f + Vector3.up * 1.4f; look = mid + Vector3.up * 1.2f; fov = 40f; break; }   // slow orbit
        }
        if (shot != 2 && shot != 9 && shot != -2 && shot < 11) { pos = look + (pos - look) * 1.5f; pos.y = Mathf.Max(pos.y, look.y - 0.6f); fov = Mathf.Max(fov, 48f); roll *= 0.4f; }   /* wider, calmer framing */
        Place:
        var eye = p + Vector3.up * 1.4f; var dv = pos - eye; float best = dv.magnitude;   // stay inside walls
        foreach (var h in Physics.RaycastAll(eye, dv.normalized, dv.magnitude, ~0, QueryTriggerInteraction.Ignore)) if (!h.transform.IsChildOf(kc.transform) && !h.transform.IsChildOf(boss.transform) && !h.collider.attachedRigidbody && h.distance < best) best = h.distance;
        if (best < dv.magnitude) pos = eye + dv.normalized * Mathf.Max(0.8f, best - 0.4f);
        bool fresh = now - shotStart < 0.02f;
        camPos = fresh ? pos : Vector3.Lerp(camPos, pos, Time.deltaTime * (shot == 8 || shot == 9 ? 14f : 5f));
        var want = Quaternion.LookRotation(look - camPos) * Quaternion.Euler(0, 0, roll); camRot = fresh ? want : Quaternion.Slerp(camRot, want, Time.deltaTime * 6f);
        cam.transform.SetPositionAndRotation(camPos, camRot); cam.fieldOfView = fov + 9f * Mathf.Clamp01(1f - (now - shotStart) / 0.3f) * (shot == 9 ? 0f : 1f);   // snap punch-in at every cut
    }

    // ---------- auto-fighter ----------
    void Update()
    {
        KnightInput.BotOn = botOn && kc;
        if (!botOn || !kc) return;
        var tgt = botTarget ? botTarget.position : boss ? boss.transform.position : kc.transform.position;
        var to = tgt - kc.transform.position; to.y = 0f; float d = to.magnitude; float yaw = tpc ? tpc.Yaw : 0f; var loc = Quaternion.Euler(0, -yaw, 0) * to.normalized;
        var mc = FindAnyObjectByType<MountedCombat>();
        if (mc && mc.Riding) { if (Time.time > botNext) { botNext = Time.time + 0.2f; KnightInput.BotLight = true; KnightInput.BotDodge = true; } return; }
        KnightInput.BotBlock = Time.time < blockUntil;
        KnightInput.BotMove = d > (botTarget ? 0.3f : 2.3f) ? new Vector2(loc.x, loc.z) : Vector2.zero; KnightInput.BotSprint = d > 6f;
        if (!botTarget && d < 3.2f && Time.time > botNext)
        {   botNext = Time.time + R(0.4f, 0.85f); float r = R(0f, 1f);
            if (r < 0.58f) KnightInput.BotLight = true; else if (r < 0.8f) KnightInput.BotHeavy = true;
            else if (r < 0.9f) { KnightInput.BotDodge = true; KnightInput.BotMove = new Vector2(loc.z, -loc.x); } else blockUntil = Time.time + 0.6f; }
    }

    Vector3 SunFlat() { foreach (var l in FindObjectsByType<Light>(FindObjectsSortMode.None)) if (l.type == LightType.Directional && l.shadows != LightShadows.None) { var f = -l.transform.forward; f.y = 0f; return f.normalized; } return Vector3.forward; }

    // ---------- scene scripts ----------
    IEnumerator Shore()
    {
        kc.GetComponent<CharacterForm>().SetSamurai(true); MountedCombat.delay = 9999f;
        var k = kc.transform; var sun = SunFlat(); var side = Vector3.Cross(Vector3.up, sun); k.rotation = Quaternion.LookRotation(sun);
        boss.gameObject.SetActive(false); KnightInput.Locked = true;
        var comps = new System.Collections.Generic.List<GameObject>(); foreach (var h in FindObjectsByType<HorseFollow>(FindObjectsSortMode.None)) comps.Add(h.gameObject); foreach (var w in FindObjectsByType<WolfFollow>(FindObjectsSortMode.None)) comps.Add(w.gameObject);
        foreach (var g in comps) g.SetActive(false);   // horse and wolf stay hidden until their entrance
        yield return Wait(1f);
        Begin("shore_calm"); float t0 = Time.time;
        camAction = () => { float t = Time.time - t0; Vector3 pos, look; float fov;
            if (t < 5f) { float u = t / 5f; pos = k.position - sun * Mathf.Lerp(24f, 17f, u) + side * Mathf.Lerp(7f, 2f, u) + Vector3.up * 1.3f; look = k.position + Vector3.up * 1.4f + sun * 6f; fov = 34f; }
            else { float u = (t - 5f) / 5f; pos = k.position - sun * Mathf.Lerp(4.2f, 2.6f, u) + side * 0.6f + Vector3.up * Mathf.Lerp(0.5f, 0.9f, u); look = k.position + Vector3.up * 1.5f + sun * 3f; fov = 32f; }
            cam.transform.position = pos; cam.transform.LookAt(look); cam.fieldOfView = fov; };
        yield return Wait(10f); End(); camAction = null;
        boss.transform.position = k.position - sun * 9f; boss.gameObject.SetActive(true); KnightInput.Locked = false; botOn = true; fightCam = true;
        yield return Wait(2f); Begin("shore_fight"); yield return Wait(24f); End(); if (only == "open") yield break;
        MountedCombat.delay = 0f; yield return Until(() => KnightInput.Locked, 5f);
        Begin("shore_entry"); var mcR = FindAnyObjectByType<MountedCombat>(); yield return Until(() => mcR && mcR.Riding && !KnightInput.Locked, 40f); End();
        Begin("shore_duel"); yield return Until(() => MountedCombat.Finished, 40f); yield return Wait(1f); End();
        yield return Until(() => GameObject.Find("Time Tear Grade"), 30f);
        Begin("shore_warp"); yield return Wait(11.3f); End();
    }

    IEnumerator Glade()
    {
        botOn = true; fightCam = true; Begin("glade_fight"); yield return Wait(26f); End(); if (only == "fight") yield break;
        boss.SetHealth(boss.maxHealth * 0.49f); yield return Wait(4.5f); Begin("glade_storm"); yield return Wait(16f); End();
        boss.SetHealth(boss.maxHealth * 0.09f); boss.TakeHit(1f, boss.transform.position, kc.transform);
        yield return Until(() => KnightInput.Locked, 6f); Begin("glade_rip"); yield return Until(() => !KnightInput.Locked, 30f); End();
        var rip = FindAnyObjectByType<WeepingPortal>(); botTarget = rip ? rip.transform : null; fightCam = false;
        if (rip) { var k = kc.transform; camAction = () => { var tr = rip.transform.position - k.position; tr.y = 0f; var f = tr.normalized; var sd = Vector3.Cross(Vector3.up, f);
            cam.transform.position = Vector3.Lerp(cam.transform.position, k.position - f * 3.2f + sd * 1.1f + Vector3.up * 1.3f, Time.deltaTime * 4f); cam.transform.LookAt(rip.transform.position + Vector3.up * 1.6f); cam.fieldOfView = 40f; }; }
        Begin("twist_walk"); yield return Until(() => TransformationArrival.Pending, 20f); End(); camAction = null; botOn = false; botTarget = null;
        yield return Until(() => TransformationArrival.Playing, 20f); Begin("twist_transform"); yield return Until(() => !TransformationArrival.Playing, 40f); yield return Wait(0.5f); End();
    }

    IEnumerator Temple()
    {
        kc.GetComponent<CharacterForm>().SetSamurai(true); botOn = true; fightCam = true; yield return Wait(2f);
        Begin("temple_night"); yield return Wait(16f); End();
        var dn = FindAnyObjectByType<DayNightToggle>(); if (dn) dn.SetNight(false);
        Begin("temple_dawn"); float t0 = Time.time;   // one slow wide rising shot so the night-to-day change reads, then back to the fight cuts
        camAction = () => { float u = (Time.time - t0) / 9f; if (u > 1f || !boss) { camAction = null; shotEnd = 0f; return; }
            var p = kc.transform.position; var b = boss.transform.position; var to = b - p; to.y = 0f; var f = to.sqrMagnitude > 0.01f ? to.normalized : kc.transform.forward; var sd = Vector3.Cross(Vector3.up, f); var mid = (p + b) * 0.5f;
            cam.transform.position = mid + sd * 9f - f * 6f + Vector3.up * Mathf.Lerp(2.2f, 4.2f, u); cam.transform.LookAt(mid + Vector3.up * Mathf.Lerp(1.6f, 4.5f, u)); cam.fieldOfView = 52f; };
        yield return Wait(14f); End();
    }

    IEnumerator Church()
    {
        kc.GetComponent<CharacterForm>().SetSamurai(true); new GameObject("Church Wrath").AddComponent<ChurchWrath>();
        yield return Wait(12.3f); Begin("church_holy"); yield return Wait(5.6f); End();
        yield return Until(() => ChurchWrath.Done, 30f); botOn = true; fightCam = true; yield return Wait(1f);
        Begin("church_fight"); yield return Wait(20f); End();
    }
}
