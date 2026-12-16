using System;

/// <summary>
/// Shared rules for shipped L2 animation clip / take names (UKX <c>mesh.ao|Seq</c>, Resources <c>mesh.ao_take</c>).
/// </summary>
public static class InterludeAnimClipNameParse
{
    public static string StripCloneSuffix(string clipName)
    {
        if (string.IsNullOrEmpty(clipName))
            return clipName;
        if (clipName.EndsWith("(Clone)", StringComparison.Ordinal))
            return clipName.Substring(0, clipName.Length - 7).Trim();
        return clipName;
    }

    /// <summary>Official AnimTween sequence id carried by a clip display name or Resources take file name.</summary>
    public static string AnimTweenSequenceFromClipName(string clipName)
    {
        string stripped = StripCloneSuffix(clipName);
        if (string.IsNullOrEmpty(stripped))
            return null;

        int pipe = stripped.LastIndexOf('|');
        if (pipe >= 0 && pipe < stripped.Length - 1)
            return stripped.Substring(pipe + 1);

        int ao = stripped.LastIndexOf(".ao_", StringComparison.OrdinalIgnoreCase);
        if (ao >= 0 && ao + 4 < stripped.Length)
            return stripped.Substring(ao + 4);

        return stripped;
    }

    /// <summary>
    /// Resources take suffix after <c>{meshStem}.ao_</c> (may itself contain <c>.ao_</c> for LineageNPCs exports).
    /// </summary>
    public static bool TryResourcesTakeSuffix(string clipFileStem, string clipFileNameWithoutExtension, out string resourcesTake)
    {
        resourcesTake = null;
        if (string.IsNullOrEmpty(clipFileStem) || string.IsNullOrEmpty(clipFileNameWithoutExtension))
            return false;

        string prefix = clipFileStem + ".ao_";
        if (!clipFileNameWithoutExtension.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
            return false;

        resourcesTake = clipFileNameWithoutExtension.Substring(prefix.Length);
        return resourcesTake.Length > 0;
    }
}