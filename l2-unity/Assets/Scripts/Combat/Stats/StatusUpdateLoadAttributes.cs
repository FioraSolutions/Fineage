/// <summary>
/// Applies Interlude StatusUpdate inventory load ids: CUR_LOAD (0x0e) and MAX_LOAD (0x0f).
/// </summary>
public static class StatusUpdateLoadAttributes
{
    public static bool TryApply(Stats stats, int attributeId, int value)
    {
        if (stats is not PlayerStats playerStats)
            return false;

        switch ((StatusUpdate.AttributeType)attributeId)
        {
            case StatusUpdate.AttributeType.CUR_LOAD:
                playerStats.CurrWeight = value;
                return true;
            case StatusUpdate.AttributeType.MAX_LOAD:
                playerStats.MaxWeight = value;
                return true;
            default:
                return false;
        }
    }
}