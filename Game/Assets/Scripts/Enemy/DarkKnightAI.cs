using System.Collections;
using UnityEngine;

// Spiked Dark Knight boss. Root-motion driven (Mixamo sword & shield set), so feet never slide:
//   dormant -> (player close) war cry -> approach (run far, walk near) -> attack combos / shield up -> ...
// Blocks frontal hits with the shield at random, has poise (only flinches every few hits), and enrages under 40% HP:
// the crack lines and crest flare up (they light the scene through RTGI) and he swings faster.
[RequireComponent(typeof(CharacterController))]
public class DarkKnightAI : MonoBehaviour, IDamageable
{
    public string displayName = "THE DREAD KNIGHT";
    public float maxHealth = 900f, damage = 22f;
    public float aggroRange = 16f, attackRange = 2.7f, runBeyond = 6f, turnSpeed = 6f;
    [Range(0, 1)] public float blockChance = 0.35f;
    public int poise = 3;                               // hits absorbed before a flinch
    public float attackCooldown = 1.1f;

    public float Health { get; private set; }
    public bool IsDead => Health <= 0f;

    Animator anim; CharacterController cc; KnightSfx sfx; Transform player; IDamageable playerHit;
    Renderer[] rends; Material glowMat; Color baseEmissive;
    enum S { Dormant, Intro, Chase, Attack, Block, Hit, Dead, Cinematic }
    bool cineRun; float cineRecoilUntil;
    Vector3 moveVel; bool dashing; float dashUntil, backUntil, circleUntil, circleSign = 1f;

    // ---- driven by the arrival cinematic (ambush) ----
    public void CinematicBegin(Vector3 pos, Transform target)
    {
        player = target; playerHit = target.GetComponent<IDamageable>(); state = S.Cinematic;
        cc.enabled = false; transform.position = pos; cc.enabled = true;
        var to = target.position - pos; to.y = 0f; transform.rotation = Quaternion.LookRotation(to);
        cineRun = true; anim.speed = 1f; anim.SetFloat("Speed", 2f); anim.CrossFadeInFixedTime("Locomotion", 0.1f);
    }
    public void SetHealth(float h) { Health = Mathf.Clamp(h, 1f, maxHealth); }   // fight carried between scenes
    public void CinematicFlee(Transform to) { player = to; playerHit = null; state = S.Cinematic; cineRun = true; anim.speed = 1f; anim.SetFloat("Speed", 2f); anim.CrossFadeInFixedTime("Locomotion", 0.15f); }   // portal: he breaks and runs for the rip
    public void CinematicSwing(string attack = "Heavy") { cineRun = false; anim.SetFloat("Speed", 0f); anim.CrossFadeInFixedTime(attack, 0.06f, 0, 0.1f); }
    // leaping ambush strike: a real arc through the air onto the target (animation = his overhead attack)
    Vector3 leapFrom, leapTo; float leapDur, leapH; bool leaping;
    public float LeapT { get; private set; }
    public void CinematicLeap(Vector3 land, float duration, float height)
    {
        cineRun = false; leaping = true; LeapT = 0f; leapFrom = transform.position; leapTo = land; leapDur = duration; leapH = height;
        cc.enabled = false; anim.SetFloat("Speed", 0f); anim.CrossFadeInFixedTime("Heavy", 0.05f, 0, 0.05f);
    }
    public void SnapLand(Vector3 horizontal)   // end the leap right here, on the ground (locks the bind)
    {
        leaping = false; LeapT = 1f; transform.position = new Vector3(horizontal.x, leapTo.y, horizontal.z); cc.enabled = true;
    }
    // shoved by a staff thrust / slam: slide back and stagger
    public void Nudge(Vector3 dir, float dist) { if (!IsDead) StartCoroutine(NudgeRoutine(dir, dist)); }   // every hit shoves him a little + glow flash
    IEnumerator NudgeRoutine(Vector3 dir, float dist) { dir.y = 0f; dir.Normalize(); flash = 1f; for (float t = 0; t < 0.12f; t += Time.deltaTime) { if (cc.enabled) cc.Move(dir * dist / 0.12f * Time.deltaTime); yield return null; } }
    public void Knockback(Vector3 dir, float dist) { if (!IsDead) StartCoroutine(KnockRoutine(dir, dist)); }
    IEnumerator KnockRoutine(Vector3 dir, float dist)
    {
        dir.y = 0f; dir.Normalize(); state = S.Hit; SplashFX.Burst(transform.position, 1.4f); stateUntil = Time.time + 0.8f; anim.CrossFadeInFixedTime("Hit" + Random.Range(1, 4), 0.05f, 0, 0f);
        for (float t = 0; t < 0.25f; t += Time.deltaTime) { if (cc.enabled) cc.Move(dir * (dist / 0.25f) * (1f - t / 0.25f) * 2f * Time.deltaTime); yield return null; }   // quick blow-back
    }
    public void CinematicRecoil() { anim.CrossFadeInFixedTime("BlockHit", 0.04f, 0, 0f); cineRecoilUntil = Time.time + 0.45f; flash = 0.3f; }
    public void CinematicEnd() { state = S.Chase; nextAttack = Time.time + 1.8f; }
    public float AnimT => anim.GetCurrentAnimatorStateInfo(0).normalizedTime;
    S state = S.Dormant;
    float vertical, nextAttack, stateUntil, hitWindowA, hitWindowB, rage, flash; int poiseLeft; bool struck;
    static readonly string[] Attacks = { "Slash1", "Slash2", "Heavy", "Kick" };
    static readonly float[] AttackDamage = { 1f, 1f, 1.6f, 0.7f };
    static readonly Vector2[] Windows = { new(0.28f, 0.55f), new(0.3f, 0.55f), new(0.35f, 0.62f), new(0.3f, 0.5f) };
    int attackIdx;

    void Awake()
    {
        anim = GetComponent<Animator>(); cc = GetComponent<CharacterController>(); sfx = GetComponent<KnightSfx>();
        anim.applyRootMotion = true; Health = maxHealth; poiseLeft = poise;
        attackRange = Mathf.Max(attackRange, 2.7f);   // prefab still holds the old 2.3
        anim.cullingMode = AnimatorCullingMode.AlwaysAnimate;   // culled bones + foot IK's additive hip drop sank him ~640 m off-screen
        rends = GetComponentsInChildren<SkinnedMeshRenderer>();
        var m = rends.Length > 0 ? rends[0].sharedMaterial : null; baseEmissive = m && m.HasProperty("_EmissiveColor") ? m.GetColor("_EmissiveColor") : Color.white;
        if (m) { glowMat = new Material(m); foreach (var r in rends) r.sharedMaterials = System.Array.ConvertAll(r.sharedMaterials, _ => glowMat); }
    }

    Transform FindPlayer()
    {
        var kc = FindAnyObjectByType<KnightController>(); if (!kc) return null;
        playerHit = kc; return kc.transform;
    }

    void Update()
    {
        if (!player) player = FindPlayer();
        UpdateGlow();
        if (WeepingPortal.Held) { anim.SetFloat("Speed", 0f, 0.2f, Time.deltaTime); return; }
        if (Scripted) return;   // mounted duel drives him (brace / counter / stagger)   // portal cutscene: he reels back and holds
        if (state == S.Dead || !player) { anim.SetFloat("Speed", 0f, 0.2f, Time.deltaTime); return; }
        if (playerHit != null && playerHit.IsDead) { state = S.Chase; anim.SetFloat("Speed", 0f, 0.3f, Time.deltaTime); return; }

        var to = player.position - transform.position; to.y = 0f; float dist = to.magnitude;
        switch (state)
        {
            case S.Cinematic:
                if (cineRun) Face(to, 10f);
                break;
            case S.Dormant:
                if (dist < aggroRange && !TransformationArrival.Playing) { state = S.Intro; anim.CrossFadeInFixedTime("WarCry", 0.25f); stateUntil = Time.time + 3.2f; CineFx.BossIntro(this); }
                break;
            case S.Intro:
                Face(to, 3f);
                if (Time.time > stateUntil) state = S.Chase;
                break;
            case S.Chase:
            {   // Phantom-Blade style duel AI: keep a fighting gap, circle, then explode in with a sudden dash strike; back off after combos
                Face(to, turnSpeed * (dashing ? 2f : 1f));
                var fwd = dist > 0.01f ? to / dist : transform.forward;
                if (dashing)
                {
                    moveVel = fwd * 15f; anim.SetFloat("Speed", 2f, 0.05f, Time.deltaTime);
                    if (dist <= attackRange + 0.2f || Time.time > dashUntil) { dashing = false; moveVel = Vector3.zero; StartAttack(dist); }
                    break;
                }
                if (Time.time < backUntil) { moveVel = -fwd * 6.5f; anim.SetFloat("Speed", 1f, 0.1f, Time.deltaTime); break; }
                if (dist > 9f) { moveVel = Vector3.zero; anim.SetFloat("Speed", 2f, 0.25f, Time.deltaTime); break; }
                if (dist <= attackRange + 0.3f && Time.time > nextAttack) { moveVel = Vector3.zero; StartAttack(dist); break; }
                if (Time.time > circleUntil)
                {
                    if (Time.time > nextAttack && Random.value < 0.75f) { dashing = true; dashUntil = Time.time + 0.55f; flash = 0.8f; if (sfx) sfx.Swing(); break; }
                    circleUntil = Time.time + Random.Range(0.4f, 0.9f); circleSign = Random.value < 0.5f ? -1f : 1f;
                }
                float gap = dist - 3.6f;                                                   // press in to ~3 m, only a slight side-step
                moveVel = Vector3.Cross(Vector3.up, fwd) * circleSign * 1.2f + fwd * Mathf.Clamp(gap, -1f, 1f) * 2.6f;
                anim.SetFloat("Speed", 1f, 0.2f, Time.deltaTime);
                break;
            }
            case S.Attack:
                {
                    var info = anim.GetCurrentAnimatorStateInfo(0); float t = info.normalizedTime;
                    bool inAttack = info.IsName(Attacks[attackIdx]);
                    if (inAttack && t < hitWindowA) Face(to, turnSpeed * 0.6f);                   // tracks you during wind-up only
                    if (inAttack && !struck && t >= hitWindowA && t <= hitWindowB) TryHit();
                    if (inAttack && t >= hitWindowA && t < hitWindowA + 0.05f && !swung) { swung = true; if (sfx) sfx.Swing(); }
                    if ((inAttack && t > 0.9f) || (!inAttack && Time.time > attackStart + 0.5f) || Time.time > stateUntil) { state = S.Chase; nextAttack = Time.time + attackCooldown * (rage > 0.5f ? 0.55f : 1f) * Random.Range(0.7f, 1.3f); if (Random.value < 0.5f) backUntil = Time.time + 0.32f; circleUntil = Time.time + Random.Range(0.6f, 1.4f); }
                    break;
                }
            case S.Block:
                Face(to, turnSpeed);
                anim.SetFloat("Speed", 0f, 0.1f, Time.deltaTime);
                if (Time.time > stateUntil) { state = S.Chase; anim.CrossFadeInFixedTime("Locomotion", 0.25f); }
                break;
            case S.Hit:
                if (Time.time > stateUntil) state = S.Chase;
                break;
        }
    }
    bool swung; float attackStart, canBlockAt;
    public float walkSpeed = 1.5f, runSpeed = 4.2f;   // used when the locomotion clips are in-place
    public string StateName => state.ToString();

    void StartAttack(float dist)
    {
        // combo flavour: kick to break guard when you're right on him, heavy overhead more often when enraged
        attackIdx = dist < 1.3f && Random.value < 0.4f ? 3 : Random.value < (rage > 0.5f ? 0.65f : 0.5f) ? 2 : Random.Range(0, 2);
        state = S.Attack; struck = false; swung = false; attackStart = Time.time;
        hitWindowA = Windows[attackIdx].x; hitWindowB = Windows[attackIdx].y;
        anim.speed = rage > 0.5f ? 1.2f : 1f;
        anim.CrossFadeInFixedTime(Attacks[attackIdx], 0.15f, 0, 0f);
        stateUntil = Time.time + 3.5f;
    }

    void TryHit()
    {
        var centre = transform.position + Vector3.up * 1.1f + transform.forward * 1.25f;
        foreach (var col in Physics.OverlapSphere(centre, 1.05f, ~0, QueryTriggerInteraction.Collide))
        {
            if (col.transform.IsChildOf(transform)) continue;
            var d = col.GetComponentInParent<IDamageable>(); if (d == null || d != playerHit || d.IsDead) continue;
            struck = true;
            if (d.TakeHit(damage * AttackDamage[attackIdx] * (rage > 0.5f ? 1.25f : 1f), col.ClosestPoint(centre), transform) && sfx) sfx.Hit();
            return;
        }
    }

    public static bool Scripted; public static float HealthFloor;   // shore / temple: he can't fall before the church
    public bool TakeHit(float dmg, Vector3 hitPoint, Transform attacker)
    {
        if (IsDead || WeepingPortal.Held) return false;
        var from = attacker ? attacker.position - transform.position : transform.forward; from.y = 0f;
        bool frontal = Vector3.Angle(transform.forward, from) < 70f;
        if (state == S.Dormant || state == S.Intro) state = S.Chase;
        // shield: always while guarding, otherwise a chance when not mid-swing
        if (!Scripted && frontal && state != S.Attack && state != S.Hit && Time.time >= canBlockAt && Random.value < (CharacterForm.IsSamurai ? blockChance * 0.5f : blockChance))
        {
            state = S.Block; canBlockAt = Time.time + 1.4f;   // guard drops after a block: follow-ups can land stateUntil = Time.time + Random.Range(0.6f, 1.2f);
            anim.CrossFadeInFixedTime("BlockHit", 0.05f, 0, 0f); flash = 0.5f;
            return false;
        }
        if (!FormToggleKey.Immortal) Health = Mathf.Max(maxHealth * HealthFloor, Health - dmg); flash = 1f;
        if (!IsDead && Health <= maxHealth * 0.5f) CineFx.Phase2Now();   /* guaranteed phase-2 trigger straight from the damage */
        if (IsDead) { Die(); return true; }
        if (Health < maxHealth * 0.4f) rage = 1f;
        if (--poiseLeft <= 0)                               // flinch only when poise breaks; otherwise he armours through
        {
            poiseLeft = poise;
            state = S.Hit; stateUntil = Time.time + 0.7f; anim.speed = 1f;
            anim.CrossFadeInFixedTime("Hit" + Random.Range(1, 4), 0.06f, 0, 0f);
        }
        return true;
    }

    void Die()
    {
        state = S.Dead; anim.speed = 1f;
        anim.CrossFadeInFixedTime("Death", 0.1f, 0, 0f);
        cc.enabled = false;
        var cam = FindAnyObjectByType<ThirdPersonCamera>(); if (cam && cam.LockTarget == transform) cam.LockTarget = null;
    }

    bool Blocked(Vector3 dir)
    {
        var p = transform.position + Vector3.up * 0.9f;
        return Physics.SphereCast(p, 0.35f, dir, out var h, 1.1f, ~0, QueryTriggerInteraction.Ignore)
               && !h.transform.IsChildOf(transform) && !(player && h.transform.IsChildOf(player));
    }

    void Face(Vector3 dir, float sharp)
    {
        if (dir.sqrMagnitude < 0.01f) return;
        transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(dir), 1f - Mathf.Exp(-sharp * Time.deltaTime));
    }

    void OnAnimatorMove()
    {
        if (leaping)
        {
            LeapT = Mathf.Min(1f, LeapT + Time.deltaTime / leapDur);
            transform.position = Vector3.Lerp(leapFrom, leapTo, LeapT) + Vector3.up * (4f * leapH * LeapT * (1f - LeapT));
            if (LeapT >= 1f) { leaping = false; cc.enabled = true; }
            return;
        }
        if (!cc.enabled) { transform.position += anim.deltaPosition; return; }   // death fall plays out in place
        vertical = cc.isGrounded ? -2f : vertical - 18f * Time.deltaTime;
        var d = anim.deltaPosition; d.y = 0f;
        if (player && state != S.Cinematic)   // sword-length spacing: his clips never carry him inside ~2.2 m
        { var tp = player.position - transform.position; tp.y = 0f; if (tp.magnitude < 2.2f) { var n = tp.normalized; float into = Vector3.Dot(d, n); if (into > 0f) d -= n * into; } }
        if (state == S.Cinematic)
        {
            d = Vector3.zero;                                                // no clip root motion: the cinematic places him
            if (cineRun && player)   // full charge, never closer than sword reach (step capped for long frames)
            {
                var flat = player.position - transform.position; flat.y = 0f;
                d = transform.forward * Mathf.Min(runSpeed * 1.25f * Time.deltaTime, Mathf.Max(0f, flat.magnitude - 1.55f));   // close enough for the blades to meet
            }
            else if (Time.time < cineRecoilUntil) d = -transform.forward * 2.2f * Time.deltaTime;   // knocked back by the parry
        }
        else if (state == S.Chase && moveVel.sqrMagnitude > 0.01f) d = moveVel * Time.deltaTime;   // circling / dash / backstep
        else if (state == S.Chase)                                  // locomotion: code-driven pace matched to the blend (clips are in-place)
        {
            float s = anim.GetFloat("Speed"); float v = s <= 1f ? walkSpeed * s : Mathf.Lerp(walkSpeed, runSpeed, s - 1f);
            var dir = transform.forward;
            if (v > 0.1f && Blocked(dir))                       // rubble/pillar ahead: slide round whichever side is open
                foreach (var a in new[] { 45f, -45f, 80f, -80f }) { var alt = Quaternion.Euler(0, a, 0) * dir; if (!Blocked(alt)) { dir = alt; break; } }
            d = dir * v * Time.deltaTime;
        }
        cc.Move(d + Vector3.up * vertical * Time.deltaTime);
    }

    // crack lines + crest: brighter when enraged, flare on every hit, fade out on death
    void UpdateGlow()
    {
        flash = Mathf.MoveTowards(flash, 0f, Time.deltaTime * 3f);
        float k = (IsDead ? 0f : 1f + rage * 1.4f + Mathf.Sin(Time.time * 3f) * 0.15f * rage) + flash * 1.5f;
        if (glowMat) glowMat.SetColor("_EmissiveColor", baseEmissive * k);
    }

    // HUD (BossHud canvas): live once the fight has actually started
    public bool InFight => state != S.Dormant && state != S.Cinematic;
    public bool Enraged => rage > 0.5f;
    void Start() { new GameObject("Boss HUD").AddComponent<BossHud>().boss = this; }
}
