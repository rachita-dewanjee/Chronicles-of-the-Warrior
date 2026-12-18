using UnityEngine;

public class EnvironmentPortal : MonoBehaviour
{
    [Header("Destination Settings")]
    public Transform destinationPoint; // Empty GameObject marking where to land
    public Vector3 wolfSpawnOffset = new Vector3(-2f, 0f, -2f);

    [Header("Characters to Teleport")]
    public Transform crusader; // Drag Crusader tank_prefab here
    public Transform wolf;     // Drag Wolf_URP here

    private static float lastTeleportTime = -5f;
    private float cooldown = 1.5f; // Prevents instant bounce-back loops

    private void OnTriggerEnter(Collider other)
    {
        // Check if enough time has passed since last teleport
        if (Time.time - lastTeleportTime < cooldown) return;

        // Check if the object entering the portal is the Crusader (or a child collider of it)
        if (crusader != null && (other.transform == crusader || other.transform.IsChildOf(crusader)))
        {
            TeleportBoth();
        }
    }

    void TeleportBoth()
    {
        if (destinationPoint == null) return;

        lastTeleportTime = Time.time;

        // Temporarily disable CharacterController if the Crusader uses one (required in Unity to teleport)
        CharacterController cc = crusader.GetComponent<CharacterController>();
        if (cc != null) cc.enabled = false;

        // Move Crusader to destination
        crusader.position = destinationPoint.position;
        crusader.rotation = destinationPoint.rotation;

        if (cc != null) cc.enabled = true;

        // Move Wolf right beside the Crusader
        if (wolf != null)
        {
            wolf.position = destinationPoint.position + destinationPoint.TransformDirection(wolfSpawnOffset);
            wolf.rotation = destinationPoint.rotation;
        }
    }
}
