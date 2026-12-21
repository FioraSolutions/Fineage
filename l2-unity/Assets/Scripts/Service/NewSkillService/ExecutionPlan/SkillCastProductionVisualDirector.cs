/// <summary>Skill animation runs through <see cref="SkillExecutor"/>; the session owns lifecycle hooks only.</summary>
public sealed class SkillCastProductionVisualDirector : ISkillVisualDirector
{
    public void BeginCast(SkillCastSession session) { }

    public void DetachAnimation(in SkillCastId castId) { }

    public void EndCast(in SkillCastId castId) { }
}