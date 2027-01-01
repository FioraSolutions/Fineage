using Fineage.Net.Contract;

public sealed partial class NetSession
{
    internal void ApplyExStorageMaxCount(ExStorageMaxCountNetMsg msg)
    {
        NetStorageLimits.Apply(msg);
    }

    internal void ApplyPledgeSkillList(PledgeSkillListNetMsg msg)
    {
        if (msg == null)
            return;
        PledgeSkillRowNet[] rows = msg.Skills ?? System.Array.Empty<PledgeSkillRowNet>();
        var skills = new NetClanSkill[rows.Length];
        for (int i = 0; i < rows.Length; i++)
        {
            PledgeSkillRowNet row = rows[i];
            skills[i] = new NetClanSkill
            {
                SkillId = row != null ? row.SkillId : 0,
                Level = row != null ? row.Level : 0
            };
        }

        NetClanBook.Shared.ApplyPledgeSkillList(skills);
    }
}