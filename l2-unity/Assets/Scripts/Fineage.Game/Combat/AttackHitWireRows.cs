/// <summary>Timing and row data for one Attack-packet hit (Mobius half-cycle stacking).</summary>
public readonly struct AttackHitCue
{
    public AttackHitCue(int index, float cycleFraction, Hit hit)
    {
        Index = index;
        CycleFraction = cycleFraction;
        Hit = hit;
    }

    public int Index { get; }
    public float CycleFraction { get; }
    public Hit Hit { get; }
    public bool Soulshot => Hit != null && Hit.hasSoulshot();
}

/// <summary>Engine-free Attack packet hit row timing helpers.</summary>
public static class AttackHitWireRows
{
    public static float HitCycleFraction(int shotIndex, int shotCount)
    {
        if (shotCount <= 0 || shotIndex < 0 || shotIndex >= shotCount)
            return 0f;
        return 0.5f * (shotIndex + 1) / shotCount;
    }

    public static AttackHitCue CueFor(Hit hit, int rowIndex, AttackHitShotPlan plan) =>
        new AttackHitCue(rowIndex, plan.CycleFractionForRow(rowIndex), hit);
}