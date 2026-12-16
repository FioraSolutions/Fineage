using System;
using UnityEngine;

/// <summary>
/// What a combat phase can do, decided once by <see cref="SkillAnimationResolver.ResolveCombatPhase"/>.
/// </summary>
public enum CombatPhaseStatus
{
    /// <summary>Not a combat state (neither jatk nor SpAtk) — the caller keeps the raw trigger name.</summary>
    Unresolved = 0,

    /// <summary>The animator template already owns this state; cross-fade only.</summary>
    AnimatorState = 1,

    /// <summary>No template state, but the original clip is on disk: play it on the cast graph.</summary>
    Clip = 2,

    /// <summary>
    /// The original client authored nothing for this body/weapon. An explicit failure, not
    /// "nothing": no clip is substituted and no runner may wait for a finish that cannot come.
    /// </summary>
    MissingClip = 3,

    /// <summary>
    /// The LineageWarrior.int slot SpAtkNNAnimName[weapon] of this body is not set (NAME_None): retail plays
    /// nothing for the phase and gives it length 0 (engine.dll FindSeq 0x104ed3fa, null -> 0x104ed47b).
    /// A retail path, not a missing asset.
    /// </summary>
    RetailEmptySlot = 4,
}

/// <summary>
/// One combat phase, resolved once: the state that plays it, the clip that carries it, and the
/// context needed to report a miss. <see cref="StateName"/> is also the name the SMB reports when
/// the phase completes, so the play side and the await side cannot disagree about it (#2150).
/// </summary>
public readonly struct CombatPhaseResolution
{
    public CombatPhaseResolution(
        string stateName,
        AnimationClip clip,
        bool hasAnimatorState,
        string expectedClipPath,
        CombatPhaseStatus status,
        int skillId = 0,
        string raceName = null)
    {
        StateName = stateName;
        Clip = clip;
        HasAnimatorState = hasAnimatorState;
        ExpectedClipPath = expectedClipPath;
        Status = status;
        SkillId = skillId;
        RaceName = raceName;
    }

    /// <summary>Animator state to cross-fade / trim, and the finish event name the SMB reports.</summary>
    public string StateName { get; }

    /// <summary>Clip to play on the cast graph. Null when the template owns the state or the clip is missing.</summary>
    public AnimationClip Clip { get; }

    /// <summary>True when the animator template already has <see cref="StateName"/>.</summary>
    public bool HasAnimatorState { get; }

    /// <summary>Expected Resources path when the clip is missing; error context only.</summary>
    public string ExpectedClipPath { get; }

    public CombatPhaseStatus Status { get; }

    /// <summary>Skill that triggered this phase; carried so a miss names the skill that hit it.</summary>
    public int SkillId { get; }

    /// <summary>Body token the phase was resolved for (MFighter, FElf, …); carried for the miss log.</summary>
    public string RaceName { get; }

    /// <summary>False means nothing can play — see <see cref="Status"/>.</summary>
    public bool IsPlayable => Status == CombatPhaseStatus.AnimatorState || Status == CombatPhaseStatus.Clip;

    /// <summary>True when the phase cannot play and no finish event will ever arrive for it.</summary>
    public bool IsUnplayable => Status == CombatPhaseStatus.MissingClip || Status == CombatPhaseStatus.RetailEmptySlot;

    public override string ToString()
    {
        return "state=" + (StateName ?? "<null>")
            + " status=" + Status
            + " clip=" + (Clip != null ? Clip.name : "<null>")
            + " expectedClip=" + (ExpectedClipPath ?? "<none>")
            + " skillId=" + SkillId
            + " race=" + (RaceName ?? "<null>");
    }
}

public static partial class SkillAnimationResolver
{
    /// <summary>
    /// The one resolver for a combat phase. A skill plan resolves its phases through it once per cast
    /// (<see cref="SkillBodyProfile.ResolveSwing"/>); play and await then consume the same object from
    /// the plan, so the finish name the runner waits for is by construction the phase it played.
    /// </summary>
    /// <param name="clipLookup">
    /// Clip source; production omits it (<see cref="SkillAnimationDatabase.GetSpAtkCombatClip"/>).
    /// A caller may pass a cache — the mapping stays this method's.
    /// </param>
    public static CombatPhaseResolution ResolveCombatPhase(
        string stateName,
        string raceName,
        int skillId,
        Func<string, bool> hasState,
        SkillAnimationMissLog misses,
        Func<string, AnimationClip> clipLookup = null)
    {
        clipLookup = clipLookup ?? (s => SkillAnimationDatabase.GetSpAtkCombatClip(s, raceName));

        if (string.IsNullOrEmpty(stateName))
        {
            return new CombatPhaseResolution(
                stateName, null, false, null, CombatPhaseStatus.Unresolved, skillId, raceName);
        }

        if (IsSpAtkState(stateName) && SkillAnimationDatabase.IsRetailEmptySpAtkSlot(stateName, raceName))
        {
            return new CombatPhaseResolution(
                stateName, null, false, null, CombatPhaseStatus.RetailEmptySlot, skillId, raceName);
        }

        if (hasState != null && hasState(stateName))
        {
            AnimationClip ownClip = IsSpAtkState(stateName) ? clipLookup(stateName) : null;
            return new CombatPhaseResolution(
                stateName,
                ownClip,
                true,
                null,
                ownClip != null ? CombatPhaseStatus.Clip : CombatPhaseStatus.AnimatorState,
                skillId,
                raceName);
        }

        int split = stateName.LastIndexOf('_');
        if (split <= 0)
        {
            return new CombatPhaseResolution(
                stateName, null, false, null, CombatPhaseStatus.Unresolved, skillId, raceName);
        }

        string stem = stateName.Substring(0, split + 1);

        CombatPhaseResolution shared =
            ResolveSharedGesture(stem, stateName, raceName, skillId, hasState, clipLookup);
        if (shared.Status != CombatPhaseStatus.Unresolved)
            return shared;

        int spatk = SpAtkIndex(stateName);
        if (spatk > 0)
        {
            AnimationClip clip = clipLookup(stateName);
            if (clip != null)
            {
                return new CombatPhaseResolution(
                    stateName, clip, false, null, CombatPhaseStatus.Clip, skillId, raceName);
            }

            string expected = ExpectedSpAtkClipPath(stateName, raceName);
            SkillAnimationDatabase.ThrowIfRetailSpAtkClipNotImported(stateName, raceName, expected);
            LogMissingCombatClip(misses, skillId, raceName, stateName);
            return new CombatPhaseResolution(
                stateName, null, false, expected, CombatPhaseStatus.MissingClip, skillId, raceName);
        }

        string oneHs = stem + "1HS";
        if (!string.Equals(oneHs, stateName, StringComparison.Ordinal) &&
            hasState != null && hasState(oneHs))
        {
            LogWeaponStateFallback(misses, skillId, raceName, stateName, oneHs);
            return new CombatPhaseResolution(
                oneHs, null, true, null, CombatPhaseStatus.AnimatorState, skillId, raceName);
        }

        return new CombatPhaseResolution(
            stateName, null, false, null, CombatPhaseStatus.Unresolved, skillId, raceName);
    }

    /// <summary>
    /// Interlude slot 6 is a weapon-agnostic gesture: LineageWarriorAnimAlias maps every weapon
    /// token onto one <c>SpAtk06_Hand_&lt;Race&gt;</c> take. Detected from the data — the requested
    /// take and the bare-hand take resolve to the same clip — never from a skill id, race or a
    /// hardcoded phase, so any other slot that collapses the same way follows automatically.
    /// </summary>
    static CombatPhaseResolution ResolveSharedGesture(
        string stem,
        string stateName,
        string raceName,
        int skillId,
        Func<string, bool> hasState,
        Func<string, AnimationClip> clipLookup)
    {
        if (stateName.EndsWith("_hand", StringComparison.Ordinal))
        {
            return new CombatPhaseResolution(
                stateName, null, false, null, CombatPhaseStatus.Unresolved, skillId, raceName);
        }

        string handState = stem + "hand";
        if (!SkillAnimationDatabase.SpAtkWeaponTakeCollapsesToHand(stateName, handState, raceName))
        {
            return new CombatPhaseResolution(
                stateName, null, false, null, CombatPhaseStatus.Unresolved, skillId, raceName);
        }

        AnimationClip clip = clipLookup(handState);
        bool hasHandState = hasState != null && hasState(handState);
        if (clip == null && !hasHandState)
        {
            // Both tokens point at one take, but the tree has neither the clip nor the template
            // state: report it as a real miss instead of inventing a name that cannot finish.
            return new CombatPhaseResolution(
                stateName, null, false, null, CombatPhaseStatus.Unresolved, skillId, raceName);
        }

        LogSharedGesture(skillId, raceName, stem, stateName, handState);
        return new CombatPhaseResolution(
            handState,
            clip,
            hasHandState,
            clip == null ? ExpectedSpAtkClipPath(handState, raceName) : null,
            clip != null ? CombatPhaseStatus.Clip : CombatPhaseStatus.AnimatorState,
            skillId,
            raceName);
    }

    static bool IsSpAtkState(string stateName)
    {
        return !string.IsNullOrEmpty(stateName) &&
               stateName.IndexOf("SpAtk", StringComparison.Ordinal) == 0;
    }

    static string ExpectedSpAtkClipPath(string stateName, string raceName)
    {
        return SkillAnimationDatabase.TryGetSpAtkCombatResourcePath(stateName, raceName, out string path)
            && !string.IsNullOrEmpty(path)
            ? "Resources/" + path
            : null;
    }

    /// <summary>
    /// Final anim name (stem + weapon token) → combat phase. Null when the name is not a combat state at all.
    /// </summary>
    public static CombatPhaseResolution? ResolveCombatPhaseForTrigger(
        string finalName,
        string raceName,
        int skillId,
        Func<string, bool> hasState,
        SkillAnimationMissLog misses,
        Func<string, AnimationClip> clipLookup = null)
    {
        string stateName;
        if (!PlayerBasicAttackAnim.TryResolve(finalName, out stateName) &&
            !PlayerSpAtkAnim.TryResolve(finalName, out stateName))
            return null;

        return ResolveCombatPhase(stateName, raceName, skillId, hasState, misses, clipLookup);
    }

    /// <summary>
    /// Report an unplayable phase as a concrete failure, not a silent skip. Delegates to
    /// <see cref="LogMissingCombatClip"/>, so a phase the resolver already reported still yields
    /// exactly one <c>LogError</c> naming skillId, phase, race (and sex) and the expected clip;
    /// calling it again for the same (skill, body, phase) is deduplicated.
    /// </summary>
    public static void LogUnplayablePhase(SkillAnimationMissLog misses, CombatPhaseResolution phase)
    {
        if (!phase.IsUnplayable || phase.Status == CombatPhaseStatus.RetailEmptySlot)
            return;

        LogMissingCombatClip(misses, phase.SkillId, phase.RaceName, phase.StateName);
    }
}
