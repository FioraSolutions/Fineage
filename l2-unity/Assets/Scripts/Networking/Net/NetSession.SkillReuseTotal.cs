
public sealed partial class NetSession
{
    /// <summary>
    /// Full reuse duration in ms from skillgrp reuse_delay (seconds), used to place a restored
    /// remaining reuse on the sweep. 0 when unknown, in which case the remaining time is the total.
    /// </summary>
    static float SkillReuseTotalMs(int skillId, int level)
    {
        ISkillgrpLookup table = TablePacketServices.SkillGrps;
        if (table == null)
            return 0f;
        Skillgrp grp = table.GetSkill(skillId, level > 0 ? level : 1);
        if (grp == null || grp.ReuseDelay <= 0)
            return 0f;
        return (float)(grp.ReuseDelay * 1000.0);
    }
}
