using UnityEngine;

/// <summary>
/// World/Entity-tied vector helpers. Cycle-safe conversions live on <see cref="VectorUtils"/>.
/// </summary>
public static class VectorWorldUtils
{
    static float _verticalVelocity;
    const float Gravity = 28f;

    public static Vector3 ApplyGravityGround(Vector3 position, float elapsedTime)
    {
        RaycastHit hit = default;
        World world = WorldApplyPacketServices.GameWorld ?? GamePacketServices.GameWorld;
        int groundMask = world != null ? world.GroundMask : 0;
        bool isGrounded = groundMask != 0 &&
            Physics.Raycast(position, Vector3.down, out hit, Mathf.Infinity, groundMask);

        if (isGrounded)
        {
            position.y = hit.point.y;
            _verticalVelocity = 0;
        }
        else
        {
            _verticalVelocity -= Gravity * elapsedTime;
            position.y += _verticalVelocity * elapsedTime;
        }

        if (isGrounded && position.y < hit.point.y)
        {
            position.y = hit.point.y;
            _verticalVelocity = 0;
        }

        return position;
    }

    /// <summary>
    /// World aim point on <paramref name="target"/> (capsule centre height) for magic bolts and homing shots.
    /// </summary>
    public static Vector3 ResolveAimPoint(Vector3 attackerWorld, Transform target) => GetCollision(attackerWorld, target);

    public static Vector3 GetCollision(Vector3 attacker, Transform target)
    {
        if (target == null)
            return attacker;

        float aimHeight = AimHeightMeters(target);
        float distanceToAttacker = Vector3.Distance(attacker, target.position);

        if (distanceToAttacker < 5.0f)
            return target.position + Vector3.up * aimHeight;

        var heading = attacker - target.position;
        float angle = Vector3.Angle(heading, target.forward);
        Vector3 direction = Quaternion.Euler(0, angle, 0) * target.forward;
        return target.position + direction * 0.15f + Vector3.up * aimHeight;
    }

    /// <summary>
    /// Impact-facing for skill projectile hits: flight vector first, then flat caster→target, then forward.
    /// </summary>
    public static Vector3 ResolveImpactDirection(
        Vector3 projectileStart,
        Vector3 hitPoint,
        Vector3 casterWorld,
        Vector3 targetWorld,
        Vector3 flightDirectionHint)
    {
        Vector3 flight = flightDirectionHint;
        if (flight.sqrMagnitude < 0.0001f)
            flight = hitPoint - projectileStart;
        flight.y = 0f;
        if (flight.sqrMagnitude > 0.0001f)
            return flight.normalized;

        Vector3 casterToTarget = targetWorld - casterWorld;
        casterToTarget.y = 0f;
        if (casterToTarget.sqrMagnitude > 0.0001f)
            return casterToTarget.normalized;

        Vector3 casterToHit = hitPoint - casterWorld;
        casterToHit.y = 0f;
        if (casterToHit.sqrMagnitude > 0.0001f)
            return casterToHit.normalized;

        return Vector3.forward;
    }

    static float AimHeightMeters(Transform target)
    {
        Entity entity = target != null ? target.GetComponent<Entity>() : null;
        // Same retail cylinder center the skill hit effects (ta) are anchored on.
        if (entity != null && RetailPawnCylinder.TryGet(entity, target, out _, out float retailHalfHeight, out _))
            return retailHalfHeight;

        float raw = entity != null && entity.Appearance != null
            ? entity.Appearance.CollisionHeight
            : 0f;
        float centre = L2NameplateAnchor.CollisionHeightToUnityMeters(raw);
        if (centre > 0.0001f)
            return centre;

        CharacterController controller = target.GetComponentInChildren<CharacterController>(true);
        if (controller != null && controller.height > 0.01f)
            return controller.height * 0.5f;

        return L2NameplateAnchor.DefaultCollisionHeightMeters;
    }
}