#if UNITY_EDITOR
using System;
using UnityEngine;

/// <summary>
/// UE2 <c>EParticleStartLocationShape</c> (Interlude Engine.u):
/// Box=0, Sphere=1, Polar=2, All=3.
/// Unified playback uses <c>_HeLocationShape</c> for the enum and legacy
/// <c>_FullTlsShape</c> / <c>_UsePolar</c> as booleans for the TLS polar RNG branch.
/// </summary>
public static class L2EffectStartLocationShapeUtil
{
    public const int Box = 0;
    public const int Sphere = 1;
    public const int Polar = 2;
    public const int All = 3;

    /// <summary>
    /// Legacy sprite/mesh <c>_FullTlsShape</c> and beam <c>_UsePolar</c>:
    /// 1 = use polar TLS / beam polar spawn (not "All" as its own third enum value).
    /// 0 = box <c>StartLocationRange</c> TLS path. Sphere uses <c>_HeLocationShape==1</c> post-pass.
    /// PTLS_All (3) sets legacy polar TLS to 1 per Engine (polar stream + box; sphere is separate).
    /// </summary>
    public static float LegacyPolarTlsFlag(int heLocationShapeOrdinal)
    {
        return heLocationShapeOrdinal == Polar || heLocationShapeOrdinal == All ? 1f : 0f;
    }

    public static bool TryResolveHeLocationShapeOrdinal(
        UcEmitterDefinition emitter,
        out int ordinal,
        out string normalizedShape)
    {
        ordinal = Box;
        normalizedShape = string.Empty;
        if (emitter == null)
        {
            return false;
        }

        normalizedShape = L2EffectUcEmitterParser.NormalizeStartLocationShape(
            emitter.StartLocationShape ?? string.Empty);
        switch (normalizedShape)
        {
            case "PTLS_Box":
                ordinal = Box;
                return true;
            case "PTLS_Sphere":
                ordinal = Sphere;
                return true;
            case "PTLS_Polar":
                ordinal = Polar;
                return true;
            case "PTLS_All":
                ordinal = All;
                return true;
            default:
                if (string.IsNullOrWhiteSpace(emitter.StartLocationShape) &&
                    StartLocationPolarRangeIsNonempty(emitter))
                {
                    // UE2: non-zero StartLocationPolarRange without StartLocationShape => PTLS_Polar.
                    ordinal = Polar;
                    normalizedShape = "PTLS_Polar";
                    return true;
                }

                return false;
        }
    }

    /// <summary>
    /// Any axis of <see cref="UcEmitterDefinition.StartLocationPolarRange"/> is non-degenerate
    /// (Interlude UC omits explicit StartLocationShape when polar ranges are authored).
    /// </summary>
    public static bool StartLocationPolarRangeIsNonempty(UcEmitterDefinition emitter)
    {
        if (emitter == null)
        {
            return false;
        }

        UcVectorRange polar = emitter.StartLocationPolarRange;
        return PolarAxisRangeIsNonempty(polar.X) ||
               PolarAxisRangeIsNonempty(polar.Y) ||
               PolarAxisRangeIsNonempty(polar.Z);
    }

    static bool PolarAxisRangeIsNonempty(UcRange range)
    {
        return range.Max > 0f || range.Min > 0f || range.Max > range.Min;
    }

    public static void LogUnknownShape(string effectClassName, UcEmitterDefinition emitter)
    {
        Debug.LogError(
            "[L2EffectGenerator] " + (effectClassName ?? "?") + "/" + (emitter?.EmitterName ?? "?") +
            ": unknown StartLocationShape '" + (emitter?.StartLocationShape ?? "") +
            "'; treating as PTLS_Box (0).");
    }

    public static void LogPolarRadiusMissing(string effectClassName, UcEmitterDefinition emitter)
    {
        UcRange z = emitter.StartLocationPolarRange.Z;
        Debug.LogError(
            "[L2EffectGenerator] " + (effectClassName ?? "?") + "/" + emitter.EmitterName +
            ": StartLocationShape=PTLS_Polar but StartLocationPolarRange.Z min/max are both zero.");
    }

    public static bool PolarRadiusIsNonempty(UcEmitterDefinition emitter)
    {
        UcRange z = emitter.StartLocationPolarRange.Z;
        return PolarAxisRangeIsNonempty(z);
    }
}
#endif