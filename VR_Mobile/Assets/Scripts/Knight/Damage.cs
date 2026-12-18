using UnityEngine;

public interface IDamageable
{
    // Returns true if the hit landed (not blocked / not invulnerable)
    bool TakeHit(float damage, Vector3 hitPoint, Transform attacker);
    bool IsDead { get; }
}
