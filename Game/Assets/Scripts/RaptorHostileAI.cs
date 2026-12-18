using UnityEngine;
using UnityEngine.Playables;
using UnityEngine.Animations;

public class RaptorHostileAI : MonoBehaviour
{
    [Header("Enemy Identity & Toughness")]
    public string enemyDisplayName = "Hostile Beast";
    public float maxHealth = 500f;
    public float attackDamage = 10f;

    [Header("Targets")]
    public Transform crusader;
    public Transform wolf;

    [Header("Detection, Chase & Attack")]
    public float detectionRange = 32f;
    public float stopAttackRange = 2.4f;
    public float resumeChaseRange = 3.5f;
    public float chaseSpeed = 6.2f;
    public float rotationSpeed = 10f;
    public float facingYawOffset = 180f;
    public float groundHeightOffset = 0f;

    [Header("Animation Clips")]
    public AnimationClip idleClip;
    public AnimationClip runClip;
    public AnimationClip biteClip;
    public AnimationClip deathClip;
    public float runAnimSpeed = 1.25f;

    [HideInInspector] public float currentHealth;
    [HideInInspector] public bool isEngagedInCombat = false;

    private Transform actualCrusaderBody;
    private Animator animator;
    private PlayableGraph playableGraph;
    private AnimationMixerPlayable mixer;
    private AnimationClipPlayable idlePlayable;
    private AnimationClipPlayable runPlayable;
    private AnimationClipPlayable bitePlayable;
    private AnimationClipPlayable deathPlayable;

    private int currentState = 0; // 0 = Idle, 1 = Run, 2 = Bite/Attack, 3 = Dead
    private float biteCycleTimer = 0f;
    private bool hasDealtBiteDamage = false;

    public bool IsDead() { return currentState == 3; }

    void Start()
    {
        if (string.IsNullOrEmpty(enemyDisplayName) || enemyDisplayName == "Hostile Beast")
        {
            string n = gameObject.name.ToLower();
            if (n.Contains("foe")) enemyDisplayName = "ICE AGE BRAWLER";
            else if (n.Contains("raptor")) enemyDisplayName = "JURASSIC RAPTOR";
        }

        maxHealth = Mathf.Max(maxHealth, 500f);
        currentHealth = maxHealth;

        animator = (Animator)GetComponentInChildren(typeof(Animator));
        if (animator != null)
        {
            animator.runtimeAnimatorController = null;
            animator.applyRootMotion = false;
            animator.updateMode = AnimatorUpdateMode.Normal;
            animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
        }

        FindTargets();
        LoadRaptorClips();
        SetupPlayableMixer();
        EnsureCollider();
    }

    void FindTargets()
    {
        if (crusader == null)
        {
            crusader_movement foundMover = (crusader_movement)FindFirstObjectByType(typeof(crusader_movement));
            if (foundMover != null) crusader = foundMover.transform;
        }

        if (crusader != null)
        {
            crusader_movement mover = (crusader_movement)crusader.GetComponentInChildren(typeof(crusader_movement));
            CharacterController cc = (CharacterController)crusader.GetComponentInChildren(typeof(CharacterController));
            actualCrusaderBody = mover != null ? mover.transform : (cc != null ? cc.transform : crusader);
        }

        if (wolf == null && WolfFollow.Instance != null)
        {
            wolf = WolfFollow.Instance.transform;
        }
    }

    void LoadRaptorClips()
    {
        AnimationClip[] allClips = Resources.FindObjectsOfTypeAll<AnimationClip>();
        for (int i = 0; i != allClips.Length; i++)
        {
            AnimationClip clip = allClips[i];
            if (clip == null) continue;

            string n = clip.name;
            if (idleClip == null && n.Contains("Raptor_Idle1_Anim")) idleClip = clip;
            else if (runClip == null && n.Contains("Raptor_Run1_Anim") && !n.Contains("_RM")) runClip = clip;
            else if (biteClip == null && n.Contains("Raptor_Bite1_Anim")) biteClip = clip;
            else if (deathClip == null && n.Contains("Raptor_Death1_Anim")) deathClip = clip;
        }

        if (runClip == null) runClip = idleClip;
        if (biteClip == null) biteClip = runClip;
        if (deathClip == null) deathClip = idleClip;
    }

    void SetupPlayableMixer()
    {
        if (animator == null || idleClip == null) return;

        playableGraph = PlayableGraph.Create("HostileAIGraph");
        playableGraph.SetTimeUpdateMode(DirectorUpdateMode.GameTime);

        var output = AnimationPlayableOutput.Create(playableGraph, "Animation", animator);
        mixer = AnimationMixerPlayable.Create(playableGraph, 4);
        output.SetSourcePlayable(mixer);

        idlePlayable = AnimationClipPlayable.Create(playableGraph, idleClip);
        runPlayable = AnimationClipPlayable.Create(playableGraph, runClip);
        bitePlayable = AnimationClipPlayable.Create(playableGraph, biteClip);
        deathPlayable = AnimationClipPlayable.Create(playableGraph, deathClip);

        idlePlayable.SetApplyFootIK(false);
        runPlayable.SetApplyFootIK(false);
        bitePlayable.SetApplyFootIK(false);
        deathPlayable.SetApplyFootIK(false);

        playableGraph.Connect(idlePlayable, 0, mixer, 0);
        playableGraph.Connect(runPlayable, 0, mixer, 1);
        playableGraph.Connect(bitePlayable, 0, mixer, 2);
        playableGraph.Connect(deathPlayable, 0, mixer, 3);

        mixer.SetInputWeight(0, 1f);
        mixer.SetInputWeight(1, 0f);
        mixer.SetInputWeight(2, 0f);
        mixer.SetInputWeight(3, 0f);

        playableGraph.Play();
    }

    void EnsureCollider()
    {
        BoxCollider box = (BoxCollider)GetComponent(typeof(BoxCollider));
        if (box == null)
        {
            box = (BoxCollider)gameObject.AddComponent(typeof(BoxCollider));
            box.center = new Vector3(0f, 1.0f, 0f);
            box.size = new Vector3(1.2f, 2.0f, 2.6f);
        }
    }

    Transform SelectPriorityTarget()
    {
        if (wolf == null && WolfFollow.Instance != null)
            wolf = WolfFollow.Instance.transform;

        if (wolf != null && wolf.gameObject.activeInHierarchy)
        {
            float distToWolf = Vector3.Distance(
                new Vector3(transform.position.x, 0f, transform.position.z),
                new Vector3(wolf.position.x, 0f, wolf.position.z)
            );

            bool wolfIsEngaging = (WolfFollow.Instance != null && WolfFollow.Instance.isEngagingEnemy);
            if (wolfIsEngaging || distToWolf <= 10f)
                return wolf;
        }

        return actualCrusaderBody;
    }

    void LateUpdate()
    {
        if (currentState == 3)
        {
            isEngagedInCombat = false;
            BlendAnimations();
            return;
        }

        if (actualCrusaderBody == null)
        {
            FindTargets();
            if (actualCrusaderBody == null) return;
        }

        Transform activeTarget = SelectPriorityTarget();
        if (activeTarget == null) return;

        Vector3 flatSelf = new Vector3(transform.position.x, 0f, transform.position.z);
        Vector3 flatTarget = new Vector3(activeTarget.position.x, 0f, activeTarget.position.z);
        float dist = Vector3.Distance(flatSelf, flatTarget);

        // Marks enemy as actively engaged in fight when chasing within 20m or attacking
        isEngagedInCombat = (dist <= 20f || currentState == 2 || currentHealth < maxHealth);

        if (currentState == 2)
        {
            FaceTarget(flatTarget - flatSelf);
            biteCycleTimer -= Time.deltaTime;

            if (!hasDealtBiteDamage && biteCycleTimer <= 0.5f)
            {
                hasDealtBiteDamage = true;
                ApplyMeleeHitToTarget(activeTarget, dist);
            }

            if (biteCycleTimer <= 0f)
            {
                if (dist <= resumeChaseRange)
                {
                    float clipLen = (biteClip != null && biteClip.length > 0.1f) ? biteClip.length : 1.2f;
                    biteCycleTimer = clipLen;
                    hasDealtBiteDamage = false;
                    if (bitePlayable.IsValid()) bitePlayable.SetTime(0.0);
                }
                else
                {
                    currentState = 1;
                    if (runPlayable.IsValid()) runPlayable.SetTime(0.0);
                }
            }
        }
        else if (dist <= stopAttackRange)
        {
            currentState = 2;
            float clipLen = (biteClip != null && biteClip.length > 0.1f) ? biteClip.length : 1.2f;
            biteCycleTimer = clipLen;
            hasDealtBiteDamage = false;
            if (bitePlayable.IsValid()) bitePlayable.SetTime(0.0);
            FaceTarget(flatTarget - flatSelf);
        }
        else if (dist <= detectionRange)
        {
            if (currentState != 1)
            {
                currentState = 1;
                if (runPlayable.IsValid()) runPlayable.SetTime(0.0);
            }

            Vector3 dir = (flatTarget - flatSelf).normalized;
            FaceTarget(dir);

            Vector3 next = Vector3.MoveTowards(flatSelf, flatTarget, chaseSpeed * Time.deltaTime);
            transform.position = new Vector3(next.x, transform.position.y, next.z);
        }
        else
        {
            isEngagedInCombat = false;
            if (currentState != 0)
            {
                currentState = 0;
                if (idlePlayable.IsValid()) idlePlayable.SetTime(0.0);
            }
        }

        SnapToGround();
        BlendAnimations();
    }

    void ApplyMeleeHitToTarget(Transform targetObj, float currentDist)
    {
        if (currentDist > resumeChaseRange + 0.5f) return;

        if (wolf != null && targetObj == wolf && WolfFollow.Instance != null)
        {
            WolfFollow.Instance.TakeDamage(attackDamage);
        }
        else if (DragonCombatSystem.Instance != null)
        {
            DragonCombatSystem.Instance.TakeCrusaderDamage(attackDamage);
        }
    }

    void FaceTarget(Vector3 direction)
    {
        if (direction.sqrMagnitude <= 0.001f) return;
        Quaternion targetRot = Quaternion.LookRotation(direction.normalized) * Quaternion.Euler(0f, facingYawOffset, 0f);
        transform.rotation = Quaternion.Slerp(transform.rotation, targetRot, rotationSpeed * Time.deltaTime);
    }

    void BlendAnimations()
    {
        if (!playableGraph.IsValid()) return;

        float w0 = currentState == 0 ? 1f : 0f;
        float w1 = currentState == 1 ? 1f : 0f;
        float w2 = currentState == 2 ? 1f : 0f;
        float w3 = currentState == 3 ? 1f : 0f;

        mixer.SetInputWeight(0, Mathf.MoveTowards(mixer.GetInputWeight(0), w0, 10f * Time.deltaTime));
        mixer.SetInputWeight(1, Mathf.MoveTowards(mixer.GetInputWeight(1), w1, 10f * Time.deltaTime));
        mixer.SetInputWeight(2, Mathf.MoveTowards(mixer.GetInputWeight(2), w2, 12f * Time.deltaTime));
        mixer.SetInputWeight(3, Mathf.MoveTowards(mixer.GetInputWeight(3), w3, 12f * Time.deltaTime));

        if (runPlayable.IsValid()) runPlayable.SetSpeed(runAnimSpeed);

        LoopClipClean(idlePlayable, idleClip);
        LoopClipClean(runPlayable, runClip);
    }

    void LoopClipClean(AnimationClipPlayable playable, AnimationClip clip)
    {
        if (!playable.IsValid() || clip == null || clip.length <= 0.05f) return;
        double t = playable.GetTime();
        if (t >= clip.length)
            playable.SetTime(t - clip.length);
    }

    void SnapToGround()
    {
        Vector3 rayOrigin = new Vector3(transform.position.x, transform.position.y + 40f, transform.position.z);
        RaycastHit[] hits = Physics.RaycastAll(rayOrigin, Vector3.down, 150f, ~0, QueryTriggerInteraction.Ignore);

        float highestY = float.MinValue;
        bool found = false;

        for (int i = 0; i != hits.Length; i++)
        {
            RaycastHit h = hits[i];
            if (h.transform == transform || h.transform.IsChildOf(transform)) continue;
            if (actualCrusaderBody != null && (h.transform == actualCrusaderBody || h.transform.IsChildOf(actualCrusaderBody))) continue;
            if (wolf != null && (h.transform == wolf || h.transform.IsChildOf(wolf))) continue;

            if (h.point.y > highestY)
            {
                highestY = h.point.y;
                found = true;
            }
        }

        if (found)
            transform.position = new Vector3(transform.position.x, highestY + groundHeightOffset, transform.position.z);
    }

    public void TakeDamage(float amount)
    {
        if (currentState == 3) return;
        isEngagedInCombat = true;
        currentHealth = Mathf.Max(0f, currentHealth - amount);
        if (currentHealth <= 0f)
        {
            currentState = 3;
            isEngagedInCombat = false;
            if (deathPlayable.IsValid()) deathPlayable.SetTime(0.0);
            Collider col = (Collider)GetComponent(typeof(Collider));
            if (col != null) col.enabled = false;
            Destroy(gameObject, 4.0f);
        }
    }

    void OnDestroy()
    {
        if (playableGraph.IsValid()) playableGraph.Destroy();
    }
}
