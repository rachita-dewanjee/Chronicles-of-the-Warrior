using System.Linq;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

// Third-person great-sword knight: locomotion, lock-on strafing, light combo, heavy and sprint attacks,
// block, dodge (i-frames), sword hit detection with hitstop and camera shake, hit reactions and death.
// Animator states are created by Tools/Characters/Build Knight Animator.
[RequireComponent(typeof(CharacterController), typeof(KnightInput))]
public class KnightController : MonoBehaviour, IDamageable
{
    [System.Serializable]
    public class Attack
    {
        public string state; public float damage = 20f;
        [Range(0, 1)] public float hitStart = 0.3f, hitEnd = 0.5f;
        [Range(0, 1)] public float comboOpen = 0.45f, exitAt = 0.85f;
        public float shake = 0.4f;
    }

    [Header("Movement")]
    public float walkSpeed = 1.7f, runSpeed = 3.8f, sprintSpeed = 5.6f, strafeSpeed = 2.2f;
    public float turnSpeed = 720f, acceleration = 12f, gravity = -20f;
    [Tooltip("Ground speed of the walk/run clips (measured on import). Playback is scaled to match movement so feet don't slide.")]
    public float walkAnimSpeed = 0.96f, runAnimSpeed = 1.91f;

    [Header("Dodge")]
    public float dodgeDistance = 4f, dodgeTime = 0.35f, dodgeCooldown = 0.3f;

    [Header("Combat")]
    public Attack[] lightCombo =
    {
        new Attack { state = "Light1", damage = 20f, hitStart = 0.30f, hitEnd = 0.50f, comboOpen = 0.40f, exitAt = 0.80f },
        new Attack { state = "Light2", damage = 22f, hitStart = 0.30f, hitEnd = 0.52f, comboOpen = 0.42f, exitAt = 0.82f },
        new Attack { state = "Light3", damage = 32f, hitStart = 0.32f, hitEnd = 0.58f, comboOpen = 0.95f, exitAt = 0.88f, shake = 0.7f },
    };
    public Attack heavy = new Attack { state = "Heavy", damage = 48f, hitStart = 0.35f, hitEnd = 0.62f, comboOpen = 0.95f, exitAt = 0.9f, shake = 1f };
    public Attack sprintAttack = new Attack { state = "SprintAttack", damage = 36f, hitStart = 0.25f, hitEnd = 0.55f, comboOpen = 0.95f, exitAt = 0.85f, shake = 0.8f };
    public Attack spinAttack = new Attack { state = "Spin", damage = 22f, hitStart = 0.2f, hitEnd = 0.8f, comboOpen = 0.78f, exitAt = 0.9f, shake = 0.5f };
    public Attack special = new Attack { state = "Special", damage = 40f, hitStart = 0.2f, hitEnd = 0.75f, comboOpen = 0.95f, exitAt = 0.92f, shake = 0.9f };
    public float bladeRadius = 0.12f, hitstop = 0.07f, inputBuffer = 0.3f, lockRange = 15f;

    [Header("Health")]
    public float maxHealth = 200f;
    public float Health { get; private set; }
    static UnityEngine.Rendering.HighDefinition.WaterSurface pond; static bool pondSearched;
    bool InPond()
    {
        if (!pondSearched) { pondSearched = true; pond = FindAnyObjectByType<UnityEngine.Rendering.HighDefinition.WaterSurface>(); }
        if (!pond) return false; var l = pond.transform.InverseTransformPoint(transform.position);   // pond plane is a 1x1 unit scaled to the pond size
        return transform.position.y < pond.transform.position.y + 0.4f && (l.x * l.x + l.z * l.z) < 0.25f;
    }
    int pendingWeapon = -1;
    public float HealthFraction => maxHealth > 0f ? Health / maxHealth : 1f;
    public bool IsDead => Health <= 0f;
    public bool IsBlocking { get; private set; }

    [Header("References")]
    public ThirdPersonCamera cam;
    public Transform sword;
    [Tooltip("The model was posed with the sword planted point-down (reverse grip). Mixamo clips expect the blade out of the thumb side, so flip it 180Ã‚Â° around the grip.")]
    public bool flipSwordGrip = true;

    CharacterController cc; Animator anim; KnightInput input; KnightSfx sfx;
    bool HitSound(float dmg = 0f) { if (sfx || (sfx = GetComponent<KnightSfx>())) sfx.Hit(); if (dmg >= 36f) CineFx.HitStop(dmg >= 48f ? 0.085f : 0.06f); return true; }   // heavy blows: brief hit-stop   // always true: never changes hit logic
    Vector3 velocity; float vertical;
    Attack current; int comboIndex = -1; float bufferedLight = -1f, bufferedHeavy = -1f;
    readonly HashSet<IDamageable> struck = new HashSet<IDamageable>();
    Vector3 bladeA, bladeB; float bladeLen; bool bladeReady;
    public bool Attacking => current != null || staffMove;
    public Transform StaffMeshT => staffMesh; public Vector3 BladeA => bladeA; public Vector3 BladeB => bladeB; public Vector3 StaffA => staffA; public Vector3 StaffB => staffB; public bool BladeReady => bladeReady;
    bool dodging, inHitReaction; float dodgeReady;
    static readonly int SpeedId = Animator.StringToHash("Speed"), MoveXId = Animator.StringToHash("MoveX"), MoveYId = Animator.StringToHash("MoveY");

    void Awake()
    {
        cc = GetComponent<CharacterController>(); anim = GetComponent<Animator>(); input = GetComponent<KnightInput>();
        var km = Resources.Load<RuntimeAnimatorController>("KnightMoves"); if (km && anim) anim.runtimeAnimatorController = km;   // one-handed sword move-set (DoubleL RPG pack)
        // no cape: hide its mesh and stop its cloth spring
        foreach (var smr in GetComponentsInChildren<SkinnedMeshRenderer>(true))
            if (smr.name.ToLower().Contains("cape") || (smr.sharedMesh && smr.sharedMesh.name.ToLower().Contains("cape"))) smr.enabled = false;
        var capeSpring = GetComponent<CapeSpring>(); if (capeSpring) capeSpring.enabled = false;
        foreach (var t in GetComponentsInChildren<Transform>(true))   // cape skinned into the body mesh: collapse its bone chain
            if ((t.name.ToLower().Contains("cape") && !(t.parent && t.parent.name.ToLower().Contains("cape"))) || t.name == "c_tail_00.x") t.localScale = Vector3.zero;   // cape = c_tail chain
        if (!cam) cam = FindAnyObjectByType<ThirdPersonCamera>();   // scene builders' link to the camera isn't always saved on the prefab instance
        maxHealth = Mathf.Max(maxHealth, 300f); Health = maxHealth;
        anim.applyRootMotion = true;
        if (!sword) { var s = FindDeep(transform, "Sword"); if (s) sword = s; }
        swordRoot = sword;
        if (flipSwordGrip) FlipGrip();
        SetupBlade();
        swordMesh = sword; swordA = bladeA; swordB = bladeB;
        SetupStaff();
        Equip(2);   // default: dual carry (sword right, staff left) with the swagger walk
    }

    [Header("Staff (weapon 2)")]
    public Transform staff;
    [Tooltip("How far the staff's centre sits below the right hand, along the shaft.")]
    public float staffCenterOffset = 0.22f;
    [Tooltip("Left-hand distance from the right hand on the staff (wider two-hand grip).")]
    public float staffHandSpacing = 0.45f;
    public int CurrentWeapon { get; private set; }
    public RuntimeAnimatorController staffController;
    [Tooltip("Dual mode (key 3): swagger walk + confident idle override.")]
    public RuntimeAnimatorController dualController;
    [Tooltip("Dual mode staff carry: where along the staff (0 = top end, 1 = bottom) the left hand grips it.")]
    [Range(0, 1)] public float dualGripAlong = 0.3f;
    [Tooltip("Playback speed of staff attacks: below 1 gives heavier, more dramatic swings.")]
    public float staffAttackSpeed = 1.15f;
    float attackSpeed = 1f;

    [Header("Staff twirl (hold R / LT)")]
    public float spinMaxSpeed = 900f;    // degrees per second at full speed (higher strobes at 60 fps)
    public float spinDamage = 9f, spinTick = 0.12f;
    public bool IsSpinning { get; private set; }
    float spinAngle, spinSpeed, spinNextTick;
    Vector3 staffAxisLocal, staffCenterLocal, staffRestPos; Quaternion staffRestRot;

    // Twirl: the staff whirls around its centre in front of the body (plane facing forward),
    // the right hand is pulled to chest height by IK and the left hand lets go.
    void UpdateSpin()
    {
        bool want = (CurrentWeapon == 1 && input.SpinHeld && current == null && !inHitReaction && !dodging && staffMesh) || tauntSpin;
        if (want && !IsSpinning) { IsSpinning = true; spinAngle = 0f; spinNextTick = Time.time + 0.15f; }
        spinSpeed = Mathf.MoveTowards(spinSpeed, want ? spinMaxSpeed : 0f, Time.deltaTime * spinMaxSpeed * (want ? 2.5f : 4f));
        if (!want && IsSpinning && spinSpeed <= 1f)
        {
            IsSpinning = false; staff.localPosition = staffRestPos; staff.localRotation = staffRestRot;
            foreach (var t in spinTrails) { t.emitting = false; t.Clear(); }
            if (cam) cam.AttackCamEnd();
        }
        if (IsSpinning && want && !tauntSpin && Time.time >= spinNextTick)
        {
            spinNextTick = Time.time + spinTick;
            var center = staffMesh.TransformPoint(staffCenterLocal);
            float reach = Vector3.Scale(staffMesh.lossyScale, staffMesh.GetComponent<MeshFilter>().sharedMesh.bounds.extents).magnitude;
            foreach (var col in Physics.OverlapSphere(center, reach, ~0, QueryTriggerInteraction.Collide))
            {
                if (col.transform.IsChildOf(transform)) continue;
                var d = col.GetComponentInParent<IDamageable>();
                if (d != null && !d.IsDead && d.TakeHit(spinDamage, col.ClosestPoint(center), transform) && cam) { cam.Shake(0.25f); if (sfx || (sfx = GetComponent<KnightSfx>())) sfx.Hit(); }
            }
            if (cam) cam.AttackCam(0.45f);
        }
    }

    // ---------------- swagger taunt (T): showy one-hand twirl, then the staff slung across the shoulders, wrists draped over it ----------------
    bool tauntSpin; float tauntRest; public bool Taunting { get; private set; }
    IEnumerator Taunt()
    {
        Taunting = true; tauntSpin = true; idleSpin = true; tauntRest = 0f; locoHold = 0f;
        spinT0 = Time.time;
        for (float t = 0; t < 3.6f && Taunting; t += Time.deltaTime) { UpdateSpin(); yield return null; }
        tauntSpin = false;
        while (IsSpinning) { UpdateSpin(); yield return null; }         // twirl winds down
        idleSpin = false; nextCarrySpin = Time.time + Random.Range(2.5f, 4f);
        if (!Taunting || useMorningStar) { Taunting = false; tauntRest = 0f; yield break; }
        yield return RestLoop();
    }
    // Staff-only default idle: staff slung across the shoulders, wrists draped over it, slow weight-shift sway. Until you move.
    IEnumerator RestLoop()
    {
        Taunting = true; locoHold = 0f; CrossTo("Locomotion");   // plain idle body: the "Being Cocky" clip folded the wrists
        float nextSpin = Time.time + Random.Range(2.5f, 4f);             // every few seconds of standing: an idle twirl
        while (Taunting)
        {
            tauntRest = Mathf.Min(1f, tauntRest + Time.deltaTime * 3f);
            if (Time.time > nextSpin) { stanceCo = StartCoroutine(Taunt()); yield break; }
            yield return null;
        }
    }
    // the same twirl while walking: staff comes off the shoulders, whirls with the sway, goes back up
    IEnumerator CarrySpin()
    {
        idleSpin = true; tauntSpin = true; spinT0 = Time.time;
        for (float t = 0; t < 3.6f && tauntSpin; t += Time.deltaTime) { UpdateSpin(); yield return null; }
        tauntSpin = false;
        while (IsSpinning) { UpdateSpin(); yield return null; }
        idleSpin = false; nextCarrySpin = Time.time + Random.Range(2.5f, 4f);
    }
    bool idleSpin; float nextCarrySpin; Coroutine carryCo;
    readonly Quaternion[] gripLocal = new Quaternion[2]; readonly bool[] gripSet = new bool[2];
    public bool IdleSpinning => idleSpin && IsSpinning;
    public float SpinAmount => spinMaxSpeed > 0f ? spinSpeed / spinMaxSpeed : 0f;
    public Material spinDistortionMaterial;

    void EndTaunt()
    {
        if (carryCo != null) { StopCoroutine(carryCo); carryCo = null; }
        if (idleSpin) { IsSpinning = false; spinSpeed = 0f; idleSpin = false; nextCarrySpin = Time.time + Random.Range(2.5f, 4f); }
        Taunting = false; tauntSpin = false; tauntRest = 0f; locoHold = 0f; idleSince = Time.time;
        if (staff) { staff.localPosition = staffRestPos; staff.localRotation = staffRestRot; }
    }
    float idleSince, spinT0; Coroutine stanceCo;
    Vector3 NeckRest() { var c = anim.GetBoneTransform(HumanBodyBones.Neck) ?? anim.GetBoneTransform(HumanBodyBones.Chest); return c.position - transform.forward * 0.12f + transform.up * 0.05f; }   // behind the head, on the upper back
    // frozen grip: once the IK has put both hands on the staff, record the arm chain's local rotations and replay them,
    // so idle/walk animation never bends or twists the arms or wrists while the staff is shouldered
    static readonly HumanBodyBones[] ArmBones = { HumanBodyBones.RightShoulder, HumanBodyBones.RightUpperArm, HumanBodyBones.RightLowerArm, HumanBodyBones.RightHand,
                                                  HumanBodyBones.LeftShoulder, HumanBodyBones.LeftUpperArm, HumanBodyBones.LeftLowerArm, HumanBodyBones.LeftHand };
    readonly Quaternion[] armPose = new Quaternion[8]; bool armsCaptured; float fullSince = -1f;
    void HoldArms()
    {
        if (!armsCaptured)
        {
            if (tauntRest < 1f) { fullSince = -1f; return; }
            if (fullSince < 0f) fullSince = Time.time;
            if (Time.time - fullSince < 0.35f) return;                        // let the IK settle first
            for (int i = 0; i < 8; i++) { var b = anim.GetBoneTransform(ArmBones[i]); if (b) armPose[i] = b.localRotation; }
            armsCaptured = true;
        }
        float w = tauntRest;
        for (int i = 0; i < 8; i++) { var b = anim.GetBoneTransform(ArmBones[i]); if (b) b.localRotation = Quaternion.Slerp(b.localRotation, armPose[i], w); }
    }
    Vector3 HipGrip() => transform.position + transform.up * 0.92f + transform.right * 0.3f + transform.forward * 0.12f;
    Vector3 RestAxis() => (transform.right + transform.up * 0.12f).normalized;
    // left-right sway: idle = slow weight shift; spin = the twirl swings side to side (figure-8), body turning with it
    float Sway() => IsSpinning ? Mathf.Sin((Time.time - spinT0) * 3.3f) : Mathf.Sin(Time.time * 1.1f) * 0.35f;

    GoldenArcs[] spinArcs;
    public Material sparkArcMaterial, sparkMaterial;

    // ---------------- samurai staff moves ----------------
    bool staffMove; Vector3 moveAxis; float moveExtend = 1f; Vector3 baseStaffScale; int longAxis = -1;
    Vector3 Fist() { var h = anim.GetBoneTransform(HumanBodyBones.RightHand); var f = anim.GetBoneTransform(HumanBodyBones.RightMiddleProximal); return h && f ? h.position + (f.position - h.position) * 0.7f : transform.position + Vector3.up * 1.2f; }
    void StaffPose()   // staff along moveAxis from the fist, stretched by moveExtend along its own length
    {
        if (longAxis < 0) { baseStaffScale = staffMesh.localScale; var a = staffAxisLocal; longAxis = Mathf.Abs(a.x) > Mathf.Abs(a.y) ? (Mathf.Abs(a.x) > Mathf.Abs(a.z) ? 0 : 2) : (Mathf.Abs(a.y) > Mathf.Abs(a.z) ? 1 : 2); }
        var s = baseStaffScale; s[longAxis] *= moveExtend; staffMesh.localScale = s;
        var ab = staffMesh.TransformPoint(staffB) - staffMesh.TransformPoint(staffA);
        staff.rotation = Quaternion.FromToRotation(ab, moveAxis) * staff.rotation;
        staff.position += Fist() - (staffMesh.TransformPoint(staffA) + staffMesh.TransformPoint(staffB)) * 0.5f + moveAxis * Vector3.Distance(staffMesh.TransformPoint(staffA), staffMesh.TransformPoint(staffB)) * 0.4f;
    }
    void EndStaffMove() { staffMove = false; moveExtend = 1f; if (longAxis >= 0) staffMesh.localScale = baseStaffScale; staff.localPosition = staffRestPos; staff.localRotation = staffRestRot; if (cam) cam.AttackCamEnd(); idleSince = Time.time; }
    void FaceTarget() { var t = NearestEnemy(10f); if (!t) return; var d = t.position - transform.position; d.y = 0f; if (d.sqrMagnitude > 0.01f) transform.rotation = Quaternion.LookRotation(d); }
    void HitArea(Vector3 a, Vector3 b, float radius, float dmg, float push)
    {
        var hit = new HashSet<IDamageable>();
        foreach (var col in Physics.OverlapCapsule(a, b, radius, ~0, QueryTriggerInteraction.Collide))
        {
            if (col.transform.IsChildOf(transform)) continue;
            var d = col.GetComponentInParent<IDamageable>(); if (d == null || d.IsDead || !hit.Add(d)) continue;
            if (d.TakeHit(dmg, col.ClosestPoint((a + b) * 0.5f), transform)) { HitSound(); if (d is DarkKnightAI dk) dk.Knockback(dk.transform.position - transform.position, push); }
        }
    }

    // V: staff shoots out to ~3x length in a straight thrust and shoves him back
    IEnumerator StaffPush()
    {
        staffMove = true; FaceTarget(); if (sfx || (sfx = GetComponent<KnightSfx>())) sfx.Swing();
        anim.CrossFadeInFixedTime(heavy.state, 0.08f, 0, 0.25f); if (cam) cam.AttackCam(1f);
        bool hitDone = false;
        for (float t = 0; t < 0.75f; t += Time.deltaTime)
        {
            moveAxis = (transform.forward + Vector3.down * 0.05f).normalized;
            moveExtend = t < 0.12f ? 1f : t < 0.25f ? Mathf.Lerp(1f, 3.2f, (t - 0.12f) / 0.13f) : t < 0.45f ? 3.2f : Mathf.Lerp(3.2f, 1f, (t - 0.45f) / 0.3f);
            if (!hitDone && t >= 0.25f)
            {
                hitDone = true; var f = Fist();
                HitArea(f, f + transform.forward * 3.6f, 0.45f, 38f, 3.5f);
                if (cam) cam.Kick(transform.forward * 0.9f + Vector3.down * 0.1f);
                if (sfx || (sfx = GetComponent<KnightSfx>())) { sfx.Unsheathe(); sfx.Swing(); }   // ringing shaft + whoosh   // camera lunges along the thrust, then springs back
                if (cam) { cam.Shake(0.55f); cam.SlowMo(0.12f, 0.15f); }
                StartCoroutine(Hitstop());
            }
            yield return null;
        }
        EndStaffMove();
    }

    // B: high leap, short hang at the top, staff raised; fast drop into an overhead blow that hits all around the landing
    // full 360 swirl that carries him in and lands a heavy blow
    IEnumerator SwirlStrike()
    {
        staffMove = true; FaceTarget(); var tgt = NearestEnemy(8f); float yaw0 = transform.eulerAngles.y;
        var go = tgt ? tgt.position - transform.position : transform.forward; go.y = 0f; float reach = tgt ? Mathf.Clamp(go.magnitude - 1.4f, 0f, 3.5f) : 2f; go = go.sqrMagnitude > 0.01f ? go.normalized : transform.forward;
        anim.CrossFadeInFixedTime(heavy.state, 0.08f, 0, 0f); anim.speed = 0.6f;
        if (sfx || (sfx = GetComponent<KnightSfx>())) sfx.Swing(); if (cam) { cam.AttackCam(1f); cam.Shake(0.15f); }
        const float spin = 0.5f; bool mid = false;
        for (float t = 0; t < spin; t += Time.deltaTime)
        {   float u = t / spin, e = u * u * (3f - 2f * u);
            transform.rotation = Quaternion.Euler(0f, yaw0 + 360f * e, 0f);
            cc.Move(go * (reach / spin) * Time.deltaTime + Vector3.down * 2f * Time.deltaTime);
            if (!mid && u > 0.5f) { mid = true; if (sfx || (sfx = GetComponent<KnightSfx>())) sfx.Swing(); }
            yield return null; }
        transform.rotation = Quaternion.LookRotation(go); anim.speed = 1.4f;
        var c = transform.position + go * 1.3f;
        HitArea(c + Vector3.up * 0.2f, c + Vector3.up * 1.6f, 2.8f, 38f, 3.5f);
        if (cam) { cam.Shake(1f); cam.SlowMo(0.15f, 0.2f); cam.Kick(go * 0.3f); } StartCoroutine(Hitstop());
        if (sfx || (sfx = GetComponent<KnightSfx>())) { sfx.Slam(); sfx.Hit(); }
        for (float t = 0; t < 0.35f; t += Time.deltaTime) yield return null;
        anim.speed = 1f; staffMove = false; if (cam) cam.AttackCamEnd(); idleSince = Time.time;
    }

    IEnumerator LeapBlow()
    {
        staffMove = true; FaceTarget(); var tgt = NearestEnemy(10f);
        var land = tgt ? tgt.position - (tgt.position - transform.position).normalized * 1.3f : transform.position + transform.forward * 4f; land.y = transform.position.y;
        var start = transform.position; float vy = 10f, airT = 0f; bool dived = false; if (cam) cam.Lift(1.6f, 1.8f, 14f);   // rise + pull back, looking down anim.CrossFadeInFixedTime(heavy.state, 0.1f, 0, 0f); anim.speed = 0.35f;
        if (sfx || (sfx = GetComponent<KnightSfx>())) sfx.Swing(); if (cam) cam.AttackCam(1f);
        while (true)
        {
            float dt = Time.deltaTime; airT += dt;
            float g = Mathf.Abs(vy) < 2.5f ? 8f : vy < 0f ? 55f : 26f;                  // floaty apex, slammed descent
            vy -= g * dt;
            var flat = Vector3.MoveTowards(new Vector3(transform.position.x, 0, transform.position.z), new Vector3(land.x, 0, land.z), 9f * dt);
            cc.Move(new Vector3(flat.x - transform.position.x, vy * dt, flat.z - transform.position.z));
            moveAxis = vy > 0f ? (Vector3.up * 0.9f - transform.forward * 0.3f).normalized : Vector3.Slerp(Vector3.up, (transform.forward - Vector3.up * 0.6f).normalized, Mathf.Clamp01(-vy / 12f)).normalized;   // raised, then whipped down
            moveExtend = vy < 0f ? Mathf.Lerp(1f, 1.8f, Mathf.Clamp01(-vy / 15f)) : 1f;
            if (vy < 0f) { anim.speed = 1.2f; if (!dived && cam) { dived = true; cam.Lift(0.2f, -0.6f, 4f); if (sfx || (sfx = GetComponent<KnightSfx>())) sfx.Swing(); } }   // dive in with him
            if ((cc.isGrounded && vy < 0f && airT > 0.2f) || airT > 2.5f) break;
            yield return null;
        }
        var f = Fist(); var c = transform.position + transform.forward * 1.4f;
        HitArea(c + Vector3.up * 0.2f, c + Vector3.up * 1.6f, 2.6f, 60f, 4.5f);
        if (cam) { cam.Shake(1.3f); cam.SlowMo(0.2f, 0.12f); cam.Kick(Vector3.down * 0.5f); cam.Lift(0f, 0f, 0f); } StartCoroutine(Hitstop());
        if (sfx || (sfx = GetComponent<KnightSfx>())) { sfx.Slam(); sfx.Hit(); }
        anim.speed = 1f; for (float t = 0; t < 0.45f; t += Time.deltaTime) { moveAxis = (transform.forward - Vector3.up * 0.6f).normalized; yield return null; }
        EndStaffMove();
    }

    // one-time grip fix: the sword was mounted for the two-handed great-sword pose; re-seat it so the blade leaves the
    // fist on the thumb side (how a one-handed sword is held) instead of pointing back over the shoulder
    bool gripFixed;
    void FixSwordGrip()
    {
        gripFixed = true;
        var h = anim.GetBoneTransform(HumanBodyBones.RightHand); var m = anim.GetBoneTransform(HumanBodyBones.RightMiddleProximal); var th = anim.GetBoneTransform(HumanBodyBones.RightThumbProximal);
        if (!h || !m || !th || !sword) return;
        var finger = (m.position - h.position).normalized;
        var thumb = Vector3.ProjectOnPlane(th.position - h.position, finger).normalized;
        var blade = (sword.TransformPoint(bladeB) - sword.TransformPoint(bladeA)).normalized;
        var grip = sword.TransformPoint(bladeA);
        var corr = Quaternion.FromToRotation(blade, thumb);
        sword.rotation = corr * sword.rotation;
        // in the idle pose the blade must point forward/up, never back over the shoulder: flip across the fist if it does
        var bd = (sword.TransformPoint(bladeB) - sword.TransformPoint(bladeA)).normalized;
        if (Vector3.Dot(bd, transform.forward) < 0f) sword.rotation = Quaternion.AngleAxis(180f, finger) * sword.rotation;
        sword.position += grip - sword.TransformPoint(bladeA);   // keep the hilt in the fist
    }

    void LateUpdate()
    {

        if (impactVol) { impactPulse = Mathf.MoveTowards(impactPulse, 0f, Time.unscaledDeltaTime * 4f); impactVol.weight = impactPulse * impactPulse; }   // fast snap back
        if (staffMove && staffMesh) { StaffPose(); return; }
        // anything that needs the staff in hand (attack, dodge, hit, block, weapon swap) drops the shoulder carry at once
        if (tauntRest > 0f && !Taunting && (current != null || dodging || inHitReaction || IsBlocking || CurrentWeapon != 1 || IsDead)) EndTaunt();
        if (staffMesh && sparkArcMaterial && spinArcs == null)
        {
            spinArcs = new GoldenArcs[2]; int k = 0;
            if (!GetComponent<SpinFx>()) gameObject.AddComponent<SpinFx>().distortionMaterial = spinDistortionMaterial;
            foreach (var p in new[] { staffA, staffB })
            {
                var a = new GameObject("Spin Sparks").AddComponent<GoldenArcs>(); a.transform.SetParent(staffMesh, false); a.transform.localPosition = p;
                a.arcMaterial = sparkArcMaterial; a.sparkMaterial = sparkMaterial; a.bolts = 0; a.reach = 0.32f; a.coreRadius = 0.05f; a.width = 0.004f; a.fuzzRate = 600f;   // sparks only a.emitting = false;
                spinArcs[k++] = a;
            }
        }
        if (spinArcs != null) foreach (var a in spinArcs) a.emitting = IsSpinning && spinSpeed > spinMaxSpeed * 0.4f;

        // body sway (after the animator): hips shift sideways and the torso yaws with it
        if ((tauntRest > 0f || IsSpinning) && CurrentWeapon == 1)
        {
            float s = Sway(); var hips = anim.GetBoneTransform(HumanBodyBones.Hips); var spine = anim.GetBoneTransform(HumanBodyBones.Spine);
            if (hips) hips.position += transform.right * s * (IsSpinning ? 0.07f : 0.03f);
            if (spine) spine.rotation = Quaternion.AngleAxis(s * (IsSpinning ? 16f : 5f), transform.up) * Quaternion.AngleAxis(-s * (IsSpinning ? 5f : 3f), transform.forward) * spine.rotation;
        }
        if (tauntRest > 0f && staffMesh && !IsSpinning)
        {
            // staff across the shoulders behind the head; arms hold a frozen grip pose (captured once from the IK solve)
            if (CharacterForm.IsSamurai)
            {   // naginata held straight up at his right side, gripped a third of the way up the shaft
                var upAxis = (Vector3.up * 0.97f + transform.forward * 0.12f).normalized;
                var ab0 = staffMesh.TransformPoint(staffB) - staffMesh.TransformPoint(staffA);
                staff.rotation = Quaternion.FromToRotation(ab0, upAxis) * staff.rotation;
                staff.position += Fist() - Vector3.Lerp(staffMesh.TransformPoint(staffA), staffMesh.TransformPoint(staffB), 0.33f);
                return;
            }
            HoldArms();
            // the staff sits in the two fists: axis = left palm -> right palm, centre between them (no arm can cross it)
            Vector3 Palm(HumanBodyBones h, HumanBodyBones f) { var a = anim.GetBoneTransform(h); var b = anim.GetBoneTransform(f); return a && b ? a.position + (b.position - a.position) * 0.75f : NeckRest(); }
            var pr = Palm(HumanBodyBones.RightHand, HumanBodyBones.RightMiddleProximal); var pl = Palm(HumanBodyBones.LeftHand, HumanBodyBones.LeftMiddleProximal);
            var axis = armsCaptured && (pr - pl).sqrMagnitude > 0.04f ? (pr - pl).normalized : RestAxis();
            var centre = armsCaptured ? (pr + pl) * 0.5f : NeckRest();
            var restAxisInRoot = staff.InverseTransformDirection(staffMesh.TransformDirection(staffAxisLocal));
            staff.rotation = Quaternion.FromToRotation(restAxisInRoot, axis);
            staff.position += centre - staffMesh.TransformPoint(staffCenterLocal);
            return;
        }
        if (CurrentWeapon == 2) return;   // dual: staff is parented to the left hand bone like the sword is to the right
        if (!IsSpinning || !staffMesh) return;
        spinAngle += spinSpeed * Time.deltaTime;
        // Absolute pose relative to the body (not the bobbing hand): no roll drift, no jitter
        var axisInRoot = staff.InverseTransformDirection(staffMesh.TransformDirection(staffAxisLocal));
        // spin plane swings to whichever side the twirl is on (figure-8 sway)
        var plane = Quaternion.AngleAxis(Sway() * 35f, transform.up);
        staff.rotation = Quaternion.AngleAxis(spinAngle, plane * transform.forward) * Quaternion.FromToRotation(axisInRoot, transform.up);
        // pivot in the fist (post-IK palm), so the shaft runs through the grip instead of the forearm
        var hb = anim.GetBoneTransform(HumanBodyBones.RightHand); var fb = anim.GetBoneTransform(HumanBodyBones.RightMiddleProximal);
        var grip = hb && fb ? hb.position + (fb.position - hb.position) * 0.85f : SpinCenter();
        staff.position += grip - staffMesh.TransformPoint(staffCenterLocal);
        foreach (var t in spinTrails) t.emitting = !Taunting && !idleSpin && spinSpeed > spinMaxSpeed * 0.3f;   // idle twirl: sparks only, no ribbons
    }

    // One-handed staff carry in the left hand: low diagonal, top end forward-down, swinging with the arm
    [Tooltip("Dual mode: socket on the left hand that holds the staff. Rotate it in the Scene view during Play to tune the carry angle.")]
    public Transform staffSocket;

    // Staff sits in the left fist via a socket that follows the wrist; its long end points along the socket's forward axis.
    void DualCarry()
    {
        var hand = anim.GetBoneTransform(HumanBodyBones.LeftHand); if (!hand || !staffMesh) return;
        if (!staffSocket)
        {
            // Carry angle is body-relative (a wrist-relative angle captured mid-pose swung the staff behind the back).
            // Rotate this object in the Scene view during Play to tune it; its forward = direction of the staff's long end.
            staffSocket = new GameObject("StaffSocket (carry angle)").transform; staffSocket.SetParent(transform, false);
            staffSocket.localRotation = Quaternion.LookRotation(new Vector3(-0.3f, -0.75f, 0.55f).normalized, Vector3.left);
        }
        var longDirInRoot = staff.InverseTransformDirection(staffMesh.TransformDirection(staffA - staffB)).normalized;   // grip end -> long end
        staff.rotation = staffSocket.rotation * Quaternion.Inverse(Quaternion.FromToRotation(Vector3.forward, longDirInRoot));
        var grip = Vector3.Lerp(staffB, staffA, dualGripAlong);
        staff.position += hand.position - staffMesh.TransformPoint(grip);   // grip point sits in the left fist
    }

    // Left hand rests beside the hip when standing (arm out of the two-handed sword pose)
    Vector3 HipCarryPoint() => transform.position + transform.up * 0.95f - transform.right * 0.3f + transform.forward * 0.1f;

    Vector3 SpinCenter() => transform.position + transform.up * 1.25f + transform.forward * 0.55f + transform.right * (0.05f + (tauntSpin || Taunting ? Sway() * 0.32f : 0f));

    readonly List<TrailRenderer> spinTrails = new List<TrailRenderer>();
    // Short trails at both staff ends read as motion blur on a fast twirl
    void AddSpinTrails(Vector3 endA, Vector3 endB)
    {
        var mat = new Material(Shader.Find("Sprites/Default"));
        foreach (var p in new[] { endA, endB })
        {
            var go = new GameObject("SpinTrail"); go.transform.SetParent(staffMesh, false); go.transform.localPosition = p;
            var tr = go.AddComponent<TrailRenderer>();
            tr.time = 0.12f; tr.minVertexDistance = 0.02f; tr.widthMultiplier = 0.07f;
            tr.widthCurve = AnimationCurve.Linear(0, 1, 1, 0); tr.material = mat; tr.emitting = false;
            tr.colorGradient = new Gradient { colorKeys = new[] { new GradientColorKey(new Color(1f, 0.85f, 0.55f), 0), new GradientColorKey(new Color(1f, 0.6f, 0.2f), 1) },
                                              alphaKeys = new[] { new GradientAlphaKey(0.55f, 0), new GradientAlphaKey(0f, 1) } };
            spinTrails.Add(tr);
        }
    }
    RuntimeAnimatorController baseController;
    Transform swordRoot, swordMesh, staffMesh; Vector3 swordA, swordB, staffA, staffB; float swordHandSpacing;

    // Puts the staff in the right hand along the same line the (flipped) sword uses, centred below the hand
    void SetupStaff()
    {
        var mf = staff ? staff.GetComponentInChildren<MeshFilter>(true) : null;
        if (!mf || !swordMesh || !swordRoot) return;
        var hand = swordRoot.parent;
        var a = swordMesh.TransformPoint(swordA); var dir = (swordMesh.TransformPoint(swordB) - a).normalized;
        var grip = a + dir * Vector3.Dot(hand.position - a, dir);

        var b = mf.sharedMesh.bounds; var e = b.extents;
        Vector3 axis = e.x > e.y && e.x > e.z ? Vector3.right : (e.y > e.z ? Vector3.up : Vector3.forward);
        float ext = Vector3.Dot(e, axis);
        staff.SetParent(hand, true);
        staff.rotation = Quaternion.FromToRotation(mf.transform.TransformDirection(axis), dir) * staff.rotation;
        staff.position += (grip - dir * staffCenterOffset) - mf.transform.TransformPoint(b.center);

        Vector3 p1 = b.center + axis * ext, p2 = b.center - axis * ext;
        bool p1Up = Vector3.Dot(mf.transform.TransformPoint(p1) - mf.transform.TransformPoint(b.center), dir) > 0f;
        staffB = p1Up ? p1 : p2; staffA = p1Up ? p2 : p1;   // whole length is the hitbox: both ends strike
        staffMesh = mf.transform;
        staffAxisLocal = axis; staffCenterLocal = b.center;
        staffRestPos = staff.localPosition; staffRestRot = staff.localRotation;
        AddSpinTrails(staffA, staffB);
        // morning star look: hide the staff mesh, build a spiked mace whose haft runs through the hand (pommel just below the grip, head up)
        if (useMorningStar)
        {
            var up = (mf.transform.TransformPoint(staffB) - mf.transform.TransformPoint(staffA)).normalized;
            var ms = MorningStar.Build(grip - up * 0.22f, up, 1.05f); ms.SetParent(mf.transform, true);
            var g = ms.gameObject.AddComponent<MorningStarGrip>(); g.knight = this; g.anim = anim; g.axisLocal = mf.transform.InverseTransformDirection(up);
            foreach (var r in staff.GetComponentsInChildren<MeshRenderer>(true)) if (!r.name.StartsWith("MS ")) r.enabled = false;
            staffA = mf.transform.InverseTransformPoint(grip - up * 0.22f); staffB = mf.transform.InverseTransformPoint(grip + up * 0.83f);   // hitbox = the mace
        }
        if (!GetComponent<KnightFillLight>()) gameObject.AddComponent<KnightFillLight>(); if (!GetComponent<KnightCape>()) gameObject.AddComponent<KnightCape>();
    }
    [Tooltip("Show the staff weapon as a spiked morning star.")] public bool useMorningStar = true;

    void Equip(int w)
    {
        if (Time.timeSinceLevelLoad > 0.5f && (sfx || (sfx = GetComponent<KnightSfx>()))) sfx.Unsheathe();
        if (w >= 1 && !staffMesh) return;
        if (swordHandSpacing <= 0f) swordHandSpacing = leftHandGripOffset;
        CurrentWeapon = w;
        // Staff swaps its own attack clips in via an Animator Override Controller
        if (!baseController) baseController = anim.runtimeAnimatorController;
        var want = w == 1 && staffController && !useMorningStar ? staffController :   /* morning star: one-handed, uses the sword moves */ w == 2 && dualController ? dualController : baseController;
        if (anim.runtimeAnimatorController != want) anim.runtimeAnimatorController = want;
        // 0 = sword, 1 = staff (two-handed), 2 = dual: sword in the right hand, staff carried one-handed in the left
        if (swordRoot) swordRoot.gameObject.SetActive(w != 1);
        if (staff)
        {
            staff.gameObject.SetActive(w != 0);
            // Same hand-relative pose as the working two-handed grip; dual mode puts it on the mirrored left hand bone
            var leftHand = anim.GetBoneTransform(HumanBodyBones.LeftHand);
            var rightHand = swordRoot ? swordRoot.parent : null;
            var holder = w == 2 && leftHand ? leftHand : rightHand;
            if (holder) { staff.SetParent(holder, false); staff.localPosition = staffRestPos; staff.localRotation = staffRestRot; }
        }
        bool swordHits = w != 1;
        sword = swordHits ? swordMesh : staffMesh;
        bladeA = swordHits ? swordA : staffA; bladeB = swordHits ? swordB : staffB;
        leftHandGripOffset = w == 1 && !useMorningStar ? staffHandSpacing : swordHandSpacing;
        bladeRadius = swordHits ? 0.12f : 0.09f;
    }

    // Rotate the sword 180Ã‚Â° about the point where the hand grips it, around the blade's flat normal,
    // so the blade points out of the thumb side while the crossguard keeps its orientation.
    void FlipGrip()
    {
        var mf = sword ? sword.GetComponentInChildren<MeshFilter>() : null;
        if (!mf || !sword.parent) return;
        var b = mf.sharedMesh.bounds; var e = b.extents;
        var axes = new[] { Vector3.right, Vector3.up, Vector3.forward };
        System.Array.Sort(axes, (p, q) => Vector3.Dot(e, q).CompareTo(Vector3.Dot(e, p))); // longest first
        var bladeDir = mf.transform.TransformDirection(axes[0]).normalized;
        var guardDir = mf.transform.TransformDirection(axes[1]).normalized;
        var center = mf.transform.TransformPoint(b.center);
        var hand = sword.parent.position;
        var grip = center + bladeDir * Vector3.Dot(hand - center, bladeDir); // point on blade line nearest the hand
        sword.RotateAround(grip, Vector3.Cross(bladeDir, guardDir), 180f);
    }

    // Blade = longest axis of the sword mesh; tip is the end farthest from the hand
    void SetupBlade()
    {
        var mf = sword ? sword.GetComponentInChildren<MeshFilter>() : null;
        if (!mf) return;
        var b = mf.sharedMesh.bounds; var e = b.extents;
        Vector3 axis = e.x > e.y && e.x > e.z ? Vector3.right : (e.y > e.z ? Vector3.up : Vector3.forward);
        float ext = Vector3.Dot(e, axis);
        Vector3 p1 = b.center + axis * ext, p2 = b.center - axis * ext;
        var hand = sword.parent;
        var w1 = mf.transform.TransformPoint(p1); var w2 = mf.transform.TransformPoint(p2);
        bool p1Tip = (w1 - hand.position).sqrMagnitude > (w2 - hand.position).sqrMagnitude;
        bladeB = p1Tip ? p1 : p2;                     // tip (mesh space)
        bladeA = b.center + (bladeB - b.center) * -0.4f; // just above the guard
        bladeLen = ext * 2f; bladeReady = true;
        sword = mf.transform;
    }

    void Update()
    {
        if (IsDead) { ApplyGravityOnly(); return; }
        if (input.LockPressed) ToggleLock();
        if (input.WeaponPressed >= 0) pendingWeapon = input.WeaponPressed;   // buffered: a D-pad press mid-attack switches as soon as the swing ends
        if (pendingWeapon >= 0 && current == null) { if (pendingWeapon != CurrentWeapon) Equip(pendingWeapon); pendingWeapon = -1; }
        if (cam && cam.LockTarget && (cam.LockTarget.GetComponentInParent<IDamageable>()?.IsDead ?? true)) cam.LockTarget = null;

        if (input.LightPressed) bufferedLight = Time.time;
        if (input.HeavyPressed) bufferedHeavy = Time.time;

        if (current != null) UpdateAttack();
        else if (!inHitReaction && !dodging)
        {
            bool wasBlocking = IsBlocking; IsBlocking = input.Block;
            if (IsBlocking && !wasBlocking) blockStart = Time.time;                      // parry window opens on the press
            if (input.StancePressed && CharacterForm.IsSamurai) { Stance = 1 - Stance; stanceFlash = 1f; if (sfx || (sfx = GetComponent<KnightSfx>())) sfx.Unsheathe(); if (cam) cam.Shake(0.15f); }
            if (CharacterForm.IsSamurai && CurrentWeapon == 2 && staffMesh) Equip(1);   // samurai has no dual carry: naginata stance
            if (staffMove) { anim.SetFloat("Speed", 0f, 0.1f, Time.deltaTime); Fall(); return; }
            if (input.SwirlPressed && current == null && !dodging && !inHitReaction) { IsBlocking = false; StartCoroutine(SwirlStrike()); return; }
            if (CurrentWeapon == 1 && staffMesh && (input.StaffPushPressed || input.LeapBlowPressed))
            {
                if (Taunting || tauntRest > 0f) { if (stanceCo != null) StopCoroutine(stanceCo); IsSpinning = false; spinSpeed = 0f; EndTaunt(); }
                StartCoroutine(input.StaffPushPressed ? StaffPush() : LeapBlow()); return;
            }
            if (Taunting)
            {
                if (input.LightPressed || input.HeavyPressed || input.DodgePressed || IsBlocking) { if (stanceCo != null) StopCoroutine(stanceCo); IsSpinning = false; spinSpeed = 0f; EndTaunt(); }
                else if (input.Move.sqrMagnitude > 0.05f)
                {   // walk off with the staff still slung on the shoulders
                    if (stanceCo != null) StopCoroutine(stanceCo);
                    IsSpinning = false; spinSpeed = 0f; Taunting = false; tauntSpin = false; idleSpin = false; locoHold = 0f; idleSince = Time.time;
                    nextCarrySpin = Time.time + Random.Range(2.5f, 4f);
                }
                else { anim.SetFloat("Speed", 0f, 0.1f, Time.deltaTime); Fall(); return; }
            }
            // staff only: carried across the shoulders while walking too
            if (!Taunting && CurrentWeapon == 1 && staffMesh && !IsBlocking && !useMorningStar)   // a mace is carried like the sword, never across the shoulders
            {
                tauntRest = Mathf.MoveTowards(tauntRest, 1f, Time.deltaTime * 3f);
                if (nextCarrySpin <= 0f) nextCarrySpin = Time.time + Random.Range(2.5f, 4f);
                if (!idleSpin && tauntRest >= 1f && Time.time > nextCarrySpin) carryCo = StartCoroutine(CarrySpin());
            }
            // staff only: standing still for a moment drops into the laid-back shoulder rest
            if (CurrentWeapon == 1 && staffMesh && !useMorningStar && input.Move.sqrMagnitude < 0.01f && velocity.magnitude < 0.2f && !IsBlocking)
            { if (Time.time - idleSince > 0.8f) { stanceCo = StartCoroutine(RestLoop()); return; } }
            else idleSince = Time.time;
            if (input.DodgePressed && Time.time >= dodgeReady) { StartCoroutine(Dodge()); return; }
            if (input.KickPressed) { StartAttack(NextKick()); return; }
            if (input.BackJumpPressed && cc.isGrounded) { StartCoroutine(BackJump()); return; }
            if (Buffered(ref bufferedHeavy)) { StartAttack(heavy); return; }
            if (input.SpecialPressed) { StartAttack(special); return; }
            if (input.SlamPressed) { StartAttack(sprintAttack); return; }   // overhead slam on its own key
            if (input.SpinHeld) { StartAttack(spinAttack); return; }        // R: spin attack
            if (input.AutoComboPressed) { autoCombo = true; comboIndex = 0; StartAttack(lightCombo[0]); return; }
            if (input.JumpSlamPressed && cc.isGrounded) { StartJumpSlam(); return; }
            if (input.DirectAttack >= 0) { comboIndex = -1; StartAttack(lightCombo[input.DirectAttack]); return; }
            if (Buffered(ref bufferedLight))
            {
                if (input.Sprint && velocity.magnitude > runSpeed * 0.9f) StartAttack(sprintAttack);
                else { comboIndex = 0; StartAttack(lightCombo[0]); }
                return;
            }
            Locomotion();
        }
        anim.SetBool("Block", IsBlocking && current == null && !dodging);

        // Sword guard on the upper body only while moving/idle; full-body clips own attacks, block, hits, death
        bool guard = current == null && !inHitReaction && !IsDead && !IsBlocking && CurrentWeapon != 2 && !Taunting && tauntRest <= 0f;   // dual mode: arms swing free with the swagger
        if (anim.layerCount > 1)
            anim.SetLayerWeight(1, Mathf.MoveTowards(anim.GetLayerWeight(1), guard ? 1f : 0f, Time.deltaTime * 6f));
        // Dual mode: left arm swings naturally with the walk (layer 2); when standing it rests by the hip via IK
        if (anim.layerCount > 2)
        {
            float moving = Mathf.InverseLerp(0.2f, walkSpeed, new Vector3(velocity.x, 0, velocity.z).magnitude);
            float wantArm = CurrentWeapon == 2 && current == null && !inHitReaction && !IsDead ? moving : 0f;
            anim.SetLayerWeight(2, Mathf.MoveTowards(anim.GetLayerWeight(2), wantArm, Time.deltaTime * 4f));
        }
    }

    [Header("Left hand on grip")]
    [Tooltip("Distance from the right hand down the grip to where the left hand sits.")]
    public float leftHandGripOffset = 0.11f;

    // Keep both hands on the hilt while the guard layer is active (runs in the UpperBody layer's IK pass)
    void OnAnimatorIK(int layerIndex)
    {
        if (staffMove && staffMesh)   // two-handed grip on the naginata for thrust / leap blow
        {
            anim.SetIKPositionWeight(AvatarIKGoal.LeftHand, 1f); anim.SetIKPosition(AvatarIKGoal.LeftHand, Fist() - moveAxis * 0.45f);
            anim.SetIKPositionWeight(AvatarIKGoal.RightHand, 0f); return;
        }
        if (CurrentWeapon == 2 && !IsSpinning)
        {
            // Standing: left hand holds the staff beside the hip; walking: the arm-swing layer takes over
            float w2 = current == null && anim.layerCount > 2 ? 1f - anim.GetLayerWeight(2) : 0f;
            anim.SetIKPositionWeight(AvatarIKGoal.LeftHand, w2);
            anim.SetIKPosition(AvatarIKGoal.LeftHand, HipCarryPoint());
            anim.SetIKPositionWeight(AvatarIKGoal.RightHand, 0f);
            return;
        }
        float w = anim.layerCount > 1 ? anim.GetLayerWeight(1) : 0f;
        if (tauntRest > 0f && !IsSpinning)
        {
            if (CharacterForm.IsSamurai)
            {   // naginata stance: right hand by the hip holding it upright, left arm free
                anim.SetIKPositionWeight(AvatarIKGoal.LeftHand, 0f); anim.SetIKRotationWeight(AvatarIKGoal.LeftHand, 0f);
                anim.SetIKPositionWeight(AvatarIKGoal.RightHand, tauntRest); anim.SetIKRotationWeight(AvatarIKGoal.RightHand, 0f);
                anim.SetIKPosition(AvatarIKGoal.RightHand, transform.position + transform.up * 1.0f + transform.right * 0.3f + transform.forward * 0.14f);
                return;
            }
            // IK only until the grip pose is captured; after that the arms are frozen in LateUpdate (no animation on them)
            float rw = armsCaptured ? 0f : tauntRest;
            foreach (var (goal, hint, side) in new[] { (AvatarIKGoal.RightHand, AvatarIKHint.RightElbow, 1f), (AvatarIKGoal.LeftHand, AvatarIKHint.LeftElbow, -1f) })
            {
                anim.SetIKRotationWeight(goal, 0f);
                anim.SetIKPositionWeight(goal, rw);
                anim.SetIKPosition(goal, NeckRest() + RestAxis() * (0.46f * side) - transform.forward * 0.05f);
                anim.SetIKHintPositionWeight(hint, rw);
                anim.SetIKHintPosition(hint, NeckRest() + transform.right * (0.5f * side) - transform.up * 0.15f + transform.forward * 0.12f);
            }
            return;
        }
        if (IsSpinning)
        {
            // Right hand out in front of the chest drives the twirl; left hand lets go
            var chest = anim.GetBoneTransform(HumanBodyBones.Chest) ?? anim.GetBoneTransform(HumanBodyBones.Spine);
            anim.SetIKPositionWeight(AvatarIKGoal.LeftHand, 0f);
            anim.SetIKPositionWeight(AvatarIKGoal.RightHand, 1f);
            anim.SetIKPosition(AvatarIKGoal.RightHand, SpinCenter());   // hand sits on the spin centre
            return;
        }
        anim.SetIKPositionWeight(AvatarIKGoal.RightHand, 0f);
        if (!bladeReady || w <= 0.01f)
        {
            anim.SetIKPositionWeight(AvatarIKGoal.LeftHand, 0f); return;
        }
        var right = anim.GetBoneTransform(HumanBodyBones.RightHand);
        var tip = sword.TransformPoint(bladeB);
        var mid = sword.TransformPoint(bladeA);
        var dir = (tip - mid).normalized;
        var grip = mid + dir * Vector3.Dot(right.position - mid, dir); // point on blade line beside the right hand
        anim.SetIKPositionWeight(AvatarIKGoal.LeftHand, w);
        anim.SetIKPosition(AvatarIKGoal.LeftHand, grip - dir * leftHandGripOffset);
    }

    bool Buffered(ref float t) { bool ok = t >= 0f && Time.time - t <= inputBuffer; if (ok) t = -1f; return ok; }

    Vector3 CameraRelative(Vector2 m)
    {
        float yaw = cam ? cam.Yaw : 0f;
        var rot = Quaternion.Euler(0f, yaw, 0f);
        return rot * new Vector3(m.x, 0f, m.y);
    }

    [Tooltip("How quickly the body turns toward its heading (higher = snappier). ~8 feels like a modern action game.")]
    public float turnSharpness = 8f;
    public float backpedalSpeed = 1.6f;
    [Tooltip("Speed-up for sidestep (A/D) and backpedal (S), incl. their step animation.")] public float sideBackBoost = 1.4f;
    float locoHold, peakSpeed; bool wasMoving;
    void Hold(string state, float seconds)
    {
        if (!anim.HasState(0, Animator.StringToHash(state))) return;              // controller without the extra clips: skip
        anim.CrossFadeInFixedTime(state, 0.15f, 0); locoHold = Time.time + seconds;
    }

    // Smooth, frame-rate independent turn toward a heading (replaces the old 720 deg/s snap)
    void TurnToward(Vector3 dir, float sharpness)
    {
        dir.y = 0f; if (dir.sqrMagnitude < 0.0001f) return;
        transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(dir), 1f - Mathf.Exp(-sharpness * Time.deltaTime));
    }

    void Locomotion()
    {
        var wish = CameraRelative(input.Move);
        bool locked = cam && cam.LockTarget;
        var mv = input.Move;
        // Modern third-person scheme: W/Up runs where the camera looks (diagonals steer), S/Down backpedals and
        // A/D (Left/Right) sidestep while still facing forward; Shift sprints in any forward direction.
        bool forward = mv.y > 0.15f;
        bool strafing = !locked && !forward && mv.sqrMagnitude > 0.01f;
        float speed = locked ? strafeSpeed
                    : forward ? (input.Sprint ? sprintSpeed : (mv.magnitude > 0.6f ? runSpeed : walkSpeed))
                    : (mv.y < -0.15f ? backpedalSpeed : strafeSpeed) * sideBackBoost;
        if (IsBlocking) speed = walkSpeed * 0.7f;
        if (InPond()) { speed *= 0.72f; Haptics.Wade(Mathf.Clamp01(new Vector3(velocity.x, 0f, velocity.z).magnitude / sprintSpeed + 0.15f)); }   // water drag: slower, felt through the pad
        velocity = Vector3.MoveTowards(velocity, wish * speed, acceleration * Time.deltaTime * Mathf.Max(1f, speed));

        anim.speed = 1f;
        if (IsBlocking)
        {
            // Animator's Block bool owns the pose; just move slowly
        }
        else if (locked)
        {
            var to = cam.LockTarget.position - transform.position; to.y = 0f;
            TurnToward(to, turnSharpness * 1.5f);
            var local = transform.InverseTransformDirection(velocity) / strafeSpeed;
            anim.SetFloat(MoveXId, local.x, 0.1f, Time.deltaTime); anim.SetFloat(MoveYId, local.z, 0.1f, Time.deltaTime);
            CrossTo("Strafe");
        }
        else if (strafing)
        {
            // backpedal / sidestep: keep facing the camera's forward, play the directional strafe blend
            TurnToward(CameraRelative(Vector2.up), turnSharpness);
            anim.speed = sideBackBoost;                                    // quicker steps to match the faster sidestep/backpedal
            var local = transform.InverseTransformDirection(velocity) / (strafeSpeed * sideBackBoost);
            anim.SetFloat(MoveXId, local.x, 0.12f, Time.deltaTime); anim.SetFloat(MoveYId, local.z, 0.12f, Time.deltaTime);
            CrossTo("Strafe");
        }
        else
        {
            // always face where the camera / mouse looks; forward diagonals lean up to 35 deg into the run
            var camFwd = CameraRelative(Vector2.up);
            float lean = mv.sqrMagnitude > 0.01f ? Mathf.Clamp(Mathf.Atan2(mv.x, Mathf.Max(mv.y, 0.01f)) * Mathf.Rad2Deg, -35f, 35f) : 0f;
            float s = velocity.magnitude;
            bool hasInput = mv.sqrMagnitude > 0.01f, holding = Time.time < locoHold;
            // start / stop / turn-in-place clips (if the controller has them) instead of snapping between idle and walk
            if (!holding)
            {
                if (hasInput && forward && !wasMoving && s < 0.6f) Hold("WalkStart", 0.42f);
                else if (!hasInput && wasMoving && peakSpeed > walkSpeed * 0.8f) Hold("WalkStop", 0.75f);
                else if (!hasInput && s < 0.1f)
                {
                    float dAng = Vector3.SignedAngle(Vector3.ProjectOnPlane(transform.forward, Vector3.up), camFwd, Vector3.up);
                    if (Mathf.Abs(dAng) > 55f) Hold(dAng < 0f ? "TurnLeft" : "TurnRight", 0.6f);
                }
                holding = Time.time < locoHold;
            }
            wasMoving = hasInput && s > 0.3f; peakSpeed = wasMoving ? Mathf.Max(peakSpeed, s) : (hasInput ? peakSpeed : 0f);
            if (!wasMoving && !hasInput && !holding) peakSpeed = 0f;
            TurnToward(Quaternion.Euler(0f, lean, 0f) * camFwd, holding && !hasInput ? turnSharpness * 0.5f : turnSharpness);
            float blend = s <= walkSpeed ? 0.5f * s / walkSpeed : 0.5f + 0.5f * Mathf.InverseLerp(walkSpeed, runSpeed, s);
            anim.SetFloat(SpeedId, blend, 0.1f, Time.deltaTime);
            // Pace the animation to the actual ground speed so the stride matches the movement
            float clipPace = blend <= 0.5f ? walkAnimSpeed * (blend * 2f) : Mathf.Lerp(walkAnimSpeed, runAnimSpeed, (blend - 0.5f) * 2f);
            if (s > runSpeed) clipPace = runAnimSpeed;
            anim.speed = s > 0.2f && clipPace > 0.1f && !holding ? Mathf.Clamp(s / clipPace, 0.8f, 1.9f) : 1f;
            if (!holding) CrossTo("Locomotion");
        }
        vertical = cc.isGrounded ? -2f : vertical + gravity * Time.deltaTime;
        cc.Move((velocity + Vector3.up * vertical) * Time.deltaTime);
    }

    void CrossTo(string state)
    {
        var info = anim.GetCurrentAnimatorStateInfo(0);
        if (!info.IsName(state) && !anim.IsInTransition(0)) anim.CrossFadeInFixedTime(state, 0.2f);
    }

    // samurai cut impact: bright spark spray at the contact point, short-lived (AAA hit read)
    static readonly System.Collections.Generic.Dictionary<string, GameObject> fxCache = new();
    void SpawnFx(string res, Vector3 at, Quaternion rot, float life)
    {
        if (!fxCache.TryGetValue(res, out var pf)) fxCache[res] = pf = Resources.Load<GameObject>(res);
        if (pf) Destroy(Instantiate(pf, at, rot), life);
    }
    // ---- impact shockwave (every landed hit): distortion ring at the contact, lens pulse, camera knocked back ----
    UnityEngine.Rendering.Volume impactVol; float impactPulse;
    void ImpactShock(Vector3 at)
    {
        if (spinDistortionMaterial)
        {
            var ps = new GameObject("Impact Shockwave").AddComponent<ParticleSystem>(); ps.Stop(); ps.transform.position = at;
            var m = ps.main; m.loop = false; m.startLifetime = 0.28f; m.startSpeed = 0f; m.startSize = 3.5f; m.simulationSpace = ParticleSystemSimulationSpace.World;
            var e = ps.emission; e.rateOverTime = 0f;
            var sz = ps.sizeOverLifetime; sz.enabled = true; sz.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.EaseInOut(0f, 0.1f, 1f, 1f));
            var col = ps.colorOverLifetime; col.enabled = true; var g = new Gradient();
            g.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) }, new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(0f, 1f) }); col.color = g;
            var r = ps.GetComponent<ParticleSystemRenderer>(); r.sharedMaterial = spinDistortionMaterial; r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            ps.Emit(1); Destroy(ps.gameObject, 0.6f);
        }
        if (!impactVol)
        {
            var p = ScriptableObject.CreateInstance<UnityEngine.Rendering.VolumeProfile>();
            p.Add<UnityEngine.Rendering.HighDefinition.LensDistortion>(true).intensity.Override(-0.16f);
            p.Add<UnityEngine.Rendering.HighDefinition.ChromaticAberration>(true).intensity.Override(0.45f);
            var mb = p.Add<UnityEngine.Rendering.HighDefinition.MotionBlur>(true); mb.intensity.Override(1.5f);
            impactVol = new GameObject("Impact Lens Pulse").AddComponent<UnityEngine.Rendering.Volume>(); impactVol.isGlobal = true; impactVol.priority = 60; impactVol.sharedProfile = p; impactVol.weight = 0f;
        }
        impactPulse = 1f;
        if (cam) { var away = cam.transform.position - at; away.y = 0f; cam.Kick(away.normalized * 0.35f); }
    }

    // dash mirage: a slow, wide heat-haze ripple left where he dashed from
    void Mirage(Vector3 at)
    {
        if (!spinDistortionMaterial) return;
        var ps = new GameObject("Dash Mirage").AddComponent<ParticleSystem>(); ps.Stop(); ps.transform.position = at;
        var m = ps.main; m.loop = false; m.startLifetime = 0.35f; m.startSpeed = 0f; m.startSize = 1.5f; m.simulationSpace = ParticleSystemSimulationSpace.World;
        var e = ps.emission; e.rateOverTime = 0f;
        var sz = ps.sizeOverLifetime; sz.enabled = true; sz.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.EaseInOut(0f, 0.3f, 1f, 1.2f));
        var col = ps.colorOverLifetime; col.enabled = true; var g = new Gradient();
        g.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) }, new[] { new GradientAlphaKey(0.35f, 0f), new GradientAlphaKey(0f, 1f) }); col.color = g;   // very subtle
        var r = ps.GetComponent<ParticleSystemRenderer>(); r.sharedMaterial = spinDistortionMaterial; r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        ps.Emit(1); Destroy(ps.gameObject, 1f);
    }

    void HitSparks(Vector3 at)
    {
        if (attackTarget) SplashFX.Burst(attackTarget.position, 1.1f);   // hit in the water: spray off him
        FireSwordAssets.Zap(at, current != null && (current.state == heavy.state || current.state == special.state || current.state == "Light3"));   // lightning crackle on every clash/hit
        ImpactShock(at);

        if (!sparkMaterial) return;
        var ps = new GameObject("Cut Sparks").AddComponent<ParticleSystem>(); ps.Stop(); ps.transform.position = at;
        var m = ps.main; m.loop = false; m.startLifetime = new ParticleSystem.MinMaxCurve(0.12f, 0.35f); m.startSpeed = new ParticleSystem.MinMaxCurve(3f, 9f);
        m.startSize = new ParticleSystem.MinMaxCurve(0.006f, 0.018f); m.gravityModifier = 1.2f; m.simulationSpace = ParticleSystemSimulationSpace.World;
        var e = ps.emission; e.rateOverTime = 0f; var sh = ps.shape; sh.shapeType = ParticleSystemShapeType.Sphere; sh.radius = 0.05f;
        var r = ps.GetComponent<ParticleSystemRenderer>(); r.sharedMaterial = sparkMaterial; r.renderMode = ParticleSystemRenderMode.Stretch; r.velocityScale = 0.02f; r.lengthScale = 1f;
        ps.Emit(40); Destroy(ps.gameObject, 1f);
        { bool bigH = current != null && (current.state == heavy.state || current.state == special.state || current.state == "Light3"); Haptics.Pulse(bigH ? 0.95f : 0.55f, bigH ? 1f : 0.75f, bigH ? 0.2f : 0.11f); Haptics.Flash(new Color(1f, 0.85f, 0.5f), 0.2f); }   // blade bites
        if (cam) { cam.Shake(0.3f); cam.ImpactPunch(current != null && (current.state == heavy.state || current.state == "Light3") ? 1f : 0.6f); }
        if (sfx || (sfx = GetComponent<KnightSfx>())) sfx.Clash();   // steel-on-steel
    }
    // ---- parry + stances ----
    public float parryWindow = 0.22f; float blockStart = -10f, parryFlash, stanceFlash;
    public int Stance { get; private set; }   // 0 Water (fast), 1 Stone (heavy)
    void OnGUI()
    {
        if (!CharacterForm.IsSamurai) return;
        if (Event.current.type == EventType.Repaint) { parryFlash = Mathf.MoveTowards(parryFlash, 0f, Time.unscaledDeltaTime * 2f); stanceFlash = Mathf.MoveTowards(stanceFlash, 0f, Time.unscaledDeltaTime * 0.8f); }
        var st = new GUIStyle(GUI.skin.label) { fontSize = 22, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter };
        if (parryFlash > 0f) { GUI.color = new Color(1f, 0.85f, 0.4f, parryFlash); GUI.Label(new Rect(0, Screen.height * 0.3f, Screen.width, 40), "PARRY", st); }
        if (Event.current.type == EventType.Repaint) impactFlash = Mathf.MoveTowards(impactFlash, 0f, Time.unscaledDeltaTime * 7f);
        if (impactFlash > 0f) { GUI.color = new Color(1f, 0.92f, 0.75f, impactFlash * 0.22f); GUI.DrawTexture(new Rect(0, 0, Screen.width, Screen.height), Texture2D.whiteTexture); }
        GUI.color = new Color(0.95f, 0.9f, 0.8f, 0.55f + 0.45f * stanceFlash);

        GUI.color = Color.white;
    }
    IEnumerator CutStep() { for (float k = 0; k < 0.08f; k += Time.deltaTime) { if (attackTarget && Vector3.Distance(transform.position, attackTarget.position) < 2.6f) yield break; cc.Move(transform.forward * 9f * Time.deltaTime); yield return null; } }   // short step into every cut
    float impactFlash;
    IEnumerator Lunge(Transform t)
    {
        for (float k = 0; k < 0.11f; k += Time.deltaTime)
        {
            var to = t.position - transform.position; to.y = 0f; float d = to.magnitude; if (d < 2.4f) break;
            cc.Move(to.normalized * Mathf.Min(d - 2.4f, 38f * Time.deltaTime) + Vector3.down * 2f * Time.deltaTime);
            yield return null;
        }
    }
    void Afterimage()
    {
        var form = GetComponent<CharacterForm>(); if (!sparkArcMaterial) return;
        var body = CharacterForm.IsSamurai && form && form.SamuraiObj ? form.SamuraiObj : gameObject;   // knight leaves his own ghosts
        var root = new GameObject("Afterimage");
        foreach (var smr in body.GetComponentsInChildren<SkinnedMeshRenderer>())
        {
            if (!smr.enabled) continue;
            var m = new Mesh(); smr.BakeMesh(m, true);
            var g = new GameObject("ghost"); g.transform.SetParent(root.transform, false); g.transform.SetPositionAndRotation(smr.transform.position, smr.transform.rotation);
            g.AddComponent<MeshFilter>().sharedMesh = m; var r = g.AddComponent<MeshRenderer>(); r.sharedMaterial = sparkArcMaterial; r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            Destroy(m, 0.3f);
        }
        Destroy(root, 0.18f);
    }
    // ---- acrobatics: kick chain + back-jump ----
    int kickIdx; Attack[] kicks;
    Attack NextKick()
    {
        kicks ??= new[] { 8, 5 }.Select(i =>   /* straight, flat kicks only: side kick, back kick */   /* axe kick, charge fist, jumping side kick, uppercut, back kick */   /* axe kick, jumping side kick, back kick: the clean ones */ new Attack { state = "Kick" + i, damage = 16f + i * 2f, hitStart = 0.28f, hitEnd = 0.55f, comboOpen = 0.5f, exitAt = 0.85f, shake = 0.4f + i * 0.08f }).ToArray();
        var a = kicks[kickIdx % kicks.Length]; kickIdx++; return a;
    }
    IEnumerator BackJump()
    {
        dodging = true; var back = -transform.forward; float vy = 4.5f;
        if (anim.HasState(0, Animator.StringToHash("BackJump"))) anim.CrossFadeInFixedTime("BackJump", 0.05f, 0, 0f);   // proper backward leap clip
        if (sfx || (sfx = GetComponent<KnightSfx>())) sfx.Swing(); if (cam) cam.Kick(back * 0.3f);
        for (float t = 0; t < 0.6f; t += Time.deltaTime)
        {
            vy -= 15f * Time.deltaTime; cc.Move((back * Mathf.Lerp(12f, 3f, t / 0.6f) + Vector3.up * vy) * Time.deltaTime);   // ~4.5 m
            if (CharacterForm.IsSamurai && Mathf.Repeat(t, 0.06f) < Time.deltaTime) Afterimage();
            yield return null;
        }
        dodging = false; dodgeReady = Time.time + 0.25f;
    }
    IEnumerator DelayedKnock(DarkKnightAI dk, Vector3 dir) { yield return new WaitForSecondsRealtime(0.45f); if (dk) dk.Knockback(dir, 3f); }
    void Fall() { if (staffMove && slamAir) return; vertical = cc.isGrounded ? -2f : vertical + gravity * Time.deltaTime; cc.Move(Vector3.up * vertical * Time.deltaTime); }   // gravity on code paths that skip Locomotion
    Transform attackTarget;
    Transform NearestEnemy(float range)
    {
        Transform best = null; float bd = range;
        foreach (var mb in FindObjectsByType<MonoBehaviour>(FindObjectsSortMode.None))   // every damageable, not just colliders in reach
        {
            if (mb is not IDamageable d || d.IsDead || d is TrainingDummy || d is KnightController) continue;
            float dist = Vector3.Distance(transform.position, mb.transform.position);
            if (dist < bd) { bd = dist; best = mb.transform; }
        }
        return best;
    }

    // measured strike windows per form (Resources/AttackTimings.txt, from AttackTimingSetup)
    static Dictionary<string, Vector3> timings;
    Attack Timed(Attack a)
    {
        if (timings == null)
        {
            timings = new Dictionary<string, Vector3>(); var ta = Resources.Load<TextAsset>("AttackTimings");
            if (ta) foreach (var l in ta.text.Split('\n')) { var f = l.Trim().Split('|'); if (f.Length == 5) timings[f[0] + "|" + f[1]] = new Vector3(float.Parse(f[2], System.Globalization.CultureInfo.InvariantCulture), float.Parse(f[3], System.Globalization.CultureInfo.InvariantCulture), float.Parse(f[4], System.Globalization.CultureInfo.InvariantCulture)); }
        }
        if (!timings.TryGetValue((CharacterForm.IsSamurai ? "Samurai|" : "Knight|") + a.state, out var w)) return a;
        return new Attack { state = a.state, damage = a.damage, hitStart = w.x, hitEnd = w.y, exitAt = w.z, comboOpen = Mathf.Min(a.comboOpen, w.y + 0.05f), shake = a.shake };
    }

    void StartAttack(Attack a)
    {
        var src = a; a = Timed(a);
        current = a; struck.Clear(); IsBlocking = false;
        if (sfx || (sfx = GetComponent<KnightSfx>())) sfx.Swing();
        attackSpeed = (CurrentWeapon == 1 ? staffAttackSpeed : 1f) * (CharacterForm.IsSamurai ? (Stance == 1 ? 1.2f : 1.75f) : 1.7f);   // samurai: Water = fast flowing cuts, Stone = heavier, slower anim.speed = attackSpeed;
        // Face the lock target or the stick direction at the start of a swing
        // soft lock: the nearest living enemy within reach wins over the stick (attacks home in on him)
        attackTarget = cam && cam.LockTarget ? cam.LockTarget : NearestEnemy(8f);
        Vector3 face = attackTarget ? attackTarget.position - transform.position : CameraRelative(input.Move);
        face.y = 0f;
        if (face.sqrMagnitude > 0.01f) transform.rotation = Quaternion.LookRotation(face);
        velocity = Vector3.zero;
        StartCoroutine(CutStep());
        if (!CharacterForm.IsSamurai && attackTarget) { float kd = Vector3.Distance(transform.position, attackTarget.position); if (kd > 3f && kd < 7f) StartCoroutine(Lunge(attackTarget)); }   // knight closes in too
        if (CharacterForm.IsSamurai)
        {   // blink-lunge into reach + gold afterimage
            Afterimage();

            if (attackTarget) { float dd = Vector3.Distance(transform.position, attackTarget.position); if (dd > 3f && dd < 8f) StartCoroutine(Lunge(attackTarget)); }
        }
        anim.CrossFadeInFixedTime(a.state, CharacterForm.IsSamurai ? 0.06f : 0.1f, 0, 0f);
        if (!CharacterForm.IsSamurai && a.state == heavy.state) FireSword.Swing(this, sword, transform);   // RMB: fire blade + burning trail
        Haptics.Pulse(0.08f, a.state == heavy.state || a.state == special.state ? 0.4f : 0.22f, 0.07f);   // swing whoosh
        if (cam) cam.AttackMove(a.state.StartsWith("Kick") ? 0.3f : a.state == heavy.state || a.state == special.state ? 1f : a.state == "Light3" ? 0.8f : 0.5f);
        if (cam) cam.AttackCam(a.state.StartsWith("Kick") ? 0.15f : a.state == heavy.state || a.state == sprintAttack.state || a.state == special.state || a.state == "Light3" ? 1f : 0.55f);
    }

    void UpdateAttack()
    {
        var info = anim.GetCurrentAnimatorStateInfo(0);
        if (!info.IsName(current.state))
        {
            // Safety: if the clip already fell back to locomotion (e.g. a long jump-slam), release control
            if (!slamAir && !anim.IsInTransition(0) && info.IsName("Locomotion")) { current = null; comboIndex = -1; autoCombo = false; if (cam) cam.AttackCamEnd(); }
            return; // still blending in
        }
        float t = info.normalizedTime;
        if (attackTarget && t < current.hitStart)                                           // keep tracking him through the wind-up
        { var to = attackTarget.position - transform.position; to.y = 0f; if (to.sqrMagnitude > 0.01f) TurnToward(to, 14f); }
        if (t >= current.hitStart && t <= current.hitEnd) SweepBlade();
        bool sam = CharacterForm.IsSamurai;
        if (!slamAir) anim.speed = attackSpeed * (t < current.hitStart ? 1.35f : t > current.hitEnd ? 0.8f : 1f);   // snappy: quick wind-up, weighty follow-through (both forms)
        if (attackTarget && t >= current.hitStart && t <= current.hitEnd)
        {   // blade magnetism (knight and samurai): a cut aimed at him lands if he is in reach in front
            var to = attackTarget.position - transform.position; to.y = 0f;
            var dmg = attackTarget.GetComponentInParent<IDamageable>();
            if (dmg != null && !dmg.IsDead && to.magnitude < 4f && Vector3.Angle(transform.forward, to) < 120f && struck.Add(dmg))
            {
                var pt = attackTarget.position + Vector3.up * 1.3f - to.normalized * 0.4f;
                float mult = sam ? (Stance == 1 ? 1.4f : 0.85f) : 1f;
                if (dmg.TakeHit(current.damage * mult, pt, transform) && HitSound(current.damage))
                {
                    if (current.state.StartsWith("Kick")) { Haptics.Pulse(0.85f, 0.25f, 0.16f); if (attackTarget) SplashFX.Burst(attackTarget.position, 1.1f); if (sfx || (sfx = GetComponent<KnightSfx>())) sfx.Swing(); } else HitSparks(pt);   /* kicks: no sparks / lightning / glow */ StartCoroutine(Hitstop());
                    bool big = current.state == heavy.state || current.state == special.state || current.state == "Light3";
                    if (cam && current.state.StartsWith("Kick"))
                    {   // kick / punch: cut to the enemy's point of view, time freezes as the blow lands on him, then he is blown back
                        // 1) freeze on the contact, framed side-on so the foot/fist landing on him reads clearly
                        cam.SlowMo(0.35f, 0.18f); cam.Shake(0.35f);   // short weighty slow-mo, no lens pulse
                        var sideK = Vector3.Cross(Vector3.up, to.normalized) * (Random.value < 0.5f ? 1f : -1f);
                        cam.FinisherShot(Vector3.Lerp(transform.position, attackTarget.position, 0.5f) + Vector3.up * 1.0f, sideK - to.normalized * 0.35f, 1.1f, 20f, 2f);   // wide side-on shot: both full bodies in frame
                        // 2) then he is blown back fast as time returns
                        if (attackTarget.GetComponent<DarkKnightAI>() is DarkKnightAI kd) StartCoroutine(DelayedKnock(kd, to.normalized));
                    }
                    bool pov = current.state.StartsWith("Kick");
                    bool finisher = big && !pov;
                    if (cam && finisher && Random.value < 0.7f)
                    {   // cinematic finisher: deep slow-mo, camera swings low round the blow, heavier lens pulse
                        cam.SlowMo(0.75f, 0.12f); cam.Shake(0.5f); impactPulse = 1.4f;
                        var side = Vector3.Cross(Vector3.up, to.normalized) * (Random.value < 0.5f ? 1f : -1f);
                        cam.FinisherShot(Vector3.Lerp(transform.position, attackTarget.position, 0.5f) + Vector3.up * 1.2f, side - to.normalized * 0.4f, 0.75f, 130f);   // quick wide swirl
                    }
                    else if (cam && !pov) { cam.SlowMo(big ? 0.22f : 0.09f, big ? 0.15f : 0.3f); cam.Shake(big ? 0.85f : 0.55f); }   // impact slow-mo + firm shake on every landed hit
                    if (attackTarget.GetComponent<DarkKnightAI>() is DarkKnightAI dk) dk.Nudge(to.normalized, big ? 0.8f : 0.4f);
                }
            }
        }

        // Chain the next light attack inside the combo window
        if (comboIndex >= 0 && t >= current.comboOpen && comboIndex < lightCombo.Length - 1 && Buffered(ref bufferedLight))
        {
            comboIndex++; StartAttack(lightCombo[comboIndex]); return;
        }
        // Staff swings play to (almost) the end so the follow-through isn't cut short
        if (slamAir) return;   // the jump-slam ends when it lands, not on a timer
        // Z: chain all three combo hits automatically
        if (autoCombo && comboIndex >= 0 && comboIndex < lightCombo.Length - 1 && t >= current.comboOpen)
        {
            comboIndex++; StartAttack(lightCombo[comboIndex]); return;
        }
        if (input.KickPressed && t >= current.comboOpen * 0.8f) { StartAttack(NextKick()); return; }   // sword/staff hit -> kick chain
        // Direct keys can cancel into another attack once the current hit has landed
        if (input.DirectAttack >= 0 && t >= current.comboOpen) { comboIndex = -1; StartAttack(lightCombo[input.DirectAttack]); return; }
        if (t >= current.exitAt && !slamAir)   // never release mid-air: the jump slam must land first
        {
            // Allow dodge-cancel or heavy follow-up at the tail of any swing
            current = null; comboIndex = -1; autoCombo = false;
            anim.CrossFadeInFixedTime("Locomotion", 0.35f);   // soft blend out of the recovery (no abrupt pop)
            if (cam) cam.AttackCamEnd();
        }
    }

    [Header("Jump slam (G)")]
    public float jumpSlamVelocity = 11f, slamRadius = 3.5f, slamDamage = 55f;
    bool slamAir, autoCombo; float slamVel, slamTime;

    // Leap high (code-driven arc) while the leaping-smash clip plays, then crash down with an area hit
    void StartJumpSlam()
    {
        StartAttack(new Attack { state = "LeapStrike", damage = 0f, hitStart = 2f, hitEnd = 2f, comboOpen = 2f, exitAt = 0.95f });   // Dark Knight's leaping overhead blow
        current = new Attack { state = "LeapStrike", damage = 0f, hitStart = 2f, hitEnd = 2f, comboOpen = 2f, exitAt = 0.95f, shake = 0f };
        slamVel = jumpSlamVelocity; slamAir = true;
        if (cam) { cam.FinisherShotTrack(transform, 1.2f, -transform.forward + transform.right * 0.4f, 1.6f, 240f, 3.2f);   /* tracks him, rises overhead for a top-down view of the blow */ cam.SlowMo(0.55f, 0.4f); }   // cinematic swirl round the leap
        anim.speed = attackSpeed * 0.75f;   // longer hang time
    }

    void SlamImpact()
    {
        slamAir = false; anim.speed = attackSpeed; SplashFX.Burst(transform.position, 1.8f); Haptics.Pulse(1f, 1f, 0.28f);   // landing in water
        if (sfx || (sfx = GetComponent<KnightSfx>())) { sfx.Slam(); sfx.Hit(); }
        foreach (var col in Physics.OverlapSphere(transform.position, slamRadius, ~0, QueryTriggerInteraction.Collide))
        {
            if (col.transform.IsChildOf(transform)) continue;
            var d = col.GetComponentInParent<IDamageable>();
            if (d != null && !d.IsDead && d.TakeHit(slamDamage, col.ClosestPoint(transform.position), transform)) CineFx.HitStop(0.11f);
        }
        StartCoroutine(Hitstop());
        if (cam) { cam.Shake(1.4f); cam.SlowMo(0.22f); }
    }

    void SweepBlade()
    {
        if (!bladeReady) return;
        if (CurrentWeapon == 1 && staffMesh) { Sweep(staffMesh.TransformPoint(staffA), staffMesh.TransformPoint(staffB), 0.1f); return; }   // staff in hand: it is the weapon
        Sweep(sword.TransformPoint(bladeA), sword.TransformPoint(bladeB), bladeRadius);
        // Dual mode: the staff in the left hand strikes too
        if (CurrentWeapon == 2 && staffMesh) Sweep(staffMesh.TransformPoint(staffA), staffMesh.TransformPoint(staffB), 0.09f);
    }

    void Sweep(Vector3 a, Vector3 b, float bladeRadius)
    {
        foreach (var col in Physics.OverlapCapsule(a, b, bladeRadius, ~0, QueryTriggerInteraction.Collide))
        {
            if (col.transform.IsChildOf(transform)) continue;
            var target = col.GetComponentInParent<IDamageable>();
            if (target == null || target.IsDead || !struck.Add(target)) continue;
            var point = col.ClosestPoint((a + b) * 0.5f);
            if (target.TakeHit(current.damage * (CharacterForm.IsSamurai ? (Stance == 1 ? 1.4f : 0.85f) : 1f), point, transform) && HitSound(current.damage))
            {
                if (CharacterForm.IsSamurai) HitSparks(point);
                StartCoroutine(Hitstop());
                if (cam) { cam.Shake(current.shake); if (current.state == heavy.state || current.state == special.state || current.state == sprintAttack.state || current.state == "Light3") cam.SlowMo(0.16f); }
            }
        }
    }

    IEnumerator Hitstop()
    {
        anim.speed = 0f;
        yield return new WaitForSecondsRealtime(hitstop);
        anim.speed = current != null ? attackSpeed : 1f;
    }

    IEnumerator Dodge()
    {
        dodging = true; dodgeReady = Time.time + dodgeTime + dodgeCooldown;
        var dir = CameraRelative(input.Move);
        if (dir.sqrMagnitude < 0.01f) dir = -transform.forward;
        dir.Normalize();
        bool sam = CharacterForm.IsSamurai; float nextGhost = 0f; Mirage(transform.position + Vector3.up * 1f); SplashFX.Burst(transform.position, 0.8f);   // mirage + water kick-up
        float speed = dodgeDistance / dodgeTime * (sam ? 1.7f : 1f), t = 0f;   // samurai blink-dash
        if (sam && cam) cam.Shake(0.12f);
        while (t < dodgeTime)
        {
            t += Time.deltaTime;
            if (sam && t >= nextGhost) { Afterimage(); nextGhost = t + 0.035f; }
            cc.Move(Vector3.up * Mathf.Sin(t / dodgeTime * Mathf.PI) * 3f * Time.deltaTime * (t < dodgeTime * 0.5f ? 1f : -1f));   // acrobatic hop through the dodge
            float k = 1f - Mathf.Pow(t / dodgeTime, 2f); // fast start, soft stop
            cc.Move((dir * speed * 1.5f * k + Vector3.up * -2f) * Time.deltaTime);
            yield return null;
        }
        velocity = dir * walkSpeed; dodging = false;
    }

    void OnAnimatorMove()
    {
        if (current == null && !inHitReaction && !IsDead && !slamAir) return; // code drives locomotion (a leap in progress always lands)
        if (slamAir)
        {
            slamVel += gravity * Time.deltaTime;
            var d = anim.deltaPosition; d.y = 0f;
            cc.Move(d + Vector3.up * slamVel * Time.deltaTime);
            slamTime += Time.deltaTime;
            if ((cc.isGrounded && slamVel < 0f) || (slamVel < 0f && Physics.Raycast(transform.position + Vector3.up * 0.3f, Vector3.down, 0.5f, ~0, QueryTriggerInteraction.Ignore)) || slamTime > 2.5f) { slamTime = 0f; SlamImpact(); }   // never stuck in the air
            return;
        }
        vertical = cc.isGrounded ? -2f : vertical + gravity * Time.deltaTime;
        var delta = anim.deltaPosition; delta.y = 0f;
        if (current != null && attackTarget)   // root motion never carries him through the enemy
        {
            var to = attackTarget.position - transform.position; to.y = 0f;
            if (to.magnitude < 2.3f) { var dir = to.normalized; float into = Vector3.Dot(delta, dir); if (into > 0f) delta -= dir * into; }
        }
        cc.Move(delta + Vector3.up * vertical * Time.deltaTime);
        if (current == null) transform.rotation *= anim.deltaRotation;   // attacks keep the aimed facing (heavy clip spins the root and ended backwards)
    }

    void ApplyGravityOnly()
    {
        vertical = cc.isGrounded ? -2f : vertical + gravity * Time.deltaTime;
    }

    void ToggleLock()
    {
        if (!cam) return;
        if (cam.LockTarget) { cam.LockTarget = null; return; }
        Transform best = null; float bestScore = float.MaxValue;
        foreach (var c in Physics.OverlapSphere(transform.position, lockRange, ~0, QueryTriggerInteraction.Collide))
        {
            if (c.transform.IsChildOf(transform)) continue;
            var d = c.GetComponentInParent<IDamageable>();
            if (d == null || d.IsDead) continue;
            var to = c.transform.position - cam.transform.position;
            float angle = Vector3.Angle(cam.transform.forward, to);
            if (angle > 70f) continue;
            float score = angle + to.magnitude * 2f;
            if (score < bestScore) { bestScore = score; best = ((Component)d).transform; }
        }
        cam.LockTarget = best;
    }

    public bool TakeHit(float damage, Vector3 hitPoint, Transform attacker)
    {
        if (IsDead || dodging) return false;
        if (Taunting) { if (stanceCo != null) StopCoroutine(stanceCo); IsSpinning = false; spinSpeed = 0f; EndTaunt(); }
        var from = attacker ? attacker.position - transform.position : -transform.forward; from.y = 0f;
        if (IsBlocking && Time.time - blockStart < parryWindow && Vector3.Dot(transform.forward, from.normalized) > 0.2f)
        {   // PERFECT PARRY: blade deflected, attacker staggered, time slows
            anim.CrossFadeInFixedTime("BlockHit", 0.03f);
            if (attacker && attacker.GetComponent<DarkKnightAI>() is DarkKnightAI dk) dk.Knockback(dk.transform.position - transform.position, 1.6f);
            HitSparks(transform.position + Vector3.up * 1.4f + transform.forward * 0.6f);
            Haptics.Pulse(0.35f, 1f, 0.16f); Haptics.Flash(new Color(0.6f, 0.9f, 1f), 0.4f);   // perfect parry: sharp ring, cyan flash
            if (sfx || (sfx = GetComponent<KnightSfx>())) { sfx.Hit(); sfx.Unsheathe(); }
            if (cam) { cam.Shake(0.6f); cam.SlowMo(0.45f, 0.2f); }
            parryFlash = 1f; return false;
        }
        if ((IsBlocking || IsSpinning) && Vector3.Dot(transform.forward, from.normalized) > 0.3f)   // a twirling staff deflects frontal hits
        {
            anim.CrossFadeInFixedTime("BlockHit", 0.05f);
            if (cam) cam.Shake(0.3f);
            return false;
        }
        if (!FormToggleKey.Immortal) Health = Mathf.Max(maxHealth * 0.1f, Health - damage * (CharacterForm.IsSamurai ? 0.15f : 0.25f));   /* never falls below 10%: the hero cannot die */   /* more resilient */   // both forms much tougher
        Haptics.Pulse(1f, 0.55f, 0.32f); Haptics.Flash(new Color(1f, 0.05f, 0.02f), 0.5f);   // taking a hit: deep body jolt, red lightbar   // the samurai is far tougher than the knight
        current = null; comboIndex = -1;
        if (cam) { cam.Shake(0.6f); cam.AttackCamEnd(); }
        if (IsDead) { anim.CrossFadeInFixedTime("Death", 0.1f); if (cam) cam.LockTarget = null; }
        else StartCoroutine(HitReaction());
        return true;
    }

    IEnumerator HitReaction()
    {
        inHitReaction = true;
        anim.CrossFadeInFixedTime("Hit", 0.05f, 0, 0f);
        yield return null;
        while (true)
        {
            var info = anim.GetCurrentAnimatorStateInfo(0);
            if (!info.IsName("Hit") || info.normalizedTime > 0.8f) break;
            yield return null;
        }
        inHitReaction = false;
    }

    static Transform FindDeep(Transform t, string name)
    {
        if (t.name == name) return t;
        foreach (Transform c in t) { var r = FindDeep(c, name); if (r) return r; }
        return null;
    }

    void OnDrawGizmosSelected()
    {
        if (!bladeReady || !sword) return;
        Gizmos.color = Color.red;
        Gizmos.DrawLine(sword.TransformPoint(bladeA), sword.TransformPoint(bladeB));
    }
}
