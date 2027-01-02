using System;
using System.Globalization;

/// <summary>
/// UE2 StaticMeshActor display and Lineage LOD fields from the tile t3d (#1688).
/// Defaults match <c>Engine.u/StaticMeshActor.uc</c> / <c>Actor.uc</c>.
/// </summary>
public struct L2StaticMeshActorRenderDefaults
{
    public bool bUnlit;
    public bool bShadowCast;
    public bool bStaticLighting;
    public bool bIgnoredRange;
    public bool hasL2LodViewDuration;
    public float l2LodViewDuration;
    public bool hasL2CurrentLod;
    public int l2CurrentLod;
    public bool hasRangeForIgnoredRange;
    public float rangeForIgnoredRangeUu;
    public bool hasStaticMeshInstance;

    public static L2StaticMeshActorRenderDefaults StaticMeshActorDefaults() => new L2StaticMeshActorRenderDefaults
    {
        bUnlit = false,
        bShadowCast = true,
        bStaticLighting = true,
        bIgnoredRange = false,
        hasL2LodViewDuration = false,
        l2LodViewDuration = 0f,
        hasL2CurrentLod = false,
        l2CurrentLod = 0,
        hasRangeForIgnoredRange = false,
        rangeForIgnoredRangeUu = 0f,
    };

    /// <summary>Apply one trimmed t3d property line; returns false when the line is not a render flag.</summary>
    public static bool TryApplyT3dLine(ref L2StaticMeshActorRenderDefaults target, string trimmedLine)
    {
        if (trimmedLine.StartsWith("bUnlit=", StringComparison.Ordinal))
        {
            target.bUnlit = ParseT3dBool(trimmedLine);
            return true;
        }
        if (trimmedLine.StartsWith("bShadowCast=", StringComparison.Ordinal))
        {
            target.bShadowCast = ParseT3dBool(trimmedLine);
            return true;
        }
        if (trimmedLine.StartsWith("bStaticLighting=", StringComparison.Ordinal))
        {
            target.bStaticLighting = ParseT3dBool(trimmedLine);
            return true;
        }
        if (trimmedLine.StartsWith("bIgnoredRange=", StringComparison.Ordinal))
        {
            target.bIgnoredRange = ParseT3dBool(trimmedLine);
            return true;
        }
        if (trimmedLine.StartsWith("L2LodViewDuration=", StringComparison.Ordinal))
        {
            target.hasL2LodViewDuration = true;
            target.l2LodViewDuration = ParseFloatAfterEquals(trimmedLine);
            return true;
        }
        if (trimmedLine.StartsWith("L2CurrentLod=", StringComparison.Ordinal))
        {
            target.hasL2CurrentLod = true;
            target.l2CurrentLod = (int)ParseFloatAfterEquals(trimmedLine);
            return true;
        }
        if (trimmedLine.StartsWith("RangeForIgnoredRange=", StringComparison.Ordinal))
        {
            target.hasRangeForIgnoredRange = true;
            target.rangeForIgnoredRangeUu = ParseFloatAfterEquals(trimmedLine);
            return true;
        }
        if (trimmedLine.StartsWith("StaticMeshInstance=", StringComparison.Ordinal))
        {
            string value = trimmedLine.Substring("StaticMeshInstance=".Length).Trim();
            target.hasStaticMeshInstance = !value.Equals("None", StringComparison.OrdinalIgnoreCase);
            return true;
        }
        return false;
    }

    static bool ParseT3dBool(string line)
    {
        int eq = line.IndexOf('=');
        if (eq < 0)
            throw new FormatException("not a t3d bool line: " + line);
        string value = line.Substring(eq + 1).Trim();
        if (value.Equals("True", StringComparison.OrdinalIgnoreCase) || value == "1")
            return true;
        if (value.Equals("False", StringComparison.OrdinalIgnoreCase) || value == "0")
            return false;
        throw new FormatException("unrecognized t3d bool value '" + value + "' in: " + line);
    }

    static float ParseFloatAfterEquals(string line)
    {
        int eq = line.IndexOf('=');
        if (eq < 0)
            throw new FormatException("not a t3d float line: " + line);
        return float.Parse(line.Substring(eq + 1).Trim(), CultureInfo.InvariantCulture);
    }
}