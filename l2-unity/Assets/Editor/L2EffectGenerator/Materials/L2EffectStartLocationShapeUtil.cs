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
                return false;
        }
    }

    public static void LogUnknownShape(string effectClassName, UcEmitterDefinition emitter)
    {
        Debug.LogError(
            "[L2EffectGenerator] " + (effectClassName ?? "?") + "/" + (emitter?.EmitterName ?? "?") +
            ": unknown or missing StartLocationShape '" + (emitter?.StartLocationShape ?? "") +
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
        return z.Max > 0f || z.Min > 0f;
    }
}
#endif