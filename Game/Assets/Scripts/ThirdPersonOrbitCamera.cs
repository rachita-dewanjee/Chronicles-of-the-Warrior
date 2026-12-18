using UnityEngine;
using UnityEngine.InputSystem;

public class ThirdPersonOrbitCamera : MonoBehaviour
{
    [Header("Target Tracking")]
    public Transform target; // Drag Crusader tank_prefab here

    [Header("Wide Duo Framing (Crusader + Wolf Always in Frame)")]
    public Vector3 idleShoulderOffset = new Vector3(0.85f, 1.85f, -5.0f);    // Comfortable duo framing when standing
    public Vector3 movingShoulderOffset = new Vector3(0.95f, 2.35f, -7.6f);  // Wide pan-out while running so wolf stays in frame
    public Vector3 lookTargetOffset = new Vector3(0.55f, 0.95f, 0f);
    public float panSmoothSpeed = 4.0f;
    public float pitchMin = -25f;
    public float pitchMax = 60f;

    [Header("Mouse Look Settings (New Input System)")]
    public float mouseSensitivityX = 15.0f;
    public float mouseSensitivityY = 15.0f;
    public bool lockCursorOnPlay = true;

    [Header("Slow Walk Sway Settings")]
    public float swayFrequency = 2.0f;
    public float swayAmplitude = 0.03f;

    private Transform actualCrusaderTransform;
    private float currentYaw;
    private float currentPitch = 16f;
    private Vector3 currentOffset;
    private float distanceTraveledEvaluator = 0f;
    private Vector3 lastPlayerPosition;

    void Start()
    {
        FindCrusaderBody();
        currentOffset = idleShoulderOffset;

        if (lockCursorOnPlay)
        {
            Cursor.lockState = CursorLockMode.Locked;
            Cursor.visible = false;
        }

        if (actualCrusaderTransform != null)
        {
            currentYaw = actualCrusaderTransform.eulerAngles.y;
            lastPlayerPosition = actualCrusaderTransform.position;
            UpdateCameraTransform(0f);
        }
    }

    void FindCrusaderBody()
    {
        if (target == null) return;

        crusader_movement mover = (crusader_movement)target.GetComponentInChildren(typeof(crusader_movement));
        if (mover != null)
        {
            actualCrusaderTransform = mover.transform;
            return;
        }

        CharacterController cc = (CharacterController)target.GetComponentInChildren(typeof(CharacterController));
        if (cc != null)
        {
            actualCrusaderTransform = cc.transform;
            return;
        }

        actualCrusaderTransform = target;
    }

    void Update()
    {
        if (Keyboard.current == null || Mouse.current == null) return;

        if (Keyboard.current.escapeKey.wasPressedThisFrame)
        {
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
        }
        else if (lockCursorOnPlay && Mouse.current.leftButton.wasPressedThisFrame && Cursor.lockState != CursorLockMode.Locked)
        {
            Cursor.lockState = CursorLockMode.Locked;
            Cursor.visible = false;
        }
    }

    void LateUpdate()
    {
        if (actualCrusaderTransform == null)
        {
            FindCrusaderBody();
            if (actualCrusaderTransform == null) return;
        }

        if (Mouse.current == null) return;

        if (Cursor.lockState == CursorLockMode.Locked || Mouse.current.rightButton.isPressed)
        {
            Vector2 mouseDelta = Mouse.current.delta.ReadValue();
            currentYaw += mouseDelta.x * mouseSensitivityX * Time.deltaTime;
            currentPitch -= mouseDelta.y * mouseSensitivityY * Time.deltaTime;
            currentPitch = Mathf.Clamp(currentPitch, pitchMin, pitchMax);
        }

        float horizontalDistanceMoved = Vector3.ProjectOnPlane(actualCrusaderTransform.position - lastPlayerPosition, Vector3.up).magnitude;
        distanceTraveledEvaluator += horizontalDistanceMoved * swayFrequency;
        lastPlayerPosition = actualCrusaderTransform.position;

        bool isMoving = horizontalDistanceMoved > 0.002f;
        if (Keyboard.current != null)
        {
            isMoving = isMoving ||
                       Keyboard.current.wKey.isPressed || Keyboard.current.sKey.isPressed ||
                       Keyboard.current.aKey.isPressed || Keyboard.current.dKey.isPressed ||
                       Keyboard.current.upArrowKey.isPressed || Keyboard.current.downArrowKey.isPressed;
        }

        Vector3 targetOffset = isMoving ? movingShoulderOffset : idleShoulderOffset;
        currentOffset = Vector3.Lerp(currentOffset, targetOffset, panSmoothSpeed * Time.deltaTime);

        float slowVerticalSway = isMoving ? Mathf.Abs(Mathf.Sin(distanceTraveledEvaluator)) * swayAmplitude : 0f;

        UpdateCameraTransform(slowVerticalSway);
    }

    void UpdateCameraTransform(float verticalSway)
    {
        Quaternion rotationMatrix = Quaternion.Euler(currentPitch, currentYaw, 0f);
        Vector3 dynamicOffset = currentOffset + new Vector3(0f, verticalSway, 0f);
        Vector3 desiredPosition = actualCrusaderTransform.position + (rotationMatrix * dynamicOffset);

        Vector3 focusPivot = actualCrusaderTransform.position + (rotationMatrix * lookTargetOffset);
        Vector3 toCamera = desiredPosition - focusPivot;
        float maxDist = toCamera.magnitude;

        if (maxDist > 0.01f)
        {
            RaycastHit[] hits = Physics.SphereCastAll(focusPivot, 0.2f, toCamera.normalized, maxDist, ~0, QueryTriggerInteraction.Ignore);
            float safeDist = maxDist;
            foreach (RaycastHit hit in hits)
            {
                if (hit.transform == target || hit.transform.IsChildOf(target) ||
                    hit.transform == actualCrusaderTransform || hit.transform.IsChildOf(actualCrusaderTransform))
                    continue;

                if (hit.distance < safeDist)
                    safeDist = Mathf.Max(0.85f, hit.distance - 0.1f);
            }
            desiredPosition = focusPivot + toCamera.normalized * safeDist;
        }

        transform.position = desiredPosition;
        transform.LookAt(focusPivot + (rotationMatrix * Vector3.forward * 4.0f));
    }
}
