/// <summary>
/// Server gait flag <see cref="EntityIdentity.InWater"/> and Mobius inside-zone grounding (water = 1, flying = 2).
/// </summary>
public static class PawnInWaterAuthority
{
    public static void ApplyInWater(Entity entity, bool inWater)
    {
        if (entity?.Identity == null)
            return;

        EntityIdentity id = entity.Identity;
        bool changed = id.InWater != inWater;
        id.InWater = inWater;
        id.InsideZone = inWater
            ? (byte)1
            : id.ServerReportsFlying ? (byte)2 : (byte)0;

        if (!changed)
            return;

        LocalPlayerEnvironmentState.NotifyInWater(entity, inWater);
        PawnInWaterLocomotion.RefreshPose(entity);
    }
}