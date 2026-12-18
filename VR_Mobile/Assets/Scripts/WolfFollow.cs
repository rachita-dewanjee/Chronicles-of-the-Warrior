using UnityEngine;
using UnityEngine.Playables;
using UnityEngine.Animations;
using UnityEngine.InputSystem;

public class WolfFollow : MonoBehaviour
{
    public static WolfFollow Instance;

    [Header("Target & Companion Framing")]
    public Transform target;
    public Vector3 sideOffset = new Vector3(1.4f, 0f, 0.5f);
    public float moveSpeed = 4.2f;
    public float attackChargeSpeed = 8.5f;
    public float rotationSpeed = 10.0f;
    public float groundHeightOffset = 0f;

    [Header("Companion Engage & Health Settings")]
    public float warningRange = 25f;         // Shows warning banner at 25m
    public float engagePromptRange = 20f;    // Enables " + InputHints.Prompt(InputHints.Act.Wolf, "Engage Wolf Companion") + " at 20m
    public float biteDistance = 2.4f;
    public float wolfBiteDamage = 12f;       // Balanced so Wolf weakens enemies without solo-killing them
    public float maxHealth = 150f;

    [Header("Animation Clips (From Wolf.fbx)")]
    public AnimationClip runClip;
    public AnimationClip sitClip;
    public AnimationClip attackClip;
    public float runAnimSpeed = 1.2f;

    [HideInInspector] public bool isEngagingEnemy = false;
    [HideInInspector] public float currentHealth = 150f;
    [HideInInspector] public RaptorHostileAI engagedGroundEnemy;

    private Transform actualCrusaderBody;
    private Animator animator;
    private PlayableGraph playableGraph;
    private AnimationMixerPlayable mixer;
    private AnimationClipPlayable sitPlayable;
    private AnimationClipPlayable runPlayable;
    private AnimationClipPlayable attackPlayable;

    private bool isRunning = false;
    private bool isAttacking = false;
    private float attackTimer = 0f;
    private float attackCooldown = 0f;

    private Transform currentGroundEnemy;
    private GameObject currentDragonEnemy;
    private bool enemyInWarningRange = false;
    private bool enemyInEngageRange = false;
    private Texture2D promptBoxTex;

    void Awake()
    {
        Instance = this;
        currentHealth = maxHealth;
        promptBoxTex = new Texture2D(1, 1);
        promptBoxTex.SetPixel(0, 0, new Color(0.06f, 0.08f, 0.14f, 0.9f));
        promptBoxTex.Apply();
    }

    public void TakeDamage(float amount)
    {
        currentHealth = Mathf.Max(0f, currentHealth - amount);
    }

    void Start()
    {
        animator = (Animator)GetComponentInChildren(typeof(Animator));
        if (animator != null)
        {
            animator.runtimeAnimatorController = null;
            animator.applyRootMotion = false;
            animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
        }

        FindActualCrusader();

        AnimationClip[] allClips = Resources.FindObjectsOfTypeAll<AnimationClip>();
        for (int i = 0; i != allClips.Length; i++)
        {
            AnimationClip clip = allClips[i];
            if (clip == null) continue;
            string lower = clip.name.ToLower();

            if (runClip == null && clip.name.Contains("Running_New")) runClip = clip;
            else if (sitClip == null && clip.name.Contains("sitingIdle_New")) sitClip = clip;
            else if (attackClip == null && (lower.Contains("attack") || lower.Contains("bite"))) attackClip = clip;
        }

        if (attackClip == null) attackClip = runClip;
        SetupAnimationMixer();
    }

    void SetupAnimationMixer()
    {
        if (animator == null || runClip == null || sitClip == null) return;

        playableGraph = PlayableGraph.Create("WolfCombatGraph");
        playableGraph.SetTimeUpdateMode(DirectorUpdateMode.GameTime);

        var output = AnimationPlayableOutput.Create(playableGraph, "Animation", animator);
        mixer = AnimationMixerPlayable.Create(playableGraph, 3);
        output.SetSourcePlayable(mixer);

        sitPlayable = AnimationClipPlayable.Create(playableGraph, sitClip);
        runPlayable = AnimationClipPlayable.Create(playableGraph, runClip);
        attackPlayable = AnimationClipPlayable.Create(playableGraph, attackClip);

        playableGraph.Connect(sitPlayable, 0, mixer, 0);
        playableGraph.Connect(runPlayable, 0, mixer, 1);
        playableGraph.Connect(attackPlayable, 0, mixer, 2);

        mixer.SetInputWeight(0, 1f);
        mixer.SetInputWeight(1, 0f);
        mixer.SetInputWeight(2, 0f);

        playableGraph.Play();
    }

    void FindActualCrusader()
    {
        if (target == null)
        {
            crusader_movement found = (crusader_movement)FindFirstObjectByType(typeof(crusader_movement));
            if (found != null) target = found.transform;
        }
        if (target == null) return;

        crusader_movement mover = (crusader_movement)target.GetComponentInChildren(typeof(crusader_movement));
        if (mover != null) { actualCrusaderBody = mover.transform; return; }
        CharacterController cc = (CharacterController)target.GetComponentInChildren(typeof(CharacterController));
        actualCrusaderBody = cc != null ? cc.transform : target;
    }

    Transform FindNearestGroundEnemy(float range)
    {
        if (actualCrusaderBody == null) return null;
        RaptorHostileAI[] enemies = (RaptorHostileAI[])FindObjectsByType(typeof(RaptorHostileAI), FindObjectsSortMode.None);
        Transform best = null;
        float minDist = range;

        for (int i = 0; i != enemies.Length; i++)
        {
            RaptorHostileAI ai = enemies[i];
            if (ai == null || !ai.gameObject.activeInHierarchy || ai.IsDead()) continue;

            float d = Vector3.Distance(actualCrusaderBody.position, ai.transform.position);
            if (d <= minDist)
            {
                minDist = d;
                best = ai.transform;
            }
        }
        return best;
    }

    // cutscene / mounted-combat control: 0 sit, 1 run, 2 attack
    [HideInInspector] public bool scripted; int lastPose = -1;
    public void ScriptedAnim(int pose)
    {
        if (!mixer.IsValid()) return;
        for (int i = 0; i < 3; i++) mixer.SetInputWeight(i, i == pose ? 1f : 0f);
        if (pose == 2 && lastPose != 2) attackPlayable.SetTime(0);
        if (pose == 1) runPlayable.SetSpeed(runAnimSpeed);
        if (runClip != null && runClip.length > 0.05f && runPlayable.GetTime() >= runClip.length) runPlayable.SetTime(runPlayable.GetTime() - runClip.length);
        lastPose = pose;
    }

    void LateUpdate()
    {
        if (scripted) return;
        if (actualCrusaderBody == null)
        {
            FindActualCrusader();
            if (actualCrusaderBody == null) return;
        }

        if (attackCooldown > 0f) attackCooldown -= Time.deltaTime;

        // Check 25m warning range and 20m engage range
        Transform warnGround = FindNearestGroundEnemy(warningRange);
        GameObject warnDragon = DragonCombatSystem.Instance != null ? DragonCombatSystem.Instance.GetNearestDragon(warningRange) : null;
        enemyInWarningRange = (warnGround != null || warnDragon != null);

        Transform engageGround = FindNearestGroundEnemy(engagePromptRange);
        GameObject engageDragon = DragonCombatSystem.Instance != null ? DragonCombatSystem.Instance.GetNearestDragon(engagePromptRange) : null;
        enemyInEngageRange = (engageGround != null || engageDragon != null);

        // Press [V] within 20m to send Wolf into battle
        if (((Keyboard.current != null && Keyboard.current.vKey.wasPressedThisFrame) || (Gamepad.current != null && Gamepad.current.dpad.up.wasPressedThisFrame) || CoWVR.SendWolf) && enemyInEngageRange)
        {
            if (engageGround != null)
            {
                currentGroundEnemy = engageGround;
                currentDragonEnemy = null;
            }
            else if (engageDragon != null)
            {
                currentDragonEnemy = engageDragon;
                currentGroundEnemy = null;
            }
        }

        if (currentGroundEnemy != null)
        {
            RaptorHostileAI ai = (RaptorHostileAI)currentGroundEnemy.GetComponent(typeof(RaptorHostileAI));
            if (!currentGroundEnemy.gameObject.activeInHierarchy || (ai != null && ai.IsDead()))
                currentGroundEnemy = null;
            else
                engagedGroundEnemy = ai;
        }
        else
        {
            engagedGroundEnemy = null;
        }

        isEngagingEnemy = (currentGroundEnemy != null || currentDragonEnemy != null);

        if (isEngagingEnemy)
        {
            HandleWolfAttackBehavior();
        }
        else
        {
            isAttacking = false;
            HandleCompanionFollow();
        }

        SnapToGround();
        UpdateMixerWeights();
    }

    void HandleWolfAttackBehavior()
    {
        Vector3 targetPos = currentGroundEnemy != null ? currentGroundEnemy.position : currentDragonEnemy.transform.position;
        Vector3 flatWolf = new Vector3(transform.position.x, 0f, transform.position.z);
        Vector3 flatEnemy = new Vector3(targetPos.x, 0f, targetPos.z);
        float dist = Vector3.Distance(flatWolf, flatEnemy);

        Vector3 dir = (flatEnemy - flatWolf).normalized;
        if (dir.sqrMagnitude > 0.001f)
            transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(dir), rotationSpeed * Time.deltaTime);

        if (dist > biteDistance)
        {
            isRunning = true;
            isAttacking = false;
            Vector3 next = Vector3.MoveTowards(flatWolf, flatEnemy, attackChargeSpeed * Time.deltaTime);
            transform.position = new Vector3(next.x, transform.position.y, next.z);
        }
        else
        {
            isRunning = false;
            if (!isAttacking && attackCooldown <= 0f)
            {
                isAttacking = true;
                attackTimer = (attackClip != null && attackClip.length > 0.1f) ? attackClip.length : 0.8f;
                if (attackPlayable.IsValid()) attackPlayable.SetTime(0.0);
            }

            if (isAttacking)
            {
                attackTimer -= Time.deltaTime;
                if (attackTimer <= 0f)
                {
                    isAttacking = false;
                    attackCooldown = 0.75f;

                    if (currentGroundEnemy != null)
                    {
                        RaptorHostileAI ai = (RaptorHostileAI)currentGroundEnemy.GetComponent(typeof(RaptorHostileAI));
                        if (ai != null) ai.TakeDamage(wolfBiteDamage);
                    }
                    else if (currentDragonEnemy != null && DragonCombatSystem.Instance != null)
                    {
                        DragonCombatSystem.Instance.CollapseDragon(currentDragonEnemy);
                        currentDragonEnemy = null;
                    }
                }
            }
        }
    }

    void HandleCompanionFollow()
    {
        Vector3 desiredSpot = actualCrusaderBody.position + actualCrusaderBody.TransformDirection(sideOffset);
        Vector3 flatWolfPos = new Vector3(transform.position.x, 0f, transform.position.z);
        Vector3 flatDesiredSpot = new Vector3(desiredSpot.x, 0f, desiredSpot.z);
        float distanceToSpot = Vector3.Distance(flatWolfPos, flatDesiredSpot);

        if (!isRunning && distanceToSpot > 0.65f) isRunning = true;
        else if (isRunning && distanceToSpot < 0.20f) isRunning = false;

        if (isRunning)
        {
            Vector3 direction = (flatDesiredSpot - flatWolfPos).normalized;
            if (direction.sqrMagnitude > 0.001f)
                transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(direction), rotationSpeed * Time.deltaTime);

            float currentSpeed = distanceToSpot > 2.5f ? moveSpeed * 1.25f : moveSpeed;
            Vector3 nextPos = Vector3.MoveTowards(flatWolfPos, flatDesiredSpot, currentSpeed * Time.deltaTime);
            transform.position = new Vector3(nextPos.x, transform.position.y, nextPos.z);
        }
        else
        {
            transform.rotation = Quaternion.Slerp(transform.rotation, actualCrusaderBody.rotation, rotationSpeed * 0.75f * Time.deltaTime);
        }
    }

    void UpdateMixerWeights()
    {
        if (!playableGraph.IsValid()) return;

        float sitW = (!isRunning && !isAttacking) ? 1f : 0f;
        float runW = (isRunning && !isAttacking) ? 1f : 0f;
        float atkW = isAttacking ? 1f : 0f;

        mixer.SetInputWeight(0, Mathf.MoveTowards(mixer.GetInputWeight(0), sitW, 8f * Time.deltaTime));
        mixer.SetInputWeight(1, Mathf.MoveTowards(mixer.GetInputWeight(1), runW, 8f * Time.deltaTime));
        mixer.SetInputWeight(2, Mathf.MoveTowards(mixer.GetInputWeight(2), atkW, 10f * Time.deltaTime));

        runPlayable.SetSpeed(runAnimSpeed);

        if (runClip != null && runClip.length > 0.05f && runPlayable.GetTime() >= runClip.length)
            runPlayable.SetTime(runPlayable.GetTime() - runClip.length);
        if (sitClip != null && sitClip.length > 0.05f && sitPlayable.GetTime() >= sitClip.length)
            sitPlayable.SetTime(sitPlayable.GetTime() - sitClip.length);
    }

    void SnapToGround()
    {
        Vector3 rayOrigin = new Vector3(transform.position.x, transform.position.y + 50f, transform.position.z);
        RaycastHit[] hits = Physics.RaycastAll(rayOrigin, Vector3.down, 200f, ~0, QueryTriggerInteraction.Ignore);

        float highestGroundY = float.MinValue;
        bool foundGround = false;

        for (int i = 0; i != hits.Length; i++)
        {
            RaycastHit hit = hits[i];
            if (hit.transform == transform || hit.transform.IsChildOf(transform)) continue;
            if (target != null && (hit.transform == target || hit.transform.IsChildOf(target))) continue;
            if (actualCrusaderBody != null && (hit.transform == actualCrusaderBody || hit.transform.IsChildOf(actualCrusaderBody))) continue;

            if (hit.point.y > highestGroundY)
            {
                highestGroundY = hit.point.y;
                foundGround = true;
            }
        }

        if (foundGround)
            transform.position = new Vector3(transform.position.x, highestGroundY + groundHeightOffset, transform.position.z);
    }

    void OnGUI()
    {
        if (!enemyInWarningRange && !isEngagingEnemy) return;

        GUIStyle boxStyle = new GUIStyle(GUI.skin.box);
        boxStyle.normal.background = promptBoxTex;

        GUIStyle labelStyle = new GUIStyle(GUI.skin.label);
        labelStyle.richText = true;
        labelStyle.fontSize = 24;
        labelStyle.fontStyle = FontStyle.Bold;
        labelStyle.alignment = TextAnchor.MiddleCenter;
        labelStyle.normal.textColor = Color.white;

        float width = 620f;
        float height = 66f;
        float x = (Screen.width - width) * 0.5f;
        float y = Screen.height - 115f;

        GUI.Box(new Rect(x, y, width, height), "", boxStyle);

        string text;
        if (isEngagingEnemy)
            text = "<color=#00FF88>Wolf Companion Engaging Hostile!</color>";
        else if (enemyInEngageRange)
            text = "<color=#FF5555>Hostile Detected!</color>  <color=#FFD700>[V] Engage Wolf Companion</color>";
        else
            text = "<color=#FF9900>WARNING: Hostile Approaching (Within 25m)!</color>";

        GUI.Label(new Rect(x, y, width, height), text, labelStyle);
    }

    void OnDestroy()
    {
        if (playableGraph.IsValid()) playableGraph.Destroy();
    }
}
