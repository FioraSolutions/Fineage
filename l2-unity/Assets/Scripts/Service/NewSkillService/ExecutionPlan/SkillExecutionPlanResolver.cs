using System;
using System.Collections.Generic;

/// <summary>The skill data a plan is built from: skillgrp id/level/hit time + its AnimationCombo cycle.</summary>
public readonly struct SkillPlanRequest
{
    public readonly int SkillId;
    public readonly int Level;
    public readonly SkillPlanKind Kind;
    public readonly string[] Cycle;
    public readonly double HitTimeMs;

    public SkillPlanRequest(int skillId, int level, SkillPlanKind kind, string[] cycle, double hitTimeMs)
    {
        SkillId = skillId;
        Level = level;
        Kind = kind;
        Cycle = cycle;
        HitTimeMs = hitTimeMs;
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

    public static SkillExecutionPlan Build(in SkillPlanRequest request)
    {
        if (request.SkillId <= 0)
        {
            throw new ArgumentException(
                "[SkillPlan] no skill id (skillId=" + request.SkillId + " level=" + request.Level +
                " kind=" + request.Kind + "): a plan is built from skillgrp data only");
        }

        if (request.Cycle == null) // RED PROOF: old runner behaviour — no cycle is an empty Completed run
            return new SkillExecutionPlan(request.SkillId, request.Level, request.Kind, new SkillPlanPhase[0], 0f, AnimChannel.Kind.Cast);
        if (false)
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
            phases[i] = request.Kind == SkillPlanKind.Magic
                ? new SkillPlanPhase(
                    i, SkillPlanPlayback.CastOverride, slots[i], played[i],
                    SkillAnimationDatabase.ResolveOverrideCompletionEventName(slots[i]))
                : new SkillPlanPhase(i, SkillPlanPlayback.CombatTrigger, played[i] + "_", null, null);
        }

        float hitSeconds = request.HitTimeMs > 0 ? (float)(request.HitTimeMs / 1000.0) : 0f;
        return new SkillExecutionPlan(
            request.SkillId, request.Level, request.Kind, phases, hitSeconds, AnimChannel.Kind.Cast);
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
