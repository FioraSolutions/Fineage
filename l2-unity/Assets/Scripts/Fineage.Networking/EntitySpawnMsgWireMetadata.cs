using Fineage.Net.Contract;

/// <summary>
/// Non-wire decode metadata on <see cref="EntitySpawnMsg"/> must survive any manual copy into a fresh instance.
/// </summary>
public static class EntitySpawnMsgWireMetadata
{
    public static void CopyFrom(EntitySpawnMsg source, EntitySpawnMsg destination)
    {
        if (source == null || destination == null)
            return;
        destination.CurHpPresent = source.CurHpPresent;
    }
}