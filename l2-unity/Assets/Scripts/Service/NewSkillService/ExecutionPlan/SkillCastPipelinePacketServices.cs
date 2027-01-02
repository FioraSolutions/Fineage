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

    /// <summary>Drops live cast sessions and static pipeline host (#2825).</summary>
    public static void UnbindGameScope()
    {
        if (_pipeline != null)
        {
            _pipeline.Clear();
            _pipeline = null;
        }
    }
}