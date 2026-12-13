public static class RedProofBypass
{
    public static void Go(Entity entity, SkillPlanTiming timing)
    {
        MagicCastData a = new
            MagicCastData ();
        MagicCastData b = new ();
        b.Setup (timing);
        b.HitTime = 1f;
        entity . ApplyCastTiming (1, timing);
    }
}
