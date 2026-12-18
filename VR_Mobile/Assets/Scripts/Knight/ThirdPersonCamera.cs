using UnityEngine;

// Orbit camera over the shoulder, with lock-on framing, collision and impulse shake.
public class ThirdPersonCamera : MonoBehaviour
{
    public Transform target;
    public KnightInput input;
    public Vector3 pivotOffset = new Vector3(0f, 1.6f, 0f);
    public float shoulderOffset = 0.8f;   // wider over-the-shoulder view: more of the knight's side and armour, less cape
    public float distance = 2.6f;   // closer default so armour detail reads
    [Range(0.5f, 1f)] public float closeness = 0.7f;   // overall pull-in on top of every framing rule
    public float minDistance = 1.4f, maxDistance = 7f;
    public float minPitch = -35f, maxPitch = 65f;
    public float followSharpness = 14f;
    [Tooltip("Horizontal catch-up speed: lower = the camera trails further behind the player before settling.")] public float lagSharpness = 4.5f;
    [Tooltip("Furthest the camera may trail behind (m).")] public float maxLag = 1.2f;
    public LayerMask collisionMask = ~0;

    public Transform LockTarget { get; set; }
    public Transform FrameTarget { get; set; }
    float fightBlend, nextScan;
    [Tooltip("Extra pull-back during a fight, plus 0.45 m per metre between the fighters.")] public float fightZoom = 1.8f;   // soft framing target (nearest enemy)
    public float Yaw => yaw;
    public void SetYaw(float y, float k = 1f) => yaw = Mathf.LerpAngle(yaw, y, k);   // cutscenes: swing round behind a scripted run

    float yaw, pitch = 12f, shake;
    Vector3 pivot;

    void Start()
    {
        if (target) { yaw = target.eulerAngles.y; pivot = target.position + pivotOffset; }
        Cursor.lockState = CursorLockMode.Locked; Cursor.visible = false;
    }

    public void Shake(float amount) { shake = Mathf.Max(shake, amount); fovKick = Mathf.Max(fovKick, amount * 6f); }   // impact: shake + brief FOV punch outward
    // AAA feel: velocity lookahead, sprint FOV, spring-damped FOV
    Vector3 lastTarget, lead; float bobPhase; float fovKick, fovNow, fovVel;
    // AAA move cams: Kick = springy positional jolt (follows a thrust); Lift = rise/pull-back/look-down offsets for leaps
    Vector3 kick; float liftH, liftD, liftP, liftHT, liftDT, liftPT;
    public void Kick(Vector3 worldOffset) => kick += worldOffset;
    // cinematic finisher shot: camera leaves the player, orbits low around the impact in slow-mo, then glides back
    Vector3 shotFocus, shotStartDir; float shotT = -1f, shotDur, shotArc; Transform shotTrack; float shotYOff, shotHeight, shotDist = 1f;
    // tracked version: the focus follows a moving target (e.g. the leap), camera raised for a top-down swirl
    public void FinisherShotTrack(Transform t, float yOff, Vector3 fromDir, float duration, float arc, float height) { FinisherShot(t.position + Vector3.up * yOff, fromDir, duration, arc, 1f); shotTrack = t; shotYOff = yOff; shotHeight = height; }
    public void FinisherShot(Vector3 focus, Vector3 fromDir, float duration = 0.9f, float arc = 70f, float distScale = 1f) { shotDist = distScale; shotFocus = focus; shotTrack = null; shotHeight = 0f; shotStartDir = fromDir.normalized; shotDur = duration; shotArc = arc * (Random.value < 0.5f ? 1f : -1f); shotT = 0f; }
    public void Lift(float height, float extraDistance, float pitch) { liftHT = height; liftDT = extraDistance; liftPT = pitch; }

    [Header("Cinematic attacks")]
    public float attackZoom = 0.95f;      // distance multiplier at full intensity
    public float attackFovPunch = -4f;   // degrees narrower during a swing
    public float attackRoll = 1.5f;        // dutch tilt in degrees
    public float attackSideYaw = 8f;    // swings toward a 3/4 view of the attack
    float cine, cineTarget, rollSign = 1f, baseFov = -1f, slowUntil;
    Camera cam;

    // Called by the knight when a swing starts: push in, narrow FOV, tilt and orbit slightly to frame the attack
    public void AttackCam(float intensity)
    {
        cineTarget = Mathf.Clamp01(intensity); rollSign = -rollSign;
    }
    public void AttackCamEnd() => cineTarget = 0f;
    // AAA attack moves: each swing the camera dips low and pushes in on a heroic up-angle, orbiting to alternate sides;
    // each landed blow gives a quick dolly punch-in that springs back
    float atkT = 9f, atkPow, atkSide = 1f, punch;
    public void AttackMove(float power) { atkT = 0f; atkPow = Mathf.Clamp01(power); atkSide = -atkSide; }
    public void ImpactPunch(float power) => punch = Mathf.Max(punch, Mathf.Clamp01(power));

    // Heavy impacts: short slow motion plus an FOV kick outward
    public void SlowMo(float seconds, float scale = 0.35f)
    {
        Time.timeScale = scale; slowUntil = Time.unscaledTime + seconds; cine = Mathf.Max(cine, 1f);
    }

    float lastLook = -10f;
    public void TickSlowMo() { if (slowUntil > 0f && Time.unscaledTime >= slowUntil) { Time.timeScale = 1f; slowUntil = 0f; } }

    void LateUpdate()
    {
        if (!target) return;
        if (LockTarget)
        {
            var to = LockTarget.position + Vector3.up * 1.0f - (target.position + pivotOffset);
            float wantYaw = Mathf.Atan2(to.x, to.z) * Mathf.Rad2Deg;
            float wantPitch = Mathf.Clamp(-Mathf.Atan2(to.y, new Vector2(to.x, to.z).magnitude) * Mathf.Rad2Deg + 10f, minPitch, maxPitch);
            float k = 1f - Mathf.Exp(-8f * Time.deltaTime);
            yaw = Mathf.LerpAngle(yaw, wantYaw, k); pitch = Mathf.Lerp(pitch, wantPitch, k);
        }
        else if (input)
        {
            yaw += input.Look.x; pitch = Mathf.Clamp(pitch - input.Look.y, minPitch, maxPitch);
            if (input.Look.sqrMagnitude > 0.0001f) lastLook = Time.unscaledTime;   // the player is aiming the camera himself
        }
        // combat framing: without lock-on, drift the view so the nearest enemy stays in shot with the player (no hard snap)
        if (!LockTarget && FrameTarget && target)
        {
            var toE = FrameTarget.position - target.position; toE.y = 0f;
            if (toE.magnitude < 14f && toE.magnitude > 0.5f)
            {
                float wantYaw = Mathf.Atan2(toE.x, toE.z) * Mathf.Rad2Deg; float yawOff = Mathf.DeltaAngle(yaw, wantYaw);
                float aim = yawOff - 8f;   // enemy sits just right of centre, player on the left third
                // only while the player isn't steering (else W+D orbits him around the enemy), and only to bring him back in shot
                bool steering = input && input.Move.sqrMagnitude > 0.01f || Time.unscaledTime - lastLook < 2.5f;   // don't fight the player's own camera drag / mouse look
                if (!steering && Mathf.Abs(aim) > 30f) yaw += (aim - Mathf.Sign(aim) * 30f) * (1f - Mathf.Exp(-1.2f * Time.deltaTime));
                pitch = Mathf.Lerp(pitch, 6f, 1f - Mathf.Exp(-1.5f * Time.deltaTime));   // near-level, slightly low: both fighters full-body
            }
        }
        // Mouse wheel zoom (close-ups show the wet / frosted armour)
        var mouse = UnityEngine.InputSystem.Mouse.current;
        if (mouse != null) distance = Mathf.Clamp(distance - mouse.scroll.ReadValue().y * 0.004f, minDistance, maxDistance);

        TickSlowMo();
        if (!cam) { cam = GetComponent<Camera>(); baseFov = cam.fieldOfView; }
        cine = Mathf.MoveTowards(cine, cineTarget, Time.unscaledDeltaTime * (cineTarget > cine ? 12f : 5f));   // snap in on the swing, quick pull back out after
        float ease = cine * cine * (3f - 2f * cine);
        // look-ahead: lead the framing in his travel direction; widen FOV and drop slightly when running
        var vel = Time.deltaTime > 0f ? (target.position - lastTarget) / Time.deltaTime : Vector3.zero; lastTarget = target.position; vel.y = 0f;
        float spd = Mathf.Clamp(vel.magnitude, 0f, 10f);
        lead = Vector3.Lerp(lead, Vector3.ClampMagnitude(vel * 0.22f, 1.6f) * (1f - fightBlend * 0.6f), 1f - Mathf.Exp(-2.5f * Time.unscaledDeltaTime));
        fovKick = Mathf.MoveTowards(fovKick, 0f, Time.unscaledDeltaTime * 14f);
        float fovWant = baseFov + attackFovPunch * ease + Mathf.InverseLerp(4f, 9f, spd) * 6f + fovKick;
        fovNow = Mathf.SmoothDamp(fovNow < 1f ? baseFov : fovNow, fovWant, ref fovVel, 0.12f, Mathf.Infinity, Time.unscaledDeltaTime);
        cam.fieldOfView = fovNow;

        // fight framing (any form): find the nearest live enemy, track a point between both fighters and pull back with their spread
        if (Time.unscaledTime > nextScan) { nextScan = Time.unscaledTime + 0.5f; var dk = FindAnyObjectByType<DarkKnightAI>(); FrameTarget = dk && !dk.IsDead && dk.InFight && Vector3.Distance(dk.transform.position, target.position) < 16f ? dk.transform : null; }
        fightBlend = Mathf.MoveTowards(fightBlend, FrameTarget ? 1f : 0f, Time.unscaledDeltaTime * 0.8f);
        // Wukong-style trail: he moves first, the camera catches up behind with a short delay (looser sideways than vertically)
        float run = Mathf.InverseLerp(2.5f, 8f, spd); bobPhase += Time.deltaTime * spd * 1.15f;
        var want = target.position + pivotOffset + lead + Vector3.up * (Mathf.Sin(bobPhase * 2f) * 0.045f * run);   // gentle footfall bob while running
        float sep = 0f;
        if (FrameTarget) { sep = Vector3.Distance(target.position, FrameTarget.position); var mid = Vector3.Lerp(target.position, FrameTarget.position, 0.35f); want = Vector3.Lerp(want, mid + pivotOffset, fightBlend); }
        float kh = 1f - Mathf.Exp(-Mathf.Max(lagSharpness, 9f) * (1f + run * 2.2f) * Time.deltaTime)   /* keeps up when running / dashing */, kv = 1f - Mathf.Exp(-followSharpness * Time.deltaTime);
        pivot = new Vector3(Mathf.Lerp(pivot.x, want.x, kh), Mathf.Lerp(pivot.y, want.y, kv), Mathf.Lerp(pivot.z, want.z, kh));
        var off = pivot - want; off.y = 0f; if (off.magnitude > maxLag) { off = off.normalized * maxLag; pivot = new Vector3(want.x + off.x, pivot.y, want.z + off.z); }
        float kl = 1f - Mathf.Exp(-6f * Time.unscaledDeltaTime);
        liftH = Mathf.Lerp(liftH, liftHT, kl); liftD = Mathf.Lerp(liftD, liftDT, kl); liftP = Mathf.Lerp(liftP, liftPT, kl);
        kick = Vector3.Lerp(kick, Vector3.zero, 1f - Mathf.Exp(-5f * Time.unscaledDeltaTime));
        var rot = Quaternion.Euler(pitch + liftP, yaw + attackSideYaw * rollSign * ease, attackRoll * rollSign * ease);
        var shoulder = pivot + Vector3.up * liftH + rot * Vector3.right * shoulderOffset;
        var dir = rot * Vector3.back;
        atkT += Time.unscaledDeltaTime; float aEnv = atkT < 0.7f ? Mathf.Sin(Mathf.PI * Mathf.Pow(atkT / 0.7f, 0.7f)) * atkPow : 0f;   // fast in, slower settle
        punch = Mathf.MoveTowards(punch, 0f, Time.unscaledDeltaTime * 4.5f);
        if (aEnv > 0f || punch > 0f)
        {
            float sweep = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(atkT / 0.55f)) * (atkT < 0.55f ? 1f : Mathf.Clamp01(1f - (atkT - 0.55f) / 1.1f)) * atkPow;   /* wide swirl: orbits round, holds, eases back */
            rot = rot * Quaternion.Euler(-6f * aEnv, atkSide * 32f * sweep, atkSide * 3f * aEnv);   // look up from low, swing round to one side
            dir = rot * Vector3.back; shoulder = pivot + Vector3.up * (liftH - 0.25f * aEnv) + rot * Vector3.right * shoulderOffset;
        }
        float closeIn = Mathf.Max(ease, aEnv);   // attacks: tighter framing, the fight pull-back mostly released
        float d = closeness * (1f + 0.22f * aEnv - 0.06f * punch * punch) * distance * Mathf.Lerp(1f, attackZoom, ease) * (1f - run * 0.15f * (1f - fightBlend)) + liftD + fightBlend * (fightZoom + Mathf.Min(sep, 10f) * 0.25f) * (1f - 0.2f * closeIn);
        // idle life: after ~2 s standing still, a slow sway round him and a periodic cinematic push-in
        bool still = input && input.Move.sqrMagnitude < 0.01f && input.Look.sqrMagnitude < 0.0001f && ease < 0.05f;
        idleFor = still ? idleFor + Time.unscaledDeltaTime : 0f;
        idleW = Mathf.MoveTowards(idleW, idleFor > 2f ? 1f : 0f, Time.unscaledDeltaTime * (still ? 0.5f : 3f));
        if (idleW > 0f)
        {
            float tt = Time.unscaledTime;
            rot = Quaternion.AngleAxis(Mathf.Sin(tt * 0.35f) * 6f * idleW, Vector3.up) * rot * Quaternion.Euler(Mathf.Sin(tt * 0.23f) * 1.5f * idleW, 0f, Mathf.Sin(tt * 0.29f) * 1.2f * idleW);
            // slow cinematic dolly-in: over ~9 s creep in to a low, close hero framing, then breathe gently
            float zin = Mathf.Clamp01((idleFor - 2f) / 9f); zin = zin * zin * (3f - 2f * zin);
            float breathe = Mathf.Sin(tt * 0.4f) * 0.04f * zin;
            d = Mathf.Lerp(d, d * (0.55f + breathe), zin * idleW);
            rot = rot * Quaternion.Euler(-4f * zin * idleW, 0f, 0f);   // tilt up slightly: low heroic angle
            if (cam) cam.fieldOfView -= 5f * zin * idleW;
            dir = rot * Vector3.back; shoulder = pivot + Vector3.up * liftH + rot * Vector3.right * shoulderOffset;
        }
        if (Physics.SphereCast(shoulder, 0.2f, dir, out var hit, distance, collisionMask, QueryTriggerInteraction.Ignore)
            && !hit.transform.IsChildOf(target))
            d = Mathf.Max(0.6f, hit.distance);
        transform.SetPositionAndRotation(shoulder + dir * d + kick, rot);
        if (shotT >= 0f)
        {
            shotT += Time.unscaledDeltaTime; float u = Mathf.Clamp01(shotT / shotDur);
            if (shotTrack) shotFocus = shotTrack.position + Vector3.up * shotYOff;
            float w = u < 0.25f ? u / 0.25f : u > 0.7f ? (1f - u) / 0.3f : 1f;   // longer, softer ease in/out: fluid w = w * w * (3f - 2f * w);        // ease in, hold, ease back to gameplay
            var od = Quaternion.AngleAxis(shotArc * u, Vector3.up) * shotStartDir;
            var cp = shotFocus + od * Mathf.Lerp(2.6f, 3.3f, u) * shotDist + Vector3.up * (Mathf.Lerp(0.1f, 0.45f, u) + shotHeight * Mathf.Sin(u * Mathf.PI));           // low orbit (or high, top-down, when shotHeight > 0)
            transform.position = Vector3.Lerp(transform.position, cp, w);
            transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(shotFocus + Vector3.up * 0.2f - cp), w);
            if (cam) cam.fieldOfView = Mathf.Lerp(cam.fieldOfView, 38f, w);
            if (u >= 1f) shotT = -1f;
        }

        // fluid AAA finish: glide toward the computed pose (no snapping), then a noise-based shake with a little roll
        var wantPos = transform.position; var wantRot = transform.rotation;
        if (!smoothInit) { smoothPos = wantPos; smoothRot = wantRot; smoothInit = true; }
        float sdt = Time.unscaledDeltaTime;
        smoothPos = Vector3.SmoothDamp(smoothPos, wantPos, ref smoothVel, shotT >= 0f ? 0.03f : 0.075f, Mathf.Infinity, sdt);
        smoothRot = Quaternion.Slerp(smoothRot, wantRot, 1f - Mathf.Exp(-(shotT >= 0f ? 30f : 16f) * sdt));
        noiseT += sdt * (8f + shake * 20f);
        float hand = 0.006f + shake * 0.09f;                                      // faint handheld drift + impact shake
        var n = new Vector3(Mathf.PerlinNoise(noiseT, 0.1f) - 0.5f, Mathf.PerlinNoise(0.3f, noiseT) - 0.5f, Mathf.PerlinNoise(noiseT, 0.7f) - 0.5f) * 2f;
        transform.SetPositionAndRotation(smoothPos + smoothRot * n * hand, smoothRot * Quaternion.Euler(n.y * shake * 1.2f, n.x * shake * 1.2f, n.z * (0.15f + shake * 2.5f)));
        shake = Mathf.Max(0f, shake - sdt * 3f);
    }
    float idleFor, idleW;
    Vector3 smoothPos, smoothVel; Quaternion smoothRot; bool smoothInit; float noiseT;
}
