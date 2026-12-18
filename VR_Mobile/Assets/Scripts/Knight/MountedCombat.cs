using System.Collections;
using UnityEngine;

// Sunset shore, samurai form. Cinematic: his horse and wolf come galloping up the beach (wide track, low ground pass,
// over-the-shoulder, mount). He fights from the saddle with one-handed low naginata sweeps (Square / Circle) while the wolf
// circles and bites the Dread Knight. At 60% boss health he's unhorsed in slow-mo and fights on foot; the wolf keeps fighting.
[DefaultExecutionOrder(900)]
public class MountedCombat : MonoBehaviour
{
    public static bool Active, Companions, Finished;   // Finished: the mounted phase is over (the shore warp clock may start)
    public float unhorseAt = 0.6f, reach = 5f; public static float delay = 20f;
    HorseFollow horse; WolfFollow wolf; KnightRiding riding; KnightInput input; KnightController kc; DarkKnightAI boss; Camera cam; ThirdPersonCamera tpc; float fov0;
    bool unhorsed, hitDone; float swingT = -1f, hoofT, dmg; Animator hAnim;
    float wolfAng, wolfNext, wolfBite = -1f; Vector3 pivot0; float shoulder0, camYaw, near0 = 0.1f;

    // Enter Play Mode keeps statics (domain reload is off): clear every cross-scene flag at the start of each play
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics()
    {
        Active = Companions = Finished = false; DarkKnightAI.Scripted = false; DarkKnightAI.HealthFloor = 0f; TimeSkip.Continuing = false; RainStorm.Hold = false; RainStorm.FlashAmount = 0f;
        WeepingPortal.Held = false; KnightInput.Locked = false; KnightInput.ScriptedDir = Vector3.zero; CharacterForm.IsSamurai = false;
        TransformationArrival.Pending = TransformationArrival.Playing = false; Time.timeScale = 1f;
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Boot() { UnityEngine.SceneManagement.SceneManager.sceneLoaded += (s, m) => Ensure(); Ensure(); }
    static void Ensure()
    {
        Active = Companions = Finished = false;
        if (UnityEngine.SceneManagement.SceneManager.GetActiveScene().name == "KnightSunsetShore" && !FindAnyObjectByType<MountedCombat>()) new GameObject("Mounted Combat").AddComponent<MountedCombat>();
    }

    Vector3 Ground(Vector3 p)
    {
        float best = float.NegativeInfinity;
        foreach (var h in Physics.RaycastAll(p + Vector3.up * 30f, Vector3.down, 60f, ~0, QueryTriggerInteraction.Ignore))
            if (!h.collider.attachedRigidbody && (!horse || !h.transform.IsChildOf(horse.transform)) && (!wolf || !h.transform.IsChildOf(wolf.transform)) && !h.transform.IsChildOf(kc.transform) && !h.transform.IsChildOf(boss.transform) && h.point.y > best) best = h.point.y;
        if (best == float.NegativeInfinity && Terrain.activeTerrain) best = Terrain.activeTerrain.SampleHeight(p) + Terrain.activeTerrain.transform.position.y;
        if (best != float.NegativeInfinity) p.y = best; return p;
    }

    void Run(Transform t, Vector3 goal, float speed, float turn = 5f)
    {
        var to = goal - t.position; to.y = 0f; if (to.sqrMagnitude < 0.01f) return;
        t.rotation = Quaternion.Slerp(t.rotation, Quaternion.LookRotation(to), Time.deltaTime * turn);
        t.position = Ground(t.position + t.forward * Mathf.Min(speed * Time.deltaTime, to.magnitude));
    }

    IEnumerator Start()
    {
        while (TransformationArrival.Pending || TransformationArrival.Playing) yield return null;
        for (float w = 0f; w < delay; w += Time.deltaTime) yield return null;   // a stretch of lone samurai fighting first
        if (!CharacterForm.IsSamurai) yield break;
        kc = FindAnyObjectByType<KnightController>(); boss = FindAnyObjectByType<DarkKnightAI>();
        foreach (var h in FindObjectsByType<HorseFollow>(FindObjectsInactive.Include, FindObjectsSortMode.None)) { horse = h; break; }
        foreach (var w in FindObjectsByType<WolfFollow>(FindObjectsInactive.Include, FindObjectsSortMode.None)) { wolf = w; break; }
        if (!kc || !boss || !horse) yield break;
        riding = kc.GetComponent<KnightRiding>(); if (!riding) riding = kc.gameObject.AddComponent<KnightRiding>();
        input = kc.GetComponent<KnightInput>(); cam = Camera.main; tpc = cam ? cam.GetComponent<ThirdPersonCamera>() : null; fov0 = cam ? cam.fieldOfView : 60f; if (tpc) { pivot0 = tpc.pivotOffset; shoulder0 = tpc.shoulderOffset; }
        Active = Companions = true; WeepingPortal.Held = true; KnightInput.Locked = true; if (tpc) tpc.enabled = false;

        var k = kc.transform; var toBoss = boss.transform.position - k.position; toBoss.y = 0f; toBoss.Normalize(); var perp = Vector3.Cross(Vector3.up, toBoss);
        horse.gameObject.SetActive(true); horse.target = null; horse.ridden = false; hAnim = horse.GetComponent<Animator>();
        // he hears hooves far down the beach: "They have come... my loyal companions. Your fate ends here."
        { var head = kc.GetComponent<Animator>().GetBoneTransform(HumanBodyBones.Head); var tb = boss.transform.position - k.position; tb.y = 0f; k.rotation = Quaternion.LookRotation(tb);
          jpFont = CoWFonts.OS(new[] { "Yu Mincho", "MS Mincho", "Yu Gothic", "Meiryo" }, 64); enFont = CoWFonts.OS(new[] { "Georgia", "Times New Roman" }, 64);
          for (float t = 0; t < 9f; t += Time.deltaTime)
          {   bars = Mathf.Clamp01(t * 2f) * Mathf.Clamp01((9f - t) * 2f); var hp0 = head ? head.position : k.position + Vector3.up * 1.7f;
              if (t < 4.5f) { float u = t / 4.5f; cam.transform.position = hp0 + k.forward * Mathf.Lerp(1.2f, 0.8f, u) + k.right * 0.3f; cam.transform.LookAt(hp0); cam.fieldOfView = 30f;
                  jp = "来たか…　我が忠実なる友よ。"; en = "They have come... my loyal companions."; }
              else { cam.transform.position = k.position - k.forward * 2.3f + k.right * 0.9f + Vector3.up * 1.25f; cam.transform.LookAt(boss.transform.position + Vector3.up * 1.4f); cam.fieldOfView = 36f;
                  jp = "貴様の命運、ここに尽きた。"; en = "Your fate ends here."; }
              subA = Mathf.Clamp01((t % 4.5f) * 2.5f) * Mathf.Clamp01((4.5f - t % 4.5f) * 2.5f);
              if (t > 2.5f && t - Time.deltaTime <= 2.5f) Haptics.Pulse(0.2f, 0.05f, 0.3f);   // distant hooves
              foreach (var (at, clip) in new[] { (0.3f, "Voice/samurai_companions"), (4.8f, "Voice/samurai_fate") })   // voice lines, if present in Resources
                  if (t >= at && t - Time.deltaTime < at) { var vc = Resources.Load<AudioClip>(clip); if (vc) { var vg = new GameObject("Samurai Voice"); var vs = vg.AddComponent<AudioSource>(); vs.clip = vc; vs.spatialBlend = 0f; vs.volume = 1f; vg.AddComponent<AudioReverbFilter>().reverbPreset = AudioReverbPreset.Hallway; vs.Play(); Destroy(vg, vc.length + 3f); } }
              yield return null; }
          jp = null; bars = 0f; }
        var run = BeachDir(k.position); perp = Vector3.Cross(Vector3.up, run);   // they come up the beach, never out of the sea
        horse.transform.position = Ground(k.position - run * 82f + perp * 3f); horse.transform.rotation = Quaternion.LookRotation(run); toBoss = run;
        if (wolf) { wolf.gameObject.SetActive(true); wolf.scripted = true; wolf.transform.position = Ground(horse.transform.position + perp * 2.2f); wolf.transform.rotation = horse.transform.rotation; }
        Vector3 meet = k.position + perp * 1.8f, fixedCam = Vector3.zero; int shot = -1; float lastPulse = 0f;
        for (float t = 0; t < 16f; t += Time.deltaTime)
        {
            var hp = horse.transform.position; float dist = Vector3.Distance(new Vector3(hp.x, 0, hp.z), new Vector3(meet.x, 0, meet.z));
            float sp = Mathf.Min(8f, 0.6f + dist * 0.8f);
            Run(horse.transform, meet, sp, 3f); if (hAnim) hAnim.SetFloat("Speed", dist < 0.3f ? 0f : sp);
            if (wolf) { Run(wolf.transform, horse.transform.position + perp * 2.2f + horse.transform.forward * 0.8f, sp * 1.05f, 4f); wolf.ScriptedAnim(sp > 0.5f ? 1 : 0); }
            var mid = hp + Vector3.up * 1.2f + (wolf ? (wolf.transform.position - hp) * 0.3f : Vector3.zero); var hf = horse.transform.forward;
            int s = t < 2.2f ? 0 : t < 4.4f ? 1 : t < 6.4f ? 2 : t < 8.4f ? 3 : t < 10.2f ? 4 : 5;
            if (s == 5 && dist < 1.2f) break;
            if (s != shot) { shot = s; fixedCam = Vector3.zero; }
            switch (s)
            {
                case 0:   // aerial crane: high behind them, sweeping down
                    cam.transform.position = hp - hf * Mathf.Lerp(14f, 9f, t / 2.2f) + Vector3.up * Mathf.Lerp(14f, 7f, t / 2.2f) - perp * 4f; cam.transform.LookAt(mid); cam.fieldOfView = 50f; break;
                case 1:   // side tracking dolly, sun behind them
                    cam.transform.position = hp - perp * 10f + hf * 3f + Vector3.up * 1.6f; cam.transform.LookAt(mid); cam.fieldOfView = 40f; break;
                case 2:   // hooves: low, right beside the galloping legs
                    cam.transform.position = Ground(hp + perp * -2.2f + hf * 1.2f) + Vector3.up * 0.45f; cam.transform.LookAt(hp + hf * 0.4f + Vector3.up * 0.7f); cam.fieldOfView = 58f; break;
                case 3:   // head-on telephoto: compressed, heat-hazy charge
                    if (fixedCam == Vector3.zero) fixedCam = Ground(hp + hf * 34f) + Vector3.up * 1.3f;
                    cam.transform.position = fixedCam; cam.transform.LookAt(mid); cam.fieldOfView = 16f; break;
                case 4:   // low pass: camera on the sand, they thunder by
                    if (fixedCam == Vector3.zero) fixedCam = Ground(hp + hf * 10f - perp * 2.5f) + Vector3.up * 0.35f;
                    cam.transform.position = fixedCam; cam.transform.rotation = Quaternion.Slerp(cam.transform.rotation, Quaternion.LookRotation(mid - fixedCam), Time.deltaTime * 8f); cam.fieldOfView = 50f; break;
                default:  // over his shoulder as they reach him; he turns toward them
                    var toH = hp - k.position; toH.y = 0f; if (toH.sqrMagnitude > 0.01f) k.rotation = Quaternion.Slerp(k.rotation, Quaternion.LookRotation(toH), Time.deltaTime * 2.5f);
                    cam.transform.position = Vector3.Lerp(cam.transform.position, k.position - toH.normalized * 2.6f + Vector3.up * 1.75f - perp * 0.7f, Time.deltaTime * 4f);
                    cam.transform.LookAt(mid); cam.fieldOfView = 45f; break;
            }
            if (t - lastPulse > 0.3f) { lastPulse = t; Haptics.Pulse(0.35f * Mathf.Clamp01(1f - dist / 60f), 0.05f, 0.07f); }   // hooves closing in
            yield return null;
        }        // 4: low front angle: he swings up into the saddle, the wolf runs on toward the Dread Knight and snarls
        if (hAnim) hAnim.SetFloat("Speed", 0f);
        horse.transform.rotation = Quaternion.LookRotation(toBoss); k.rotation = horse.transform.rotation;
        riding.Mount(horse); Haptics.Pulse(0.6f, 0.3f, 0.2f);
        var front = Ground(horse.transform.position + toBoss * 5f + perp * 1.5f) + Vector3.up * 0.9f;
        for (float t = 0; t < 2.6f; t += Time.deltaTime)
        {   cam.transform.position = Vector3.Lerp(front, front + Vector3.up * 0.8f - toBoss * 1.2f, t / 2.6f); cam.transform.LookAt(k.position + Vector3.up * 2.1f); cam.fieldOfView = 38f;
            if (wolf) { var wg = boss.transform.position - toBoss * 5f - perp * 2f; var wd = Vector3.Distance(wolf.transform.position, wg); if (wd > 0.5f) { Run(wolf.transform, wg, 9f, 6f); wolf.ScriptedAnim(1); } else { wolf.transform.rotation = Quaternion.Slerp(wolf.transform.rotation, Quaternion.LookRotation(boss.transform.position - wolf.transform.position), Time.deltaTime * 6f); wolf.ScriptedAnim(2); } }
            yield return null; }
        KnightInput.Locked = false; WeepingPortal.Held = false; wolfNext = Time.time + 2f; camYaw = horse.transform.eulerAngles.y; near0 = cam.nearClipPlane;   // tpc stays off: first-person riding
        { var sv = FindAnyObjectByType<UnityEngine.Rendering.Volume>(); noBlur = new GameObject("Riding No Blur"); if (sv) noBlur.layer = sv.gameObject.layer;   // circling camera: motion blur smeared him out
          var nv = noBlur.AddComponent<UnityEngine.Rendering.Volume>(); nv.isGlobal = true; nv.priority = 90f; var np = ScriptableObject.CreateInstance<UnityEngine.Rendering.VolumeProfile>();
          np.Add<UnityEngine.Rendering.Universal.MotionBlur>(true).intensity.Override(0f); nv.profile = np; }
        DarkKnightAI.Scripted = true; mountStart = Time.time;
        bAnim = boss.GetComponentInChildren<Animator>(); if (bAnim) { bRoot = bAnim.applyRootMotion; bAnim.applyRootMotion = false; }   // he holds his ground: swings must not walk him off the loop centre
        { var hc = Center(); boss.transform.position = new Vector3(hc.x, boss.transform.position.y, hc.z); if (bAnim && bAnim.transform != boss.transform) bAnim.transform.localPosition = new Vector3(0f, bAnim.transform.localPosition.y, 0f); } var rel = horse.transform.position - boss.transform.position; theta = Mathf.Atan2(rel.z, rel.x); passAng = theta + Mathf.PI; PlanPass();
    }

    // direction (pointing toward him) along which 8..50 m of path is dry sand above the sea
    Vector3 BeachDir(Vector3 at)
    {
        float sea = float.NegativeInfinity;
        foreach (var w in FindObjectsByType<UnityEngine.Rendering.HighDefinition.WaterSurface>()) sea = Mathf.Max(sea, w.transform.position.y);
        Vector3 best = Vector3.forward; float bestScore = float.NegativeInfinity;
        for (int i = 0; i < 36; i++)
        {   var dir = Quaternion.Euler(0, i * 10f, 0) * Vector3.forward; float worst = float.PositiveInfinity, prev = Ground(at).y, rough = 0f;
            for (float d = 6f; d <= 86f; d += 5f) { float y = Ground(at - dir * d).y; worst = Mathf.Min(worst, y - sea); rough += Mathf.Abs(y - prev); prev = y; }
            float score = (sea == float.NegativeInfinity ? 0f : Mathf.Min(worst, 1.5f) * 4f) - rough;   // dry, then flattest (along the shoreline)
            if (score > bestScore) { bestScore = score; best = dir; } }
        return best;
    }

    // first-person from the saddle: eyes just ahead of the helmet, gallop bob, glance toward each swing
    void LateUpdate()
    {
        if (!Active || unhorsed || !riding || !riding.IsRiding || KnightInput.Locked || !cam) return;
        if (passCamT > 0f)   // slow-mo side shot of the pass (wolf-height when it was a combo)
        {   passCamT -= Time.unscaledDeltaTime; if (passCamT <= 0f) Time.timeScale = 1f;
            var mid = (horse.transform.position + boss.transform.position) * 0.5f; var sd = Vector3.Cross(Vector3.up, (boss.transform.position - horse.transform.position).normalized);
            if (combo && wolf) { cam.transform.position = Ground(mid + sd * 3f) + Vector3.up * 0.5f; cam.transform.LookAt(mid + Vector3.up * 1.4f); }
            else { cam.transform.position = mid + sd * 4.8f + Vector3.up * 1.3f; cam.transform.LookAt(mid + Vector3.up * 1.3f); }
            cam.nearClipPlane = near0; cam.fieldOfView = 42f; return; }
        var head = kc.GetComponent<Animator>().GetBoneTransform(HumanBodyBones.Head); if (!head) return;
        float hs = hAnim ? hAnim.GetFloat("Speed") : 0f, gal = Mathf.Clamp01(hs / 8f);
        var tbz = Center() - head.position; float yawB = Mathf.Atan2(tbz.x, tbz.z) * Mathf.Rad2Deg;   // eyes stay locked on the Dread Knight while the horse circles him
        camYaw = Mathf.LerpAngle(camYaw, Mathf.LerpAngle(horse.transform.eulerAngles.y, yawB, 0.8f), Time.deltaTime * 5f);
        float glance = swingT >= 0f ? riding.swingSide * 28f * Mathf.Sin(Mathf.PI * Mathf.Clamp01(swingT / 0.8f)) : 0f;
        float bob = Mathf.Sin(Time.time * (hs > 5f ? 12f : 7f)) * gal * 0.045f;
        var flat = Quaternion.Euler(0f, camYaw, 0f);
        cam.transform.SetPositionAndRotation(head.position + flat * Vector3.forward * 0.32f + Vector3.up * (0.1f + bob), Quaternion.Euler(9f + bob * 25f, camYaw + glance, Mathf.Sin(Time.time * 6f) * gal * 1.2f));
        leanT = Mathf.Max(0f, leanT - Time.deltaTime); shakeAmt = Mathf.MoveTowards(shakeAmt, 0f, Time.deltaTime * 0.5f);
        float lean = Mathf.Sin(Mathf.PI * Mathf.Clamp01(1f - leanT / 0.6f)) * (leanT > 0f ? 1f : 0f);   // lean away from his blade
        cam.transform.position += -horse.transform.right * riding.swingSide * lean * 0.35f + Random.insideUnitSphere * shakeAmt; cam.transform.rotation *= Quaternion.Euler(0f, 0f, lean * 14f);
        cam.nearClipPlane = 0.05f; cam.fieldOfView = Mathf.Lerp(cam.fieldOfView, hs > 5f ? 80f : 70f, Time.deltaTime * 3f);
        if (tpc) tpc.SetYaw(camYaw);   // horse steering stays camera-relative
    }

    void Update()
    {
        if (Companions) Wolf();
        if (!Active || unhorsed || !riding || !riding.IsRiding || KnightInput.Locked) return;
        Duel();
    }

    // ---------- charge-pass duel: the horse loops the Dread Knight, dipping in close once a lap ----------
    float theta, passAng, mountStart, staggerUntil, pinReadyAt, wolfOutUntil, leanT, passCamT, shakeAmt, stumbleUntil, prevPhi = 999f;
    int hits; bool counter, leaned, counterDone, wolfSetup, wolfKick, combo; string prompt; Color promptCol;
    float R(float th) => 10f - 6.3f * Mathf.Pow(Mathf.Max(0f, Mathf.Cos(th - passAng)), 8f);
    public bool InPassCam => passCamT > 0f; public bool Riding => riding && riding.IsRiding;
    Animator bAnim; bool bRoot; GameObject noBlur; float wolfFlank = 1f;
    Vector3 Center() { var h = bAnim ? bAnim.GetBoneTransform(HumanBodyBones.Hips) : null; var p = boss.transform.position; return h ? new Vector3(h.position.x, p.y, h.position.z) : p; }   // where he actually stands
    Vector3 OnLoop(float th) { var b = Center(); return Ground(b + new Vector3(Mathf.Cos(th), 0f, Mathf.Sin(th)) * R(th)); }

    void PlanPass()
    {
        bool staggered = Time.time < staggerUntil;
        wolfKick = wolf && Time.time > wolfOutUntil && Random.value < 0.2f;
        counter = !wolfKick && !staggered && Random.value < 0.45f; leaned = counterDone = false;
        wolfSetup = wolf && !wolfKick && Time.time > wolfOutUntil && Random.value < 0.75f;
    }

    void Duel()
    {
        var b = boss.transform; float v = Time.time < stumbleUntil ? 4.5f : input.Move.y > 0.3f ? 10.5f : input.Move.y < -0.3f ? 6.5f : 8.5f;
        theta += v / R(theta) * Time.deltaTime;
        var p = OnLoop(theta); var ahead = OnLoop(theta + 0.08f) - p; ahead.y = 0f;
        horse.transform.position = p; if (ahead.sqrMagnitude > 1e-4f) horse.transform.rotation = Quaternion.Slerp(horse.transform.rotation, Quaternion.LookRotation(ahead), Time.deltaTime * 8f);
        if (hAnim) hAnim.SetFloat("Speed", v);
        float phi = Mathf.DeltaAngle(theta * Mathf.Rad2Deg, passAng * Mathf.Rad2Deg);   // degrees until the closest point (positive = approaching)
        // boss: braces facing the rider (or turns on the wolf)
        var bc = Center();
        var face = wolfKick && phi < 90f && phi > 20f && wolf ? wolf.transform.position - bc : horse.transform.position - bc; face.y = 0f;
        if (Time.time > staggerUntil) b.rotation = Quaternion.Slerp(b.rotation, Quaternion.LookRotation(face), Time.deltaTime * 6f);
        MountWolf(phi);
        // boss counter swing at the rider: lean away with Cross
        if (counter && !counterDone && Time.time > staggerUntil)
        {   if (phi < 95f && prevPhi >= 95f) { boss.CinematicSwing("Heavy"); Haptics.Pulse(0.4f, 0.8f, 0.15f); }
            if (phi < 92f && phi > 48f) { prompt = InputHints.Prompt(InputHints.Act.Dodge, "LEAN"); promptCol = new Color(1f, 0.35f, 0.3f); if (input.DodgePressed) { leaned = true; counterDone = true; leanT = 0.6f; Haptics.Pulse(0.3f, 0.2f, 0.1f); } }
            if (phi <= 48f && !leaned) { counterDone = true; kc.TakeHit(18f, kc.transform.position + Vector3.up * 1.5f, b); stumbleUntil = Time.time + 0.9f; shakeAmt = 0.25f; Haptics.Pulse(1f, 1f, 0.35f); Haptics.Flash(new Color(1f, 0.2f, 0.1f), 0.5f); } }
        // strike window around the closest point
        bool window = phi < 45f && phi > -30f; if (window && prompt == null) { prompt = InputHints.Prompt(InputHints.Act.Light, "STRIKE"); promptCol = new Color(1f, 0.85f, 0.45f); }
        if (window && prevPhi >= 45f) Haptics.Pulse(0.15f, 0.6f, 0.05f);   // tick: now
        if (window && swingT < 0f && (input.LightPressed || input.HeavyPressed))
        {   swingT = 0f; hitDone = false; combo = Time.time < staggerUntil; dmg = (input.HeavyPressed ? 70f : 55f) * (combo ? 2f : 1f);
            riding.swingSide = Vector3.Dot(bc - horse.transform.position, horse.transform.right) >= 0f ? 1 : -1; Haptics.Pulse(0.2f, 0.45f, 0.12f); }
        if (swingT >= 0f)
        {   swingT += Time.unscaledDeltaTime; riding.swing = swingT;
            if (!hitDone && swingT > 0.28f)
            {   hitDone = true;
                if (boss.TakeHit(dmg, bc + Vector3.up * 1.3f, kc.transform)) { hits++; boss.CinematicRecoil(); passCamT = 0.75f; Time.timeScale = 0.3f; Haptics.Pulse(1f, 0.9f, 0.3f); } }
            if (swingT > 0.8f) { swingT = -1f; riding.swing = -1f; } }
        if (phi < -40f && prevPhi >= -40f) { prompt = null; PlanPass(); if (hits >= 3 || Time.time - mountStart > 30f) StartCoroutine(Unhorse()); }   // lap over
        if (phi < -30f || phi > 95f) prompt = null;
        prevPhi = phi;
    }

    // wolf: flanks opposite the rider, bites to set up the pass (stagger = double damage), Triangle pins on command, may get kicked away
    void MountWolf(float phi)
    {
        if (!wolf) return; var b = Center();
        if (input.JumpSlamPressed && Time.time > pinReadyAt && Time.time > wolfOutUntil)
        {   pinReadyAt = Time.time + 12f; staggerUntil = Time.time + 2.2f; counter = false; wolfBite = 0f; boss.CinematicRecoil(); Haptics.Pulse(0.6f, 0.3f, 0.1f); }
        if (Time.time < wolfOutUntil) { wolf.ScriptedAnim(0); return; }   // limping back after a kick
        if (wolfKick && phi < 75f && phi > 70f && Vector3.Distance(wolf.transform.position, b) < 6f)
        {   wolfKick = false; boss.CinematicSwing("Heavy"); wolfOutUntil = Time.time + 6f; var away = wolf.transform.position - b; away.y = 0f;
            wolf.transform.position = Ground(wolf.transform.position + away.normalized * 3f); Haptics.Pulse(0.3f, 0.1f, 0.15f); return; }
        if (wolfSetup && phi < 150f && phi > 130f && wolfBite < 0f) { wolfSetup = false; wolfBite = 0f; }
        if (wolfBite >= 0f)
        {   wolfBite += Time.deltaTime;
            if (wolfBite < 0.4f) { Run(wolf.transform, b, 12f, 10f); wolf.ScriptedAnim(1); }
            else if (wolfBite < 1f) { wolf.ScriptedAnim(2); if (wolfBite - Time.deltaTime < 0.5f && wolfBite >= 0.5f) { boss.TakeHit(12f, b + Vector3.up * 0.8f, wolf.transform); boss.CinematicRecoil(); staggerUntil = Mathf.Max(staggerUntil, Time.time + 2.4f); wolfFlank = Random.Range(0f, 6.28f); counter = false; Haptics.Pulse(0.5f, 0.2f, 0.06f); Haptics.Pulse(0.5f, 0.2f, 0.06f); } }
            else wolfBite = -1f;
            return; }
        var goal = b + new Vector3(Mathf.Cos(wolfFlank), 0f, Mathf.Sin(wolfFlank)) * 2.4f;   // holds a flank, snarling at him, darting in every few seconds
        if (Vector3.Distance(wolf.transform.position, goal) > 0.4f) { Run(wolf.transform, goal, 9f, 6f); wolf.ScriptedAnim(1); }
        else { var fb = b - wolf.transform.position; fb.y = 0f; wolf.transform.rotation = Quaternion.Slerp(wolf.transform.rotation, Quaternion.LookRotation(fb), Time.deltaTime * 6f); wolf.ScriptedAnim(2); }
        if (Time.time > wolfNext) { wolfBite = 0f; wolfNext = Time.time + Random.Range(2.5f, 3.5f); }
    }

    string jp, en; float bars, subA; Font jpFont, enFont;
    void OnGUI()
    {
        float W = Screen.width, H = Screen.height;
        if (bars > 0f) { GUI.color = Color.black; GUI.DrawTexture(new Rect(0, 0, W, H * 0.11f * bars), Texture2D.whiteTexture); GUI.DrawTexture(new Rect(0, H - H * 0.11f * bars, W, H * 0.11f * bars), Texture2D.whiteTexture); GUI.color = Color.white; }
        if (jp != null && subA > 0.01f)
        {   var j = new GUIStyle(GUI.skin.label) { font = jpFont, fontSize = Mathf.RoundToInt(H * 0.052f), alignment = TextAnchor.MiddleCenter };
            j.normal.textColor = new Color(0f, 0f, 0f, 0.7f * subA); GUI.Label(new Rect(3, H * 0.87f + 3, W, H * 0.07f), jp, j);
            j.normal.textColor = new Color(1f, 0.96f, 0.9f, subA); GUI.Label(new Rect(0, H * 0.87f, W, H * 0.07f), jp, j);
            var e = new GUIStyle(j) { font = enFont, fontSize = Mathf.RoundToInt(H * 0.034f), fontStyle = FontStyle.Italic }; e.normal.textColor = new Color(0.9f, 0.8f, 0.6f, subA);
            GUI.Label(new Rect(0, H * 0.935f, W, H * 0.05f), en, e); }
        if (prompt != null && Active && !unhorsed)
        {   var st = new GUIStyle(GUI.skin.label) { fontSize = Mathf.RoundToInt(H * 0.035f), fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter };
            st.normal.textColor = new Color(0f, 0f, 0f, 0.6f); GUI.Label(new Rect(2, H * 0.68f + 2, W, H * 0.06f), prompt, st);
            st.normal.textColor = promptCol; GUI.Label(new Rect(0, H * 0.68f, W, H * 0.06f), prompt, st); }
    }
    // companion wolf: circles the Dread Knight and darts in for a bite every few seconds
    void Wolf()
    {
        if (!wolf || !boss || KnightInput.Locked && !unhorsed || Active && !unhorsed) return;
        if (boss.IsDead || WeepingPortal.Held || !boss.gameObject.activeInHierarchy) { wolf.ScriptedAnim(0); return; }
        var b = boss.transform.position;
        if (wolfBite >= 0f)
        {   wolfBite += Time.deltaTime;
            if (wolfBite < 0.45f) { Run(wolf.transform, b, 11f, 10f); wolf.ScriptedAnim(1); }
            else if (wolfBite < 1.05f) { wolf.ScriptedAnim(2); if (wolfBite - Time.deltaTime < 0.6f && wolfBite >= 0.6f && Vector3.Distance(wolf.transform.position, b) < 2.4f) boss.TakeHit(12f, b + Vector3.up * 0.8f, wolf.transform); }
            else { wolfBite = -1f; wolfNext = Time.time + Random.Range(3f, 5f); }
            var d = wolf.transform.position - b; d.y = 0f; if (d.magnitude < 1.4f && d.sqrMagnitude > 0.001f) wolf.transform.position += d.normalized * (1.4f - d.magnitude);
            return; }
        wolfAng += Time.deltaTime * 40f;
        var goal = b + Quaternion.Euler(0, wolfAng, 0) * Vector3.forward * 3.6f;
        Run(wolf.transform, goal, 6.5f, 6f); wolf.ScriptedAnim(Vector3.Distance(wolf.transform.position, goal) > 0.3f ? 1 : 0);
        if (Time.time > wolfNext) wolfBite = 0f;
    }

    IEnumerator Unhorse()
    {
        unhorsed = true; prompt = null; Time.timeScale = 1f; DarkKnightAI.Scripted = false; if (noBlur) Destroy(noBlur); if (bAnim) bAnim.applyRootMotion = bRoot; KnightInput.Locked = true; WeepingPortal.Held = true; riding.swing = -1f;
        boss.CinematicSwing("Heavy"); Haptics.Pulse(1f, 1f, 0.6f); Haptics.Flash(new Color(1f, 0.2f, 0.1f), 0.8f);
        if (tpc) tpc.enabled = false;
        var side = Vector3.Cross(Vector3.up, (boss.transform.position - horse.transform.position).normalized);
        Time.timeScale = 0.25f;
        for (float t = 0; t < 1.6f; t += Time.unscaledDeltaTime)     // slow-mo: low side shot as the blow lands
        {   var mid = (horse.transform.position + boss.transform.position) * 0.5f;
            cam.transform.position = mid + side * 5f + Vector3.up * 1.1f; cam.transform.LookAt(mid + Vector3.up * 1.4f); yield return null; }
        riding.Dismount(); Time.timeScale = 1f; cam.nearClipPlane = near0;
        var cc = kc.GetComponent<CharacterController>();
        for (float t = 0; t < 0.5f; t += Time.deltaTime) { if (cc && cc.enabled) cc.Move((-side * 6f * (1f - t / 0.5f) + Vector3.down * 2f) * Time.deltaTime); yield return null; }
        StartCoroutine(Bolt(side));
        cam.fieldOfView = fov0; if (tpc) tpc.enabled = true; KnightInput.Locked = false; WeepingPortal.Held = false; Active = false; Finished = true; wolfBite = 0f;   /* the wolf leaps in to cover him */ boss.CinematicEnd();
    }

    IEnumerator Bolt(Vector3 dir)
    {
        horse.ridden = false; horse.target = null; horse.transform.rotation = Quaternion.LookRotation(dir);
        for (float t = 0; t < 4f; t += Time.deltaTime) { horse.transform.position = Ground(horse.transform.position + horse.transform.forward * 10f * Time.deltaTime); if (hAnim) hAnim.SetFloat("Speed", 10f); yield return null; }
        horse.gameObject.SetActive(false);
    }
}
