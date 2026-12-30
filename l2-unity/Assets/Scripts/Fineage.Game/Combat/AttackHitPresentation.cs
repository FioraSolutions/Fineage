/// <summary>
/// Shared Attack packet hit resolution for combat presentation (per-hit flags, no weapon special-cases).
/// </summary>
public static class AttackHitPresentation
{
    public const int HitFlagUsess = 0x10;

    public static int CountHits(AttackDto dto)
    {
        if (dto == null)
            return 0;
        if (dto.ArrHit != null && dto.ArrHit.Length > 0)
            return dto.ArrHit.Length;
        return dto.FirstHit != null ? 1 : 0;
    }

    public static Hit ResolveHit(AttackDto dto, int hitIndex)
    {
        if (dto == null || hitIndex < 0)
            return null;
        if (dto.ArrHit != null && hitIndex < dto.ArrHit.Length)
            return dto.ArrHit[hitIndex];
        if (hitIndex == 0)
            return dto.FirstHit;
        return null;
    }

    public static AttackHitShotPlan ShotPlan(AttackDto dto)
    {
        if (dto == null || dto.ArrHit == null || dto.ArrHit.Length == 0)
        {
            if (dto?.FirstHit != null)
                return AttackHitShotPlan.FromHits(new[] { dto.FirstHit });
            return new AttackHitShotPlan(0, System.Array.Empty<int>());
        }

        return AttackHitShotPlan.FromHits(dto.ArrHit);
    }

    /// <summary>
    /// Mobius attacker FX (soulshot consume, SetSelfHit) attach to the first non-miss row of the shot; if every row
    /// misses, the first row of the shot still drives attacker FX.
    /// </summary>
    public static int LeadRowIndexForAttackerEffects(AttackHitShotPlan plan, AttackDto packet, int shotIndex)
    {
        if (packet == null || shotIndex < 0)
            return -1;
        int hitCount = CountHits(packet);
        var rows = packet.ArrHit;
        if (rows == null || rows.Length == 0)
        {
            if (packet.FirstHit != null)
                rows = new[] { packet.FirstHit };
            else
                return -1;
        }

        if (rows.Length < hitCount)
            return plan.LeadRowIndexForAttackerEffects(rows, shotIndex);
        if (hitCount < rows.Length)
        {
            var slice = new Hit[hitCount];
            for (int i = 0; i < hitCount; i++)
                slice[i] = ResolveHit(packet, i);
            return plan.LeadRowIndexForAttackerEffects(slice, shotIndex);
        }

        return plan.LeadRowIndexForAttackerEffects(rows, shotIndex);
    }

    public static AttackHitCue[] PlanCues(AttackDto dto)
    {
        if (dto == null)
            return System.Array.Empty<AttackHitCue>();
        AttackHitShotPlan plan = ShotPlan(dto);
        int count = CountHits(dto);
        var cues = new AttackHitCue[count];
        for (int i = 0; i < count; i++)
            cues[i] = AttackHitWireRows.CueFor(ResolveHit(dto, i), i, plan);
        return cues;
    }
}