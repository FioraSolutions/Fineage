using System;
using UnityEngine;

public interface IProjectileManager
{
    public int LaunchProjectile(
        int casterObjectId,
        ulong castGeneration,
        GameObject readyProjectile,
        Vector3 startPos,
        Transform target,
        ProjectileData settings = null,
        float offset = 0.3f);
    public void StopProjectile(int projectileId);
    public void StopAllProjectilesForAttacker(int attackerEntityId);
    public bool HasInboundToward(Entity target);
    public event Action<GameObject, Transform, Vector3, Vector3, int> OnHitMonster;
    public event Action<GameObject, Transform, Vector3, Vector3, int> OnHitEffectProjectile;
    public event Action<Transform , Transform, Vector3, Vector3> OnHitCollider;
}
