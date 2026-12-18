using UnityEngine;

// Simple target for testing combat: shakes when hit and resets instead of dying.
public class TrainingDummy : MonoBehaviour, IDamageable
{
    public float maxHealth = 300f;
    float health; Vector3 basePos; float wobble;
    public bool IsDead => false;

    void Awake() { health = maxHealth; basePos = transform.position; }

    public bool TakeHit(float damage, Vector3 hitPoint, Transform attacker)
    {
        health -= damage;
        if (health <= 0f) health = maxHealth;
        wobble = 1f;
        Debug.Log($"{name} hit for {damage} ({health}/{maxHealth})");
        return true;
    }

    void Update()
    {
        if (wobble <= 0f) return;
        wobble = Mathf.Max(0f, wobble - Time.deltaTime * 3f);
        transform.position = wobble > 0f ? basePos + Random.insideUnitSphere * 0.04f * wobble : basePos;
    }
}
