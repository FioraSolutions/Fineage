using System;
using UnityEngine;

/// <summary>
/// The body a physical skill is planned for (#2168, skill-flow step 4c): its race (animator template),
/// its weapon token, which combat states its template owns and where its SpAtk clips come from. Taken
/// once per cast from the registered pawn (<see cref="IAnimationManager.BodyProfileOf"/>), so every
/// combat phase of the plan is resolved from the same body data, not re-read at play time.
/// </summary>
public sealed class SkillBodyProfile
{
    readonly Func<string, bool> _hasState;
    readonly Func<string, AnimationClip> _clipOf;
    readonly SkillAnimationMissLog _misses;

    public SkillBodyProfile(
        int objectId,
        string race,
        string weapon,
        Func<string, bool> hasState,
        Func<string, AnimationClip> clipOf,
        SkillAnimationMissLog misses)
    {
        if (string.IsNullOrEmpty(race))
            throw new ArgumentException("[SkillPlan] body objectId=" + objectId + " has no race (animator template name)");
        if (weapon == null)
            throw new ArgumentException("[SkillPlan] body objectId=" + objectId + " race=" + race + " has no weapon token");
        ObjectId = objectId;
        Race = race;
        Weapon = weapon;
        _hasState = hasState ?? throw new ArgumentNullException(nameof(hasState), "body objectId=" + objectId + " race=" + race);
        _clipOf = clipOf ?? throw new ArgumentNullException(nameof(clipOf), "body objectId=" + objectId + " race=" + race);
        _misses = misses ?? throw new ArgumentNullException(nameof(misses), "body objectId=" + objectId + " race=" + race);
    }

    public int ObjectId { get; }

    /// <summary>Body token of the animator template (MFighter, FElf, …).</summary>
    public string Race { get; }

    /// <summary>Weapon token the body appends to a combat stem (1HS, dual, bow, …).</summary>
    public string Weapon { get; }

    /// <summary>
    /// The final combat phase of one SpAtk stem for this body (<paramref name="trigger"/> = <c>SpAtk08_</c>),
    /// through the one combat resolver (<see cref="SkillAnimationResolver.ResolveCombatPhaseForTrigger"/>).
    /// A take the original client did not author stays an explicit <see cref="CombatPhaseStatus.MissingClip"/>
    /// (already logged with skill/race/expected clip). A stem that resolves to no combat state of this body at
    /// all is missing data: it throws naming the skill, race, weapon and stem.
    /// </summary>
    public CombatPhaseResolution ResolveSwing(int skillId, int phaseIndex, string trigger)
    {
        string finalName = trigger + Weapon;
        CombatPhaseResolution? phase = SkillAnimationResolver.ResolveCombatPhaseForTrigger(
            finalName, Race, skillId, _hasState, _misses, _clipOf);
        if (!phase.HasValue || phase.Value.Status == CombatPhaseStatus.Unresolved)
        {
            throw new ArgumentException(
                "[SkillPlan] skill=" + skillId + " phase=" + phaseIndex + " no combat state for race=" + Race +
                " weapon=" + Weapon + " stem=" + trigger.TrimEnd('_') + " (state '" + finalName +
                "': not a SpAtk/jatk state, no template state and no clip — RaceClipTable / LineageWarriorAnimAlias)");
        }

        return phase.Value;
    }

    public override string ToString() => "objectId=" + ObjectId + " race=" + Race + " weapon=" + Weapon;
}
