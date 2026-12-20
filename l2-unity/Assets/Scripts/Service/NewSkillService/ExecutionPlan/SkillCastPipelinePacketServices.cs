/// <summary>Access to the unified skill cast pipeline (PR 3 combat wiring).</summary>
public static class SkillCastPipelinePacketServices
{
    static SkillCastPipeline _pipeline;

    public static SkillCastPipeline Pipeline =>
        _pipeline ?? (_pipeline = new SkillCastPipeline(new SkillCastResourceRegistry()));

    public static void Bind(SkillCastPipeline pipeline)
    {
        if (pipeline != null)
            _pipeline = pipeline;
    }

    public static void ResetForTests()
    {
        _pipeline?.Clear();
        _pipeline = null;
    }
}