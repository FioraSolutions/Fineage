using UnityEngine;

/// <summary>
/// Mobius / Interlude recipe-book slot cap from Create Item (172 / 1320) plus Expand Craft (1368 / 1369).
/// Server v2 <see cref="Fineage.Net.Contract.RecipeBookListNetMsg"/> does not repeat this; native client event 2070 does.
/// </summary>
public static class CraftRecipeBookCapacity
{
    public const int DwarvenCreateSkillId = 172;
    public const int CommonCreateSkillId = 1320;
    public const int DwarvenExpandSkillId = 1368;
    public const int CommonExpandSkillId = 1369;
    public const int BaseSlots = 50;
    public const int ExpandSlotsPerLevel = 6;

    public static int ResolveMaxSlots(int dwarvenTab)
    {
        bool dwarven = dwarvenTab != 0;
        int createSkillId = dwarven ? DwarvenCreateSkillId : CommonCreateSkillId;
        if (!TryGetPassiveSkillLevel(createSkillId, out int createLevel) || createLevel < 1)
        {
            Debug.LogError(
                "[Craft] Recipe book capacity: missing Create Item skill id="
                + createSkillId
                + " (dwarven="
                + dwarven
                + "); cannot compute max recipe slots.");
            return 0;
        }

        int expandSkillId = dwarven ? DwarvenExpandSkillId : CommonExpandSkillId;
        TryGetPassiveSkillLevel(expandSkillId, out int expandLevel);
        return BaseSlots + expandLevel * ExpandSlotsPerLevel;
    }

    /// <summary>Visible for unit tests (Mobius expand bonus = level × 6).</summary>
    public static int ComputeMaxSlots(int createSkillLevel, int expandSkillLevel)
    {
        if (createSkillLevel < 1)
            return 0;
        return BaseSlots + expandSkillLevel * ExpandSlotsPerLevel;
    }

    static bool TryGetPassiveSkillLevel(int skillId, out int level)
    {
        level = 0;
        SkillListWindow list = SkillLearnPacketServices.SkillList;
        if (list == null)
        {
            Debug.LogError(
                "[Craft] Recipe book capacity: SkillListWindow is not bound; skill id=" + skillId);
            return false;
        }

        SkillInstance skill = list.GetSkillInstanceBySkillId(skillId);
        if (skill == null || skill.Level < 1)
            return false;

        level = skill.Level;
        return true;
    }
}