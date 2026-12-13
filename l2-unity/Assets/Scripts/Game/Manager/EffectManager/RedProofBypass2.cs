public partial class MagicCastData
{
    public void RedProofRestamp(SkillPlanTiming timing)
    {
        HitTime = 1f;
        Setup(timing);
    }
}

public static class RedProofBypass2
{
    static MagicCastData Make() => new();

    static void Take(MagicCastData cast)
    {
    }

    public static System.Action<int, SkillPlanTiming> Go(Entity entity)
    {
        Take(new());
        Make();
        System.Action<int, SkillPlanTiming> apply = entity.ApplyCastTiming;
        return apply;
    }
}
