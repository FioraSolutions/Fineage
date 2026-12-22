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

    /// <summary>
    /// Official AnimTween sequence id carried by a shipped clip display name or Resources take suffix.
    /// </summary>
    /// <exception cref="InvalidOperationException">
    /// Name is not a UKX pipe take, not a Resources <c>.ao_</c> take, and not a bare AnimTween sequence id.
    /// </exception>
    public static string AnimTweenSequenceFromClipName(string clipName)
    {
        string stripped = StripCloneSuffix(clipName);
        if (string.IsNullOrEmpty(stripped))
        {
            throw new InvalidOperationException(
                "InterludeAnimClipNameParse: empty clip name after stripping Clone suffix.");
        }

        int pipe = stripped.LastIndexOf('|');
        if (pipe >= 0)
        {
            if (pipe >= stripped.Length - 1)
            {
                throw new InvalidOperationException(
                    "InterludeAnimClipNameParse: UKX pipe take has no sequence after '|' in clip=\""
                    + clipName + "\".");
            }

            return stripped.Substring(pipe + 1);
        }

        int ao = stripped.LastIndexOf(".ao_", StringComparison.OrdinalIgnoreCase);
        if (ao >= 0)
        {
            if (ao + 4 >= stripped.Length)
            {
                throw new InvalidOperationException(
                    "InterludeAnimClipNameParse: Resources take has empty suffix after '.ao_' in clip=\""
                    + clipName + "\".");
            }

            string suffix = stripped.Substring(ao + 4);
            while (suffix.StartsWith("ao_", StringComparison.OrdinalIgnoreCase) && suffix.Length > 3)
                suffix = suffix.Substring(3);
            return suffix;
        }

        // Player Animator slots and EditMode fixtures use AnimTween sequence ids directly as clip.name
        // (e.g. Walk_1HS_FDarkElf) — no mesh.ao_ prefix in the Unity clip object name.
        if (IsBareAnimTweenSequenceId(stripped))
            return stripped;

        throw new InvalidOperationException(
            "InterludeAnimClipNameParse: clip name is not UKX mesh.ao|Seq, not Resources mesh.ao_take,"
            + " and not a bare AnimTween sequence id. clip=\"" + clipName + "\".");
    }

    static bool IsBareAnimTweenSequenceId(string name)
    {
        if (name.IndexOf('.') >= 0)
            return false;
        if (name.IndexOf('\\') >= 0 || name.IndexOf('/') >= 0)
            return false;
        return true;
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