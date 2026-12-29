using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>The skill data a plan is built from: skillgrp id/level + its AnimationCombo cycle.</summary>
public readonly struct SkillPlanRequest
{
    public readonly int SkillId;
    public readonly int Level;
    public readonly SkillPlanKind Kind;
    public readonly string[] Cycle;

    /// <summary>
    /// Builds the launch/end timing from the resolved phases (production: <see cref="SkillPlanTimingResolver"/>).
    /// Called by the resolver once the phases exist, so timing and phases share one cycle. Required.
    /// </summary>
    public readonly Func<IReadOnlyList<SkillPlanPhase>, SkillPlanTiming> TimingOf;

    /// <summary>
    /// The caster's body (production: <see cref="IAnimationManager.BodyProfileOf"/>), read once when the plan has a
    /// combat phase to resolve (#2168). Required for a physical plan that plays anything.
    /// </summary>
    public readonly Func<SkillBodyProfile> BodyOf;

    public SkillPlanRequest(int skillId, int level, SkillPlanKind kind, string[] cycle,
        Func<IReadOnlyList<SkillPlanPhase>, SkillPlanTiming> timingOf, Func<SkillBodyProfile> bodyOf = null)
    {
        BodyOf = bodyOf;
        SkillId = skillId;
        Level = level;
        Kind = kind;
        Cycle = cycle;
        TimingOf = timingOf;
    }
}

/// <summary>
/// The one resolver of skill execution plans. Every decision about how a skill's cycle is played —
/// which entries are authored "no animation", which playback each phase uses, which cast slot each
/// clip goes to, which finish event each phase awaits, the hit time and the channel — is made here,
/// once per cast, from the skill's data. Missing data throws with the skill id and the data path.
/// </summary>
public static class SkillExecutionPlanResolver
{
    private const string CastMid = "CastMid";
    private const string CastEnd = "CastEnd";
    private const string MagicShot = "MagicShot";
    private const string CastEnd2P = "CastEnd2P";
    private const string MagicShot2P = "MagicShot2P";
    private const string NoAnimation = "none";

    /// <summary>
    /// The combo every cast is planned from: the one place that reads the skillgrp row a MagicSkillUse carries. The row is
    /// required (InitFromNet leaves it null only for charges, potions and celebrations, which never reach a cast plan): a cast
    /// without it throws with the skill. A row whose animation authors no body animation (the table stores the retail "None" as
    /// an empty tag, SkillgrpTable.NormalizeToken) is the explicit empty cycle. Any other tag without an AnimationCombo row throws
    /// with the skill and the tag.
    /// </summary>
    public static AnimationCombo CastComboOf(MagicSkillUseDto magic)
    {
        if (magic == null)
            throw new ArgumentNullException(nameof(magic), "[SkillPlan] no MagicSkillUse to take the animation combo from");
        Skillgrp grp = magic.SkillGrp;
        if (grp == null)
            throw new InvalidOperationException(
                "[SkillPlan] skill=" + magic.SkillId + " level=" + magic.SkillLvl +
                " has no skillgrp row (Data/Meta/Skillgrp_Interlude.txt): its animation combo cannot be resolved");

        if (IsNoBodyAnimation(grp.Animation))
            return NoBodyAnimationCombo(grp.Animation);

        SkillgrpTable skillGrps = TablePacketServices.SkillGrps;
        AnimationCombo combo = skillGrps != null ? skillGrps.GetAnimComboBySkillId(magic.SkillId, magic.SkillLvl) : null;
        if (combo == null)
            throw new InvalidOperationException(
                "[SkillPlan] skill=" + magic.SkillId + " level=" + magic.SkillLvl + " animation=[" + grp.Animation +
                "] has no AnimationCombo row (Data/Meta/Skillgrp_Interlude.txt animation tag -> Data/Meta/AnimationCombo_Interlude.txt)");
        return combo;
    }

    /// <summary>
    /// The plan kind a player's cast is built with (#2289): <see cref="SkillPlanKind.Magic"/> when the skillgrp row says
    /// <c>is_magic=1</c> or its AnimationCombo plays cast/throw clips (<see cref="SetupDurationHelper.IsCastStyleCombo"/>),
    /// otherwise <see cref="SkillPlanKind.Physical"/>. The one rule behind <c>EntityActionSkill.IsMagicSkill</c> and the
    /// hero's MAGIC / PHYSICAL_SKILLS intention (<c>MagicSkillPresentation.PresentLocal</c>), so a plan test picks the kind
    /// production picks. A cast without a skillgrp row throws naming the skill.
    /// </summary>
    public static SkillPlanKind PlayerCastKindOf(MagicSkillUseDto magic)
    {
        if (magic == null)
            throw new ArgumentNullException(nameof(magic), "[SkillPlan] no MagicSkillUse to take the plan kind from");
        Skillgrp grp = magic.SkillGrp;
        if (grp == null)
            throw new InvalidOperationException(
                "[SkillPlan] skill=" + magic.SkillId + " level=" + magic.SkillLvl +
                " has no skillgrp row (Data/Meta/Skillgrp_Interlude.txt): its plan kind cannot be resolved");
        return grp.IsMagic == 1 || SetupDurationHelper.IsCastStyleCombo(magic.SkillId, magic.SkillLvl)
            ? SkillPlanKind.Magic
            : SkillPlanKind.Physical;
    }

    /// <summary>The skillgrp animation authors no body animation: empty after the table normalised the retail "None", or the literal.</summary>
    public static bool IsNoBodyAnimation(string animTag) =>
        string.IsNullOrWhiteSpace(animTag) || string.Equals(animTag.Trim(), "None", StringComparison.OrdinalIgnoreCase);

    /// <summary>
    /// A physical combo entry that is not a combat swing (SpAtk / basic-attack family, SkillAnimationResolver.IsCombatBodyState) but
    /// has a retail take on a player body in the race clip catalog (M = PicItem; Y = ShieldAtk, stored with its 1HS suffix). It is
    /// played as its own clip. Any other non-SpAtk entry stays a combat swing, so a swing the body cannot play still throws.
    /// </summary>
    public static bool IsAuthoredGestureClip(string entry)
    {
        // SpAtk / jatk swings are combat states whatever the body's take names look like (takes carry weapon suffixes).
        if (string.IsNullOrWhiteSpace(entry) || IsSpAtkEntry(entry) || entry.Trim().StartsWith("jatk", StringComparison.OrdinalIgnoreCase)
            || SkillAnimationResolver.IsCombatBodyState(entry))
            return false;
        string stem = entry.Trim();
        foreach (string race in SkillAnimationDatabase.AllRaceTokensForCatalog())
        {
            if (!SkillAnimationDatabase.TryGetOverrideResourcePath(stem, race, out string path))
                continue;
            if (Resources.Load<AnimationClip>(path) != null)
                return true;
            foreach (PlayerAnimWeapon weapon in System.Enum.GetValues(typeof(PlayerAnimWeapon)))
            {
                string suffix = PlayerAnimWeaponSuffix(weapon);
                if (suffix != null && Resources.Load<AnimationClip>(path.Replace(".ao_" + stem + "_", ".ao_" + stem + "_" + suffix + "_")) != null)
                    return true;
            }
        }
        return false;
    }

    /// <summary>The weapon suffix of retail player takes (ao_ShieldAtk_1HS_MElf); Hand takes carry none.</summary>
    public static bool IsSpAtkEntry(string entry) =>
        entry != null && entry.Trim().StartsWith("SpAtk", StringComparison.OrdinalIgnoreCase);

    static string PlayerAnimWeaponSuffix(PlayerAnimWeapon weapon)
    {
        switch (weapon)
        {
            case PlayerAnimWeapon.OneHS: return "1HS";
            case PlayerAnimWeapon.TwoHS: return "2HS";
            case PlayerAnimWeapon.Pole: return "pole";
            case PlayerAnimWeapon.Dual: return "dual";
            case PlayerAnimWeapon.Bow: return "bow";
            default: return null;
        }
    }

    public static AnimationCombo NoBodyAnimationCombo(string animTag) =>
        new AnimationCombo(animTag ?? NoAnimation, new[] { NoAnimation }, string.Empty);

    /// <summary>
    /// Default authored VFX lifetime (ms) when the server sends <c>hitTime=0</c>: the cast channel and lease release
    /// immediately; the pipeline keeps the visual handle alive roughly this long (see <see cref="SkillCastPipeline"/>).
    /// Matches <see cref="SkillVisualPlayback"/> when <see cref="MagicCastData.HitTime"/> is unset.
    /// </summary>
    public const int DefaultPresentationHoldMs = 3000;

    /// <summary>
    /// How long a body-less cast run holds the cast channel and lease: server <c>hitTime</c> when positive, otherwise
    /// zero (instant casts must not block socials for <see cref="DefaultPresentationHoldMs"/>).
    /// </summary>
    public static int PresentationRunHoldMs(SkillPlanTiming timing)
    {
        if (timing == null)
            return 0;
        return timing.ServerCastMs > 0 ? timing.ServerCastMs : 0;
    }

    /// <summary>The channel every skill run holds: the cast channel <c>MagicSkillUse</c> opens. One source for plans and unplannable casts.</summary>
    public static readonly AnimChannel.Kind CastChannel = AnimChannel.Kind.Cast;

    public static SkillExecutionPlan Build(in SkillPlanRequest request)
    {
        if (request.SkillId <= 0)
        {
            throw new ArgumentException(
                "[SkillPlan] no skillgrp row / skill id for this cast (skillId=" + request.SkillId + " level=" + request.Level +
                " kind=" + request.Kind + "): a plan is built from skillgrp data only");
        }

        if (request.Kind != SkillPlanKind.Physical && request.Kind != SkillPlanKind.Magic)
        {
            throw new InvalidOperationException(
                "[SkillPlan] skill=" + request.SkillId + " level=" + request.Level + " unknown plan kind " + (int)request.Kind);
        }

        if (request.TimingOf == null)
        {
            throw new ArgumentException(
                "[SkillPlan] skill=" + request.SkillId + " level=" + request.Level + " kind=" + request.Kind +
                " has no cast timing (MagicSkillUse.hitTime → SkillPlanTimingResolver)");
        }

        // No cycle at all is missing data. A cycle whose entries are all "none" is the skill's authored
        // "no body animation" (data: Database/SkillgrpTable.Lookup.cs always yields the 3 combo slots);
        // that, and only that, is an empty plan.
        if (request.Cycle == null || request.Cycle.Length == 0)
        {
            throw new ArgumentException(
                "[SkillPlan] skill=" + request.SkillId + " level=" + request.Level + " kind=" + request.Kind +
                " has no AnimationCombo cycle (skillgrp.animation → AnimationCombo.anim_name)");
        }

        var played = new List<string>(request.Cycle.Length);
        foreach (string entry in request.Cycle)
        {
            // The original data authors "none" (and empty slots) for "no body animation here".
            if (string.IsNullOrWhiteSpace(entry) ||
                string.Equals(entry.Trim(), NoAnimation, StringComparison.OrdinalIgnoreCase))
                continue;
            played.Add(entry.Trim());
        }

        var phases = new SkillPlanPhase[played.Count];

        string[] slots = request.Kind == SkillPlanKind.Magic ? CastSlots(played.Count) : null;
        for (int i = 0; i < played.Count; i++)
        {
            if (request.Kind == SkillPlanKind.Magic)
            {
                string finish = SkillAnimationDatabase.ResolveOverrideCompletionEventName(slots[i]);
                if (string.IsNullOrEmpty(finish))
                {
                    throw new ArgumentException(
                        "[SkillPlan] skill=" + request.SkillId + " level=" + request.Level + " phase=" + i +
                        " cast slot '" + slots[i] + "' has no completion event (SkillAnimationDatabase.ResolveOverrideCompletionEventName); clip=" + played[i]);
                }

                phases[i] = new SkillPlanPhase(i, SkillPlanPlayback.CastOverride, slots[i], played[i], finish, played[i]);
            }
            else if (!IsAuthoredGestureClip(played[i]))
            {
                phases[i] = new SkillPlanPhase(i, SkillPlanPlayback.CombatTrigger, played[i] + "_", null, null, played[i]);
            }
            else
            {
                // A physical combo whose entry is not a SpAtk swing (M = PicItem, Y = ShieldAtk): the entry is a clip of its own,
                // played on the cast graph as an override clip in the one-clip cast slot; its finish is that slot's event.
                string[] ownSlot = CastSlots(1);
                phases[i] = new SkillPlanPhase(i, SkillPlanPlayback.CastOverride, ownSlot[0], played[i],
                    SkillAnimationDatabase.ResolveOverrideCompletionEventName(ownSlot[0]), played[i]);
            }
        }

        // The combat state of every swing is resolved once, here before the timing, from the caster's body (#2168): the play side plays
        // exactly this state and awaits its finish; it never re-resolves race/weapon from the pawn.
        SkillBodyProfile body = null;
        for (int i = 0; i < phases.Length; i++)
        {
            if (phases[i].Playback == SkillPlanPlayback.CombatTrigger)
            {
                body = body ?? BodyOf(request);
                phases[i] = phases[i].WithCombat(body.ResolveSwing(request.SkillId, i, phases[i].Trigger));
                continue;
            }
            // A magic cast slot whose cycle entry is an SpAtk stem plays the body's SpAtk state: resolve it once here
            // too (same resolver), so the timing reads the retail-empty slot from the phase and never re-resolves it.
            if (phases[i].Playback == SkillPlanPlayback.CastOverride && IsSpAtkEntry(phases[i].Clip))
            {
                body = body ?? BodyOf(request);
                phases[i] = phases[i].WithCombat(body.ResolveSwing(request.SkillId, i, phases[i].Clip.TrimEnd('_') + "_"));
            }
        }

        SkillPlanTiming timing = request.TimingOf(Array.AsReadOnly(phases));
        if (timing == null)
        {
            throw new ArgumentException(
                "[SkillPlan] skill=" + request.SkillId + " level=" + request.Level + " kind=" + request.Kind +
                " timing builder returned no timing (MagicSkillUse.hitTime → SkillPlanTimingResolver)");
        }

        for (int i = 0; i < phases.Length; i++)
        {
            int state = CastPhaseSpeeds.StateIndexOf(phases, i);
            phases[i] = phases[i].WithState(state, timing.Cast.Speeds.ForState(state));
        }

        return new SkillExecutionPlan(request.SkillId, request.Level, request.Kind, phases, CastChannel, timing, body);
    }

    /// <summary>The caster's body for the combat phases; missing is an error naming the skill (#2168).</summary>
    private static SkillBodyProfile BodyOf(in SkillPlanRequest request)
    {
        SkillBodyProfile body = request.BodyOf != null ? request.BodyOf() : null;
        if (body == null)
        {
            throw new ArgumentException(
                "[SkillPlan] skill=" + request.SkillId + " level=" + request.Level + " kind=" + request.Kind +
                " has combat phases but no body profile (IAnimationManager.BodyProfileOf): race/weapon unknown");
        }

        return body;
    }

    /// <summary>
    /// Cast override slots by clip count (the race cast template's states): one clip → CastEnd,
    /// two → CastEnd2P + MagicShot2P (their own transitions), three or more → CastMid, CastEnd, then
    /// MagicShot for every further clip.
    /// </summary>
    private static string[] CastSlots(int count)
    {
        if (count == 0)
            return Array.Empty<string>();
        if (count == 1)
            return new[] { CastEnd };
        if (count == 2)
            return new[] { CastEnd2P, MagicShot2P };

        var slots = new string[count];
        slots[0] = CastMid;
        slots[1] = CastEnd;
        for (int i = 2; i < count; i++)
            slots[i] = MagicShot;
        return slots;
    }
}
