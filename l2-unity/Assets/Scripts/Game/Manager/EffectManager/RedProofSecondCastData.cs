public static class RedProofSecondCastData
{
    public static MagicCastData Build(Entity entity, SkillExecutionPlan plan)
    {
        entity.ApplyCastTiming(plan.SkillId, plan.Timing);
        return new MagicCastData();
    }
}
