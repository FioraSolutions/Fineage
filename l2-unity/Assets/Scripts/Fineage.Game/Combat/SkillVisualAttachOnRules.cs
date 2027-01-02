using System;
using System.Globalization;
using System.Text.RegularExpressions;

/// <summary>
/// Shared LineageSkillEffect.u attach_on rules for runtime (SkillVisualCatalog) and the L2 effect generator launch table.
/// </summary>
public static class SkillVisualAttachOnRules
{
    static readonly Regex RelativeRotationRegex = new Regex(
        @"RelativeRotation=\(\s*pitch\s*=\s*(-?\d+(?:\.\d+)?)\s*,\s*yaw\s*=\s*(-?\d+(?:\.\d+)?)\s*,\s*roll\s*=\s*(-?\d+(?:\.\d+)?)\s*\)",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant | RegexOptions.Compiled);

    /// <summary>
    /// Trail attach (attach_on=9 / <c>AM_TRAIL</c>) on the caster when <paramref name="onTarget"/> is false.
    /// Matches <c>L2EffectSkillLaunchTable.ResolveAttachment</c> for PHYS_Trail placement.
    /// </summary>
    public static EffectAttachmentPoint ResolveAttachOnNineTrail(
        string phase,
        string effectClass,
        bool onTarget = true,
        string fineageCastingTaSocket = null)
    {
        string suffix = EffectClassSuffix(effectClass);
        if (IsShotPhase(phase) && string.Equals(suffix, "_cs", StringComparison.OrdinalIgnoreCase))
            return EffectAttachmentPoint.CasterTrail;

        // _ta (PHYS_Trailer): shot/explosion/union_target buff rings use cylinder center (#3536 / #3569).
        // Casting/channeling: default cylinder center (#3572). Override via socket-overrides TSV (#2746).
        if (string.Equals(suffix, "_ta", StringComparison.OrdinalIgnoreCase))
        {
            if (IsShotLikeImpactPhase(phase))
                return onTarget ? EffectAttachmentPoint.TargetCenter : EffectAttachmentPoint.CasterCenter;

            if (IsCastBoundPhase(phase))
            {
                SkillEffectPlacementFineageSockets.RequireKnownCastingTaSocket(
                    fineageCastingTaSocket,
                    skillId: 0,
                    phase,
                    effectClass);
                if (string.Equals(
                        fineageCastingTaSocket,
                        SkillEffectPlacementFineageSockets.WeaponTrail,
                        StringComparison.OrdinalIgnoreCase))
                {
                    return onTarget ? EffectAttachmentPoint.TargetTrail : EffectAttachmentPoint.CasterTrail;
                }
            }

            return onTarget ? EffectAttachmentPoint.TargetCenter : EffectAttachmentPoint.CasterCenter;
        }

        if (IsShotLikeImpactPhase(phase))
            return EffectAttachmentPoint.TargetTrail;

        return string.Equals(suffix, "_ca", StringComparison.Ordinal)
            ? EffectAttachmentPoint.CasterRoot
            : EffectAttachmentPoint.CasterTrail;
    }

    /// <summary>Generator parity / launch rows: resolve socket from placement when only skill_id is known.</summary>
    public static EffectAttachmentPoint ResolveAttachOnNineTrail(
        string phase,
        string effectClass,
        bool onTarget,
        int skillId)
    {
        string socket = null;
        if (skillId > 0 &&
            SkillEffectPlacementFineageSockets.TryGetCastingTaSocket(
                skillId,
                NormalizeLaunchPhase(phase),
                effectClass,
                out string fromTable))
        {
            socket = fromTable;
            SkillEffectPlacementFineageSockets.RequireKnownCastingTaSocket(
                socket,
                skillId,
                NormalizeLaunchPhase(phase),
                effectClass);
        }

        return ResolveAttachOnNineTrail(phase, effectClass, onTarget, socket);
    }

    /// <summary>Generator launch phases (CastingAction) → catalog phases (casting).</summary>
    public static string NormalizeLaunchPhase(string launchPhase)
    {
        if (string.IsNullOrEmpty(launchPhase))
            return string.Empty;
        if (launchPhase.EndsWith("Action", StringComparison.OrdinalIgnoreCase))
            return launchPhase.Substring(0, launchPhase.Length - 6).ToLowerInvariant();
        return launchPhase.ToLowerInvariant();
    }

    public static bool TryParseRelativeRotation(
        string serializedProps,
        out float pitch,
        out float yaw,
        out float roll)
    {
        pitch = yaw = roll = 0f;
        if (string.IsNullOrEmpty(serializedProps))
            return false;

        Match match = RelativeRotationRegex.Match(serializedProps);
        if (!match.Success)
            return false;

        if (!TryParseUeRotatorComponent(match.Groups[1].Value, out pitch) ||
            !TryParseUeRotatorComponent(match.Groups[2].Value, out yaw) ||
            !TryParseUeRotatorComponent(match.Groups[3].Value, out roll))
        {
            return false;
        }

        return true;
    }

    public static string EffectClassSuffix(string effectClass)
    {
        if (string.IsNullOrEmpty(effectClass))
            return string.Empty;
        int underscore = effectClass.LastIndexOf('_');
        return underscore < 0 || underscore >= effectClass.Length - 1
            ? string.Empty
            : effectClass.Substring(underscore);
    }

    /// <summary>
    /// Cast-root presentation lifetime (#3052): cast/channel phases plus caster-attached stationary shot parts
    /// (e.g. Wind Walk m_u010_c attach_on=9) that outlive server hit without being flying projectiles.
    /// </summary>
    public static bool ContributesToCastPresentationLifetime(SkillVisualAction action)
    {
        if (action == null)
        {
            return false;
        }

        if (IsCastBoundPhase(action.Phase))
        {
            return true;
        }

        return IsCasterAttachedSustainedShot(action);
    }

    public static bool IsCasterAttachedSustainedShot(SkillVisualAction action)
    {
        if (action == null || action.OnTarget || action.Kind == SkillVisualPartKind.Projectile)
        {
            return false;
        }

        return IsShotPhase(action.Phase);
    }

    static bool IsCastBoundPhase(string phase)
    {
        if (string.IsNullOrEmpty(phase))
        {
            return false;
        }

        return string.Equals(phase, "casting", StringComparison.OrdinalIgnoreCase) ||
            string.Equals(phase, "cast", StringComparison.OrdinalIgnoreCase) ||
            string.Equals(phase, "channeling", StringComparison.OrdinalIgnoreCase) ||
            string.Equals(phase, "channel", StringComparison.OrdinalIgnoreCase);
    }

    static bool IsShotPhase(string phase) =>
        string.Equals(phase, "shot", StringComparison.OrdinalIgnoreCase);

    static bool IsExplosionPhase(string phase) =>
        string.Equals(phase, "explosion", StringComparison.OrdinalIgnoreCase);

    /// <summary>Phases where attach_on=9 trail on the skill target uses <see cref="EffectAttachmentPoint.TargetTrail"/>.</summary>
    static bool IsShotLikeImpactPhase(string phase) =>
        IsShotPhase(phase) ||
        IsExplosionPhase(phase) ||
        string.Equals(phase, "union_target", StringComparison.OrdinalIgnoreCase);

    static bool TryParseUeRotatorComponent(string text, out float value)
    {
        return float.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out value);
    }
}