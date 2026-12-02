/// <summary>
/// Summon npc ids. Wolf 12077 still falls back to the wild wolf mesh when its own row is missing.
/// </summary>
public static class PetVisuals
{
    public static int VisualNpcId(int petNpcId)
    {
        if (petNpcId == 12077)
        {
            FineageLog.Error(
                FineageLogCategory.World,
                "PetVisuals: summon npcId=12077 using stand-in wolf mesh 20120 — missing pet grp model");
            return 20120;
        }
        return petNpcId;
    }

    /// <summary>
    /// A summon is never a monster to click or attack. The spawn tail says it outright
    /// (<c>SummonState</c> is Mobius <c>Summon.getSummonType()</c>: 1 servitor, 2 pet), so that flag decides
    /// before any npc-id table does — servitor templates (Kat the Cat 14111, Shadow 14479, Feline Queen 14251, …)
    /// are ordinary NPC rows and were being treated as wild monsters.
    /// </summary>
    public static bool IsPet(bool owned, byte summonState, int npcId)
    {
        if (summonState != 0)
            return true;
        return IsPet(owned, npcId);
    }

    public static bool IsPet(bool owned, int npcId)
    {
        if (owned)
            return true;
        if (IsSummonNpc(npcId))
            return true;
        return VisualNpcId(npcId) != npcId;
    }

    public static bool IsSummonNpc(int npcId)
    {
        switch (npcId)
        {
            case 12077:
            case 12311:
            case 12312:
            case 12313:
            case 12526:
            case 12527:
            case 12528:
            case 12621:
            case 12780:
            case 12781:
            case 12782:
                return true;
            default:
                return false;
        }
    }
}
