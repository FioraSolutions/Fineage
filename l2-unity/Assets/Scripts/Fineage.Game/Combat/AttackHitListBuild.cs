using Fineage.Net.Contract;

/// <summary>Engine-free AttackState hit row assembly (shared by client apply and tests).</summary>
public static class AttackHitListBuild
{
    public static Hit[] FromAttackState(
        int primaryTargetId,
        int firstDamage,
        int firstFlags,
        AttackHitNet[] extra)
    {
        int extraCount = extra != null ? extra.Length : 0;
        if (extraCount == 0)
            return new[] { new Hit(primaryTargetId, firstDamage, firstFlags) };

        var rows = new Hit[1 + extraCount];
        rows[0] = new Hit(primaryTargetId, firstDamage, firstFlags);
        for (int i = 0; i < extraCount; i++)
        {
            AttackHitNet row = extra[i];
            int tid = row != null && row.TargetObjectId > 0 ? row.TargetObjectId : primaryTargetId;
            rows[i + 1] = new Hit(tid, row != null ? row.Damage : 0, row != null ? row.Flags : 0);
        }

        return rows;
    }

    public static Hit[] FromAttackState(AttackStateMsg attack)
    {
        if (attack == null)
            return System.Array.Empty<Hit>();
        return FromAttackState(
            (int)attack.TargetValue,
            attack.Damage,
            attack.Flags,
            attack.ExtraHits);
    }
}