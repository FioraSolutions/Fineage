/// <summary>
/// Local-player environment flags consumed by ambient audio and similar owner-only systems.
/// </summary>
public static class LocalPlayerEnvironmentState
{
    public static bool IsLocalUnderwater { get; private set; }

    public static void NotifyInWater(Entity entity, bool inWater)
    {
        if (entity is not PlayerEntity)
            return;
        IsLocalUnderwater = inWater;
    }
}