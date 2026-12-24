/// <summary>
/// When a skill run plays cast override clips on the motion graph, phase timing and completion are owned
/// exclusively by <see cref="CastClipPlayable"/> — not by animator SMBs (<see cref="PlayerOverriddenMagicAtk"/>).
/// <para>
/// Cast holds use <see cref="AnimChannel.IsHeldBy"/>: one slot per pawn generation in a global dictionary,
/// keyed by <see cref="EntityHandle"/> (not a single local-only slot). Any objectId match counts for that caster.
/// </para>
/// </summary>
public static class MagicCastMotionOwnership
{
    /// <summary>
    /// True while the pawn's live skill run is executing a <see cref="SkillPlanPlayback.CastOverride"/> phase
    /// on a bound cast motion graph (local hero and remote users / watchers).
    /// </summary>
    public static bool CastGraphOwnsPhases(int objectId)
    {
        IAnimationManager animations = AnimationPacketServices.Animations;
        if (animations == null)
            return false;

        IAnimationController controller = animations.GetRegisteredController(objectId);
        if (controller == null)
            return false;

        var body = controller as BaseAnimationController;
        if (body == null || !body.IsMotionGraphBound)
            return false;

        if (!AnimChannel.IsHeldBy(AnimChannel.Kind.Cast, objectId))
            return false;

        RunPhaseSpeedStatus live = animations.TryGetLivePhase(objectId, out SkillPlanPhase phase);
        return live == RunPhaseSpeedStatus.Found && phase.Playback == SkillPlanPlayback.CastOverride;
    }
}