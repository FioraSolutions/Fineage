/// <summary>
/// Mobius-style shot grouping: each distinct swing moment hits every victim row sharing that shot index.
/// Shot index for a row = how many earlier rows targeted the same object id (dual → 0,1; polearm splash → 0,0,0).
/// </summary>
public readonly struct AttackHitShotPlan
{
    public AttackHitShotPlan(int shotCount, int[] rowShotIndex)
    {
        ShotCount = shotCount;
        RowShotIndex = rowShotIndex ?? System.Array.Empty<int>();
    }

    public int ShotCount { get; }
    public int[] RowShotIndex { get; }

    public static AttackHitShotPlan FromHits(Hit[] rows)
    {
        if (rows == null || rows.Length == 0)
            return new AttackHitShotPlan(0, System.Array.Empty<int>());

        var shotIndex = new int[rows.Length];
        int maxShot = 0;
        for (int i = 0; i < rows.Length; i++)
        {
            int tid = rows[i] != null ? rows[i].TargetId : 0;
            int priorSame = 0;
            for (int j = 0; j < i; j++)
            {
                if (rows[j] != null && rows[j].TargetId == tid)
                    priorSame++;
            }

            shotIndex[i] = priorSame;
            if (priorSame > maxShot)
                maxShot = priorSame;
        }

        return new AttackHitShotPlan(maxShot + 1, shotIndex);
    }

    public float CycleFractionForRow(int rowIndex)
    {
        if (rowIndex < 0 || rowIndex >= RowShotIndex.Length || ShotCount <= 0)
            return 0f;
        return AttackHitWireRows.HitCycleFraction(RowShotIndex[rowIndex], ShotCount);
    }

    public int FirstRowIndexForShot(int shotIndex)
    {
        if (shotIndex < 0)
            return -1;
        for (int i = 0; i < RowShotIndex.Length; i++)
        {
            if (RowShotIndex[i] == shotIndex)
                return i;
        }

        return -1;
    }
}