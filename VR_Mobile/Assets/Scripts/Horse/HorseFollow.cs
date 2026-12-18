using UnityEngine;

// Companion horse: trails the knight, walking/trotting/galloping depending on distance.
// Animator float "Speed" (m/s) drives an idle -> walk -> trot -> gallop blend tree.
[RequireComponent(typeof(Animator))]
public class HorseFollow : MonoBehaviour
{
    public Transform target;
    public Vector3 offset = new Vector3(-2.2f, 0f, -2.5f);   // behind-left of the rider
    public float walkSpeed = 1.8f, trotSpeed = 4f, gallopSpeed = 8f;
    public float stopDistance = 1.2f, turnSpeed = 180f, accel = 4f;
    public LayerMask groundMask = ~0;

    Animator anim; float speed;

    void Awake() { anim = GetComponent<Animator>(); anim.applyRootMotion = false; }

    [Header("Riding")]
    public bool ridden;
    public KnightInput rider;
    public ThirdPersonCamera riderCam;

    // Player steering while mounted: camera-relative, walk / trot / gallop (Shift)
    void Ridden()
    {
        var m = rider.Move;
        float yaw = riderCam ? riderCam.Yaw : transform.eulerAngles.y;
        var wish = Quaternion.Euler(0, yaw, 0) * new Vector3(m.x, 0, m.y);
        float want = m.magnitude < 0.1f ? 0f : rider.Sprint ? gallopSpeed : m.magnitude > 0.6f ? trotSpeed : walkSpeed;
        speed = Mathf.MoveTowards(speed, want, accel * 1.5f * Time.deltaTime);
        if (wish.sqrMagnitude > 0.01f)
            transform.rotation = Quaternion.RotateTowards(transform.rotation, Quaternion.LookRotation(wish), turnSpeed * 0.7f * Time.deltaTime);
        transform.position += transform.forward * speed * Time.deltaTime;
        if (Physics.Raycast(transform.position + Vector3.up * 3f, Vector3.down, out var hit, 10f, groundMask, QueryTriggerInteraction.Ignore)
            && !hit.transform.IsChildOf(transform) && (!target || !hit.transform.IsChildOf(target)))
            transform.position = new Vector3(transform.position.x, hit.point.y, transform.position.z);
        anim.SetFloat("Speed", speed);
    }

    void Update()
    {
        if (ridden && rider) { Ridden(); return; }
        if (!target) return;
        var goal = target.TransformPoint(offset);
        var to = goal - transform.position; to.y = 0f;
        float dist = to.magnitude;
        float want = dist < stopDistance ? 0f : dist < 4f ? walkSpeed : dist < 10f ? trotSpeed : gallopSpeed;
        speed = Mathf.MoveTowards(speed, want, accel * Time.deltaTime);

        var face = dist > stopDistance ? to : target.forward;
        if (face.sqrMagnitude > 0.01f)
            transform.rotation = Quaternion.RotateTowards(transform.rotation, Quaternion.LookRotation(face), turnSpeed * Time.deltaTime);
        transform.position += transform.forward * speed * Time.deltaTime;

        // Stick to the ground (terrain or meshes)
        if (Physics.Raycast(transform.position + Vector3.up * 3f, Vector3.down, out var hit, 10f, groundMask, QueryTriggerInteraction.Ignore)
            && !hit.transform.IsChildOf(transform) && !hit.transform.IsChildOf(target))
            transform.position = new Vector3(transform.position.x, hit.point.y, transform.position.z);

        anim.SetFloat("Speed", speed);
    }
}
