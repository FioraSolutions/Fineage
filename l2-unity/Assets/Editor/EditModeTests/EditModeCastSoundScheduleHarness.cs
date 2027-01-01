using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>EditMode helpers for skill cast SFX backup timers (scaled / animation clock).</summary>
internal static class EditModeCastSoundScheduleHarness
{
    internal static void WireDelayedCapture(
        List<(float delay, Action action)> sink,
        out Action<float, Action> previousScaled,
        out Action<float, Action> previousDelayed)
    {
        previousScaled = InterludeSfxBridge.PlayDelayedScaled;
        previousDelayed = InterludeSfxBridge.PlayDelayed;
        InterludeSfxBridge.PlayDelayedScaled = (d, a) => sink.Add((d, a));
        InterludeSfxBridge.PlayDelayed = (d, a) => sink.Add((d, a));
    }

    internal static void RestoreDelayedCapture(
        Action<float, Action> previousScaled,
        Action<float, Action> previousDelayed)
    {
        InterludeSfxBridge.PlayDelayedScaled = previousScaled;
        InterludeSfxBridge.PlayDelayed = previousDelayed;
    }

    internal static void ApplyPlanTimingForDto(Entity entity, MagicSkillUseDto dto)
    {
        if (entity == null || dto == null)
            return;
        int hitMs = dto.HitTime;
        var plan = SkillExecutionPlanResolver.Build(new SkillPlanRequest(
            dto.SkillId,
            dto.SkillLvl,
            SkillPlanKind.Magic,
            new[] { "MagicNoTarget", "MagicShot" },
            _ => new SkillPlanTiming(
                hitMs,
                0f,
                SkillPlanPhaseLength.Clips(new[] { 0.4f, 0.4f, 0.9f }),
                0.3f,
                1,
                false,
                dto.TargetId,
                hitMs)));
        entity.ApplyCastTiming(dto.SkillId, plan.Timing);
    }
}