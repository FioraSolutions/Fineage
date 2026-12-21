/// <summary>
/// Applies Interlude StatusUpdate social ids: PVP_FLAG (0x1a) and KARMA (0x1b).
/// Mobius drives PvP blink via flag values 0/1/2 — the client must not infer timers locally.
/// </summary>
public static class StatusUpdateSocialAttributes
{
    public static bool TryApply(Status status, Stats stats, int attributeId, int value)
    {
        switch ((StatusUpdate.AttributeType)attributeId)
        {
            case StatusUpdate.AttributeType.PVP_FLAG:
                if (status is PlayerStatus playerStatus)
                {
                    playerStatus.PvpFlag = value;
                    return true;
                }
                return false;
            case StatusUpdate.AttributeType.KARMA:
                if (stats is PlayerStats playerStats)
                {
                    playerStats.Karma = value;
                    return true;
                }
                return false;
            default:
                return false;
        }
    }
}