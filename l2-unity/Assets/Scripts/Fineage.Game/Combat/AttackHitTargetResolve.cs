/// <summary>Shared Attack row target id resolution (primary header + per-row splash ids).</summary>
public static class AttackHitTargetResolve
{
    public static int EffectiveTargetId(Hit hit, int primaryTargetId)
    {
        if (hit == null)
            return primaryTargetId;
        return hit.TargetId > 0 ? hit.TargetId : primaryTargetId;
    }
}