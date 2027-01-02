using UnityEngine;

/// <summary>Local wyvern mount: 3D locomotion without walk-mesh gravity or ground snap.</summary>
public static class PlayerWyvernFlightMovement
{
    public static bool IsLocalWyvernFlightActive()
    {
        PlayerEntity local = DomainPacketServices.LocalPlayer;
        StriderRideService ride = AnimationPacketServices.StriderRide;
        return local != null && ride != null && ride.IsWyvernRiding(local);
    }

    public static bool ExemptEntityFromWalkGroundClamp(Entity entity)
    {
        StriderRideService ride = AnimationPacketServices.StriderRide;
        return entity != null && ride != null && ride.IsWyvernRiding(entity);
    }

    public static Vector3 PlanarVelocityToward(Vector3 from, Vector3 to, float speed)
    {
        Vector3 delta = to - from;
        delta.y = 0f;
        if (delta.sqrMagnitude < 0.0001f)
            return Vector3.zero;
        return delta.normalized * speed;
    }

    public static Vector3 BlendVerticalApproach(Vector3 velocity, Vector3 from, Vector3 to, float speed, float deltaTime)
    {
        float dy = to.y - from.y;
        if (Mathf.Abs(dy) < 0.0001f)
            return velocity;

        float step = speed * deltaTime;
        if (Mathf.Abs(dy) < step)
            velocity.y = dy / Mathf.Max(deltaTime, 0.0001f);
        else
            velocity.y = Mathf.Sign(dy) * speed;
        return velocity;
    }

    public static bool SkipGeodataPathPrediction => IsLocalWyvernFlightActive();
}