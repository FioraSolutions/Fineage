using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Runtime playback overrides for H5 LineageSkillEffect.u visuals whose catalog rows do not encode
/// the full Interlude ShotAction semantics (target trailer, home flight). Keys are visual + effect
/// class + phase — not skill id — so every skill sharing the same H5 class stays consistent.
/// </summary>
internal static class SkillVisualPlaybackOverrides
{
    internal const string VisualL2_1090Skill = "l2_1090_skill";

    // Locked 2026-09-01 after live FNMover capture + Interlude vampiric playtest (m_u003_b).
    // UC Speed/AccSpeed are ignored; matches L2EffectGeneratorAssetOverrides.ApplyM_u003_bLiveHomeFlight.
    const float M_u003_bSpeed = 0.01f;
    const float M_u003_bAcceleration = 8.57f;
    const float M_u003_bMaxSpeed = 8.57f;
    const float M_u003_bPathSideOffset = 1.11f;
    const float M_u003_bPathHeightOffset = 1.35f;
    const float M_u003_bPathStartLineFactor = -0.2f;
    const float M_u003_bPathPeelAlongLine = 0.16f;
    const float M_u003_bPathApexAlongLine = 0.19f;
    const float M_u003_bPathEarlyClimbFactor = 1f;
    const float M_u003_bMaxLifetime = 2.5f;

    internal static bool RequiresTarget(SkillVisualResolution resolution, SkillVisualAction action)
    {
        if (action == null)
            return false;
        if (action.OnTarget)
            return true;
        return IsL2_1090ShotAction(resolution, action, out string effect) &&
               (string.Equals(effect, "m_u003_c", StringComparison.OrdinalIgnoreCase) ||
                string.Equals(effect, "m_u003_b", StringComparison.OrdinalIgnoreCase));
    }

    internal static bool ShouldSkipDuplicate(SkillVisualResolution resolution, SkillVisualAction action, HashSet<string> seenHomeOrbs)
    {
        if (seenHomeOrbs == null || action == null)
            return false;
        if (!IsL2_1090ShotAction(resolution, action, out string effect))
            return false;
        if (!string.Equals(effect, "m_u003_b", StringComparison.OrdinalIgnoreCase))
            return false;
        return !seenHomeOrbs.Add(effect);
    }

    internal static Entity ResolveAttachEntity(
        SkillVisualResolution resolution,
        SkillVisualAction action,
        Entity caster,
        Entity target)
    {
        if (IsL2_1090ShotAction(resolution, action, out string effect))
        {
            if (string.Equals(effect, "m_u003_c", StringComparison.OrdinalIgnoreCase) ||
                string.Equals(effect, "m_u003_b", StringComparison.OrdinalIgnoreCase))
            {
                return target;
            }
        }

        return action != null && action.OnTarget ? target : caster;
    }

    internal static CompositePart Apply(CompositePart part, SkillVisualResolution resolution, SkillVisualAction action)
    {
        if (part == null || action == null || resolution == null)
            return part;
        if (!IsL2_1090ShotAction(resolution, action, out string effect))
            return part;

        if (string.Equals(effect, "m_u003_c", StringComparison.OrdinalIgnoreCase))
            return ApplyTargetTrailer(part, action);

        if (string.Equals(effect, "m_u003_b", StringComparison.OrdinalIgnoreCase))
            return ApplyHomeOrb(part, action);

        return part;
    }

    internal static bool IsL2_1090ShotAction(
        SkillVisualResolution resolution,
        SkillVisualAction action,
        out string effectClass)
    {
        effectClass = EffectKey(action);
        if (resolution == null || action == null || string.IsNullOrEmpty(effectClass))
            return false;
        if (!string.Equals(resolution.VisualKey, VisualL2_1090Skill, StringComparison.OrdinalIgnoreCase))
            return false;
        if (!string.Equals(action.Phase, "shot", StringComparison.OrdinalIgnoreCase))
            return false;
        return true;
    }

    internal static string EffectKey(SkillVisualAction action)
    {
        if (action == null)
            return string.Empty;
        if (!string.IsNullOrEmpty(action.EffectClass))
            return action.EffectClass;
        return action.AssetKey ?? string.Empty;
    }

    /// <summary>
    /// m_u003_c shot: attach_on=9 is PHYS_Trail on the target pawn, not enum TargetOverHead (9).
    /// Catalog bSpawnOnTarget=0 would anchor on the caster; Interlude attaches on the target with trail follow.
    /// Use TargetCenter + retained (0,0,+1) cylinder offset — not TargetOverHead + offset, which stacks nameplate
    /// height on top of +1 cylinder units and floats the eye too high.
    /// </summary>
    static CompositePart ApplyTargetTrailer(CompositePart source, SkillVisualAction action)
    {
        var trailer = new IndependentEffectPart();
        CopyCommonFields(source, trailer);
        trailer.spawnAttachmentPoint = EffectAttachmentPoint.TargetCenter;
        trailer.follow = true;
        trailer.inheritRotation = true;
        trailer.directional = true;
        trailer.boneOnTarget = action.NamedBone || action.EffectBoneAlias;
        return trailer;
    }

    /// <summary>
    /// m_u003_b: NSkillProjectile rows share bSpawnOnTarget=0, so the catalog classifies them as outbound shots.
    /// Interlude / FNMover: target nameplate spawn, arc home to caster center (visual drain only).
    /// </summary>
    static CompositePart ApplyHomeOrb(CompositePart source, SkillVisualAction action)
    {
        var home = new HomeFlightPart
        {
            launchMode = ProjectileLaunchMode.OnAnimationShoot,
            homeAttachmentPoint = EffectAttachmentPoint.CasterCenter,
            homeOffset = new Vector3(0f, 0.1f, 0f),
            usePathArc = true,
            rotateToVelocity = true,
            destroyOnArrive = true,
            mirrorDualFlight = true,
            speed = M_u003_bSpeed,
            acceleration = M_u003_bAcceleration,
            maxSpeed = M_u003_bMaxSpeed,
            pathSideOffset = M_u003_bPathSideOffset,
            pathHeightOffset = M_u003_bPathHeightOffset,
            pathDistanceHeightFactor = 0f,
            pathStartLineFactor = M_u003_bPathStartLineFactor,
            pathPeelAlongLine = M_u003_bPathPeelAlongLine,
            pathApexAlongLine = M_u003_bPathApexAlongLine,
            pathPeakHeightAlongLine = 0f,
            pathEarlyClimbFactor = M_u003_bPathEarlyClimbFactor,
            pathAscentSpeedScale = 1f,
            pathDescentSpeedScale = 1f,
            maxLifetime = M_u003_bMaxLifetime
        };
        CopyCommonFields(source, home);
        home.spawnOffset = Vector3.zero;
        home.spawnAttachmentPoint = EffectAttachmentPoint.TargetOverHead;
        home.follow = false;
        home.inheritRotation = false;
        home.directional = false;
        home.boneOnTarget = false;
        home.spawnTiming = CompositePartSpawnTiming.OnAnimationShoot;
        return home;
    }

    static void CopyCommonFields(CompositePart from, CompositePart to)
    {
        to.name = from.name;
        to.prefab = from.prefab;
        to.scale = from.scale;
        to.spawnTiming = from.spawnTiming;
        to.spawnDelaySeconds = from.spawnDelaySeconds;
        to.spawnAttachmentPoint = from.spawnAttachmentPoint;
        to.boneName = from.boneName;
        to.spawnOffset = from.spawnOffset;
        to.spawnOffsetLocal = from.spawnOffsetLocal;
        to.requireNamedBone = from.requireNamedBone;
        to.requireEffectBoneAlias = from.requireEffectBoneAlias;
        to.boneAliasLocalOffset = from.boneAliasLocalOffset;
        to.boneOnTarget = from.boneOnTarget;
        to.follow = from.follow;
        to.inheritRotation = from.inheritRotation;
        to.spawnEuler = from.spawnEuler;
        to.rotPerSecondEuler = from.rotPerSecondEuler;
        to.rotEmitter = from.rotEmitter;
        to.selfRotation = from.selfRotation;
        to.directional = from.directional;
        to.skillWorldHitAtRetailCylinderCenter = from.skillWorldHitAtRetailCylinderCenter;
    }
}