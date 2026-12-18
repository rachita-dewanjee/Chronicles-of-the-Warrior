using UnityEngine;
using UnityEngine.InputSystem;

[RequireComponent(typeof(CharacterController))]
[RequireComponent(typeof(Animator))]
[RequireComponent(typeof(AudioSource))]
public class crusader_movement : MonoBehaviour
{
    [Header("Movement Settings")]
    public float walkSpeed = 3.5f;
    public float rotationSpeed = 720.0f;

    [Header("Animation Speed Settings")]
    [Range(0.1f, 2.0f)] public float walkAnimationSpeed = 0.45f;
    [Range(0.1f, 2.0f)] public float idleAnimationSpeed = 0.8f;

    [Header("Revenge Factor Mechanics")]
    public bool revengeModeActive = false;
    [Range(0f, 100f)] public float revengeMeter = 0f;
    public float revengeDuration = 8.0f;
    public float revengeAttackMultiplier = 2.2f;

    [Header("Audio SFX Clips")]
    public AudioClip walkSound;
    public AudioClip attackSound;
    public AudioClip revengeActivateSound;

    // Hardcoded attack strike speed = 4.0f
    private const float HARDCODED_ATTACK_SPEED = 4.0f;

    private CharacterController controller;
    private Animator animator;
    private AudioSource audioSource;
    private Transform activeCamera;

    private string idleState = "Idle";
    private string walkState = "Walk";
    private string attack1State = "Attack";
    private string attack2State = "attack2";
    private string attack3State = "attack3";

    private bool attackActive = false;
    private string currentActiveAttackClip = "";
    private float attackWindowTimer = 0f;
    private float maxAttackDuration = 1.6f;
    private float revengeTimer = 0f;
    private int pendingAttackType = 1; // 1 = Fire+Smoke+Sparks (Ctrl), 2 = Yellow Glow+Smoke+Sparks (Shift)

    void Start()
    {
        controller = (CharacterController)GetComponent(typeof(CharacterController));
        animator = (Animator)GetComponent(typeof(Animator));
        audioSource = (AudioSource)GetComponent(typeof(AudioSource));

        Camera sceneCam = (Camera)FindFirstObjectByType(typeof(Camera));
        if (sceneCam != null) activeCamera = sceneCam.transform;

        if (animator != null) animator.applyRootMotion = false;
    }

    void Update()
    {
        if (Keyboard.current == null || Mouse.current == null) return;

        if (Keyboard.current.rKey.wasPressedThisFrame && !revengeModeActive)
            revengeMeter = 100f;

        if (Keyboard.current.qKey.wasPressedThisFrame && revengeMeter >= 100f && !revengeModeActive)
            ActivateRevengeOverdrive();

        if (revengeModeActive)
        {
            revengeTimer -= Time.deltaTime;
            revengeMeter = (revengeTimer / revengeDuration) * 100f;
            if (revengeTimer <= 0f)
                DeactivateRevengeOverdrive();
        }

        if (!attackActive)
        {
            // Left/Right Control -> Fire + Smoke + Sparks (after animation finishes)
            if (Keyboard.current.leftCtrlKey.wasPressedThisFrame || Keyboard.current.rightCtrlKey.wasPressedThisFrame)
                TriggerSpecificAttack(attack1State, 1);
            // Left/Right Shift -> Immersive Yellow Glow + Smoke + Sparks (after animation finishes)
            else if (Keyboard.current.leftShiftKey.wasPressedThisFrame || Keyboard.current.rightShiftKey.wasPressedThisFrame)
                TriggerSpecificAttack(attack2State, 2);
            // E key -> Standard sword combo
            else if (Keyboard.current.eKey.wasPressedThisFrame)
                TriggerSpecificAttack(attack3State, 1);
        }

        if (attackActive)
        {
            attackWindowTimer += Time.deltaTime;
            AnimatorStateInfo stateInfo = animator != null ? animator.GetCurrentAnimatorStateInfo(0) : default;
            bool clipFinished = stateInfo.IsName(currentActiveAttackClip) && stateInfo.normalizedTime >= 0.94f;

            if (clipFinished || attackWindowTimer >= maxAttackDuration)
            {
                if (DragonCombatSystem.Instance != null && !DragonCombatSystem.Instance.isFPVGunMode)
                {
                    DragonCombatSystem.Instance.ReleaseCrusaderAttackAfterAnimation(pendingAttackType);
                }

                ExitAttackCycle();
            }
            else
            {
                controller.Move(new Vector3(0f, -9.81f, 0f) * Time.deltaTime);
                return;
            }
        }

        HandleMovementInput();
    }

    void ActivateRevengeOverdrive()
    {
        revengeModeActive = true;
        revengeTimer = revengeDuration;
        walkSpeed *= 1.5f;

        if (audioSource != null && revengeActivateSound != null)
            audioSource.PlayOneShot(revengeActivateSound, 1.0f);
    }

    void DeactivateRevengeOverdrive()
    {
        revengeModeActive = false;
        revengeMeter = 0f;
        walkSpeed /= 1.5f;
    }

    public void TakeDamageFromEnemy(float damageAmount)
    {
        if (!revengeModeActive)
            revengeMeter = Mathf.Clamp(revengeMeter + (damageAmount * 2f), 0f, 100f);
    }

    void TriggerSpecificAttack(string targetAttackState, int attackType)
    {
        attackActive = true;
        currentActiveAttackClip = targetAttackState;
        attackWindowTimer = 0f;
        pendingAttackType = attackType;

        if (animator != null && animator.isActiveAndEnabled && animator.runtimeAnimatorController != null)
        {
            animator.speed = revengeModeActive ? HARDCODED_ATTACK_SPEED * revengeAttackMultiplier : HARDCODED_ATTACK_SPEED;
            animator.CrossFadeInFixedTime(targetAttackState, 0.04f);
        }

        if (audioSource != null && attackSound != null)
        {
            audioSource.pitch = revengeModeActive ? 1.3f : 1.0f;
            audioSource.PlayOneShot(attackSound, 0.7f);
            audioSource.pitch = 1.0f;
        }
    }

    void ExitAttackCycle()
    {
        attackActive = false;
        currentActiveAttackClip = "";
        attackWindowTimer = 0f;

        if (animator != null && animator.isActiveAndEnabled && animator.runtimeAnimatorController != null)
        {
            animator.speed = idleAnimationSpeed;
            animator.CrossFadeInFixedTime(idleState, 0.15f);
        }
    }

    void HandleMovementInput()
    {
        float moveX = 0f;
        float moveZ = 0f;

        if (Keyboard.current.wKey.isPressed || Keyboard.current.upArrowKey.isPressed) moveZ = 1f;
        if (Keyboard.current.sKey.isPressed || Keyboard.current.downArrowKey.isPressed) moveZ = -1f;
        if (Keyboard.current.aKey.isPressed || Keyboard.current.leftArrowKey.isPressed) moveX = -1f;
        if (Keyboard.current.dKey.isPressed || Keyboard.current.rightArrowKey.isPressed) moveX = 1f;

        Vector3 rawInput = new Vector3(moveX, 0f, moveZ).normalized;
        Vector3 targetDirection = Vector3.zero;

        if (rawInput.sqrMagnitude > 0.01f)
        {
            if (activeCamera != null)
            {
                Vector3 forward = activeCamera.forward;
                Vector3 right = activeCamera.right;
                forward.y = 0f; right.y = 0f;
                forward.Normalize(); right.Normalize();
                targetDirection = (forward * rawInput.z) + (right * rawInput.x);
            }
            else
            {
                targetDirection = rawInput;
            }

            float targetAngle = Mathf.Atan2(targetDirection.x, targetDirection.z) * Mathf.Rad2Deg;
            float smoothAngle = Mathf.MoveTowardsAngle(transform.eulerAngles.y, targetAngle, rotationSpeed * Time.deltaTime);
            transform.rotation = Quaternion.Euler(0f, smoothAngle, 0f);
        }

        controller.Move(targetDirection * walkSpeed * Time.deltaTime);

        if (animator != null && animator.isActiveAndEnabled && animator.runtimeAnimatorController != null)
        {
            AnimatorStateInfo currentState = animator.GetCurrentAnimatorStateInfo(0);

            if (rawInput.sqrMagnitude > 0.01f)
            {
                animator.speed = walkAnimationSpeed;
                if (!currentState.IsName(walkState) && !animator.IsInTransition(0))
                    animator.CrossFadeInFixedTime(walkState, 0.2f);

                if (audioSource != null && walkSound != null && !audioSource.isPlaying)
                {
                    audioSource.clip = walkSound;
                    audioSource.loop = true;
                    audioSource.volume = 0.4f;
                    audioSource.Play();
                }
            }
            else
            {
                animator.speed = idleAnimationSpeed;
                if (!currentState.IsName(idleState) && !animator.IsInTransition(0))
                    animator.CrossFadeInFixedTime(idleState, 0.2f);

                if (audioSource != null && audioSource.clip == walkSound)
                    audioSource.Stop();
            }
        }

        controller.Move(new Vector3(0f, -9.81f, 0f) * Time.deltaTime);
    }
}
