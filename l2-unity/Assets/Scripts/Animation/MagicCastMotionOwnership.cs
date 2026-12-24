/// <summary>
/// When a skill run plays cast override clips on the motion graph, phase timing and completion are owned
/// exclusively by <see cref="CastClipPlayable"/> — not by animator SMBs (<see cref="PlayerOverriddenMagicAtk"/>).
/// </summary>
public static class MagicCastMotionOwnership
{
    /// <summary>
    /// True while the pawn's live skill run is executing a <see cref="SkillPlanPlayback.CastOverride"/> phase
    /// on a bound cast motion graph (the hero / remote user cast path).
    /// </summary>
    public static bool CastGraphOwnsPhases(int objectId)
    {
        IAnimationManager animations = AnimationPacketServices.Animations;
        if (animations == null)
            return false;

        if (!(animations.GetRegisteredController(objectId) is BaseAnimationController body) || !body.IsMotionGraphBound)
            return false;

        if (!AnimChannel.IsHeldBy(AnimChannel.Kind.Cast, objectId))
            return false;

        RunPhaseSpeedStatus live = animations.TryGetLivePhase(objectId, out SkillPlanPhase phase);
        return live == RunPhaseSpeedStatus.Found && phase.Playback == SkillPlanPlayback.CastOverride;
    }
}