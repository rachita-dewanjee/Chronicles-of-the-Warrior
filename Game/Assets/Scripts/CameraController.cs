using UnityEngine;
using UnityEngine.InputSystem;

public class CameraController : MonoBehaviour
{
    [Header("Target Tracking")]
    public Transform target; 

    [Header("Locked Over-The-Shoulder Framing")]
    // FIXED: Z set to -2.2f to pull the camera further back from the character mesh cleanly
    public Vector3 shoulderOffset = new Vector3(0.45f, 1.45f, -2.2f); 
    public float pitchMin = -30f;
    public float pitchMax = 60f;

    [Header("Look Settings")]
    public float mouseSensitivityX = 15.0f; 
    public float mouseSensitivityY = 15.0f;

    [Header("Slow Walk Sway Settings")]
    public float swayFrequency = 2.0f;   
    public float swayAmplitude = 0.04f;  

    private float currentYaw;
    private float currentPitch;
    private float distanceTraveledEvaluator = 0f;
    private Vector3 lastPlayerPosition;

    void Start()
    {
        Cursor.lockState = CursorLockMode.Locked;
        Cursor.visible = false;

        if (target != null)
        {
            Vector3 angles = transform.eulerAngles;
            currentYaw = angles.y;
            currentPitch = angles.x;
            lastPlayerPosition = target.position;
        }
    }

    void LateUpdate()
    {
        if (target == null || Mouse.current == null) return;

        // 1. Process Mouse Gaze Rotation
        Vector2 mouseDelta = Mouse.current.delta.ReadValue();
        currentYaw += mouseDelta.x * mouseSensitivityX * Time.deltaTime;
        currentPitch -= mouseDelta.y * mouseSensitivityY * Time.deltaTime;
        currentPitch = Mathf.Clamp(currentPitch, pitchMin, pitchMax);

        Quaternion rotationMatrix = Quaternion.Euler(currentPitch, currentYaw, 0);
        
        // 2. Calculate Distance-Based Vertical Sway
        float horizontalDistanceMoved = Vector3.ProjectOnPlane(target.position - lastPlayerPosition, Vector3.up).magnitude;
        distanceTraveledEvaluator += horizontalDistanceMoved * swayFrequency;
        lastPlayerPosition = target.position;

        float slowVerticalSway = Mathf.Abs(Mathf.Sin(distanceTraveledEvaluator)) * swayAmplitude;

        // 3. Position Assignment (Pulled back framing)
        Vector3 dynamicOffset = shoulderOffset + new Vector3(0f, slowVerticalSway, 0f);
        Vector3 absoluteTargetPosition = target.position + (rotationMatrix * dynamicOffset);
        
        transform.position = absoluteTargetPosition;
        
        // 4. Force look alignment cleanly ahead past the helmet line
        transform.LookAt(target.position + (Vector3.up * 1.25f) + (rotationMatrix * Vector3.forward * 5f));
    }
}
