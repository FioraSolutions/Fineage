using System;
using System.Collections.Generic;

/// <summary>
/// Maps a Unity clip name to one MeshAnimation's sequence.
/// A sequence name that exists on more than one MeshAnimation is not a match
/// unless the owner's animation is known. Other packages are not played.
/// </summary>
public static class AnimNotifySequenceResolver
{
    public static bool TryResolve(string clipName, string animationHint, out string sequence, out string error) =>
        TryResolve(clipName, animationHint, out _, out sequence, out _, out error);

    public static bool TryResolve(
        string clipName,
        string animationHint,
        out string animation,
        out string sequence,
        out string error) =>
        TryResolve(clipName, animationHint, out animation, out sequence, out _, out error);

    public static bool TryResolve(
        string clipName,
        string animationHint,
        out string animation,
        out string sequence,
        out bool hasNotifyRows,
        out string error)
    {
        animation = null;
        sequence = null;
        hasNotifyRows = false;
        error = null;
        AnimNotifyTable.Load();
        if (!string.IsNullOrEmpty(AnimNotifyTable.LoadError))
        {
            error = AnimNotifyTable.LoadError;
            return false;
        }

        if (string.IsNullOrEmpty(clipName))
        {
            error = "AnimNotifyPlayback: empty clip name, cannot bind a sequence.";
            return false;
        }

        string stripped = StripCloneSuffix(clipName);
        string sequenceFromTake = InterludeAnimClipNameParse.AnimTweenSequenceFromClipName(stripped);
        // npcgrp mesh stem can invent keltir_anim while the ukx package is Fox_anim and
        // the baked take is young_fox_m00.ao_Walk — resolve an existing MeshAnimation first.
        string owner = ResolveExistingOwner(animationHint, stripped);
        if (TryTakeExact(sequenceFromTake, owner, clipName, out animation, out sequence, out error))
        {
            if (sequence != null)
            {
                hasNotifyRows = true;
                return true;
            }

            return false;
        }

        if (error != null)
            return false;

        string best = null;
        int bestScore = -1;
        int ties = 0;
        foreach (string name in AnimNotifyTable.SequenceKeys)
        {
            if (owner != null && !AnimNotifyTable.AnimationHasSequence(owner, name))
                continue;
            int score = Score(sequenceFromTake, name, owner);
            if (score < 0)
                continue;
            if (score > bestScore)
            {
                best = name;
                bestScore = score;
                ties = 1;
            }
            else if (score == bestScore)
            {
                ties++;
            }
        }

        if (best != null && ties == 1)
        {
            if (owner == null
                && AnimNotifyTable.TryGetAnimations(best, out IReadOnlyList<string> owners)
                && owners.Count > 1)
            {
                error = FormatShared(best, clipName, owners);
                return false;
            }

            animation = owner;
            if (animation == null
                && AnimNotifyTable.TryGetAnimations(best, out IReadOnlyList<string> single)
                && single.Count == 1)
                animation = single[0];
            sequence = best;
            hasNotifyRows = true;
            return true;
        }

        if (best != null && ties > 1)
        {
            if (TryResolveNotifylessOfficialSequence(owner, animationHint, sequenceFromTake, out animation, out sequence))
            {
                hasNotifyRows = false;
                return true;
            }

            error = "AnimNotifyPlayback: ambiguous sequence for clip=\"" + clipName
                + "\"" + (string.IsNullOrEmpty(animationHint) ? "" : " animation=\"" + animationHint + "\"")
                + " matches=" + ties + " score=" + bestScore + ".";
            return false;
        }

        if (AnimNotifyTable.IsLoaded
            && string.IsNullOrEmpty(AnimNotifyTable.LoadError)
            && TryResolveNotifylessOfficialSequence(owner, animationHint, sequenceFromTake, out animation, out sequence))
        {
            hasNotifyRows = false;
            return true;
        }

        error = "AnimNotifyPlayback: no official sequence for clip=\"" + clipName + "\""
            + (string.IsNullOrEmpty(animationHint) ? "" : " animation=\"" + animationHint + "\"")
            + ".";
        return false;
    }

    /// <summary>
    /// Prefer an official MeshAnimation that exists in the notify table.
    /// When npcgrp/mesh invents <c>keltir_anim</c> but the take stem is <c>young_fox_m00</c>,
    /// strip leading stem tokens until <c>Fox_anim</c> (or another existing package) matches.
    /// </summary>
    public static string ResolveExistingOwner(string animationHint, string clipName)
    {
        AnimNotifyTable.Load();

        // 1. Authoritative SkeletalMesh -> MeshAnimation table first (e.g. ti_mi_tran_m00 -> ti_mi_riran_anim,
        // goblin_m00 -> Goblin_animation, hunter_gargoyle_m00 -> hunter_gargolye_anim, young_fox_m00 -> Fox_anim).
        string stem = ClipMeshStem(clipName);
        if (!string.IsNullOrEmpty(stem)
            && InterludeSkeletalMeshAnimationTable.TryGetMeshAnimation(stem, out string mapped))
        {
            if (AnimNotifyTable.TryCanonicalAnimationAny(mapped, out string mappedCanonical))
                return mappedCanonical;
            return mapped;
        }

        // 2. Explicit animationHint (e.g. player race MFighter_anim or OwnerMeshAnimation result).
        if (AnimNotifyTable.TryCanonicalAnimationAny(animationHint, out string canonical))
            return canonical;

        // 3. Exact DeriveMeshAnimKey(stem) without token-stripping fallback.
        if (!string.IsNullOrEmpty(stem))
        {
            string key = InterludeAnimationClipResolver.DeriveMeshAnimKey(stem);
            if (AnimNotifyTable.TryCanonicalAnimationAny(key, out canonical))
                return canonical;
        }

        return string.IsNullOrEmpty(animationHint) ? null : animationHint;
    }

    static bool TryCanonicalAnimationOrAlias(string key, out string canonical)
    {
        if (AnimNotifyTable.TryCanonicalAnimation(key, out canonical))
            return true;
        if (!string.IsNullOrEmpty(key)
            && key.EndsWith("_anim", StringComparison.OrdinalIgnoreCase)
            && AnimNotifyTable.TryCanonicalAnimation(key + "ation", out canonical))
            return true;
        canonical = null;
        return false;
    }

    static string ClipMeshStem(string clipName)
    {
        if (string.IsNullOrEmpty(clipName))
            return null;
        int ao = clipName.IndexOf(".ao_", StringComparison.OrdinalIgnoreCase);
        if (ao <= 0)
            return null;
        return clipName.Substring(0, ao);
    }

    static bool TryResolveNotifylessOfficialSequence(
        string owner,
        string animationHint,
        string sequenceFromTake,
        out string animation,
        out string sequence)
    {
        animation = null;
        sequence = null;
        if (string.IsNullOrEmpty(sequenceFromTake))
            return false;

        string meshAnim = owner;
        if (string.IsNullOrEmpty(meshAnim)
            && AnimNotifyTable.TryCanonicalAnimationAny(animationHint, out string hinted))
            meshAnim = hinted;

        if (string.IsNullOrEmpty(meshAnim))
            return false;

        if (AnimNotifyTable.TryCanonicalSequenceInClockTable(
            meshAnim, sequenceFromTake, out string clockAnim, out string clockSeq))
        {
            animation = clockAnim;
            sequence = clockSeq;
            return true;
        }

        if (!InterludeAnimResourceTakeTable.TryResolveOfficialAnimTweenSequence(
            meshAnim, sequenceFromTake, out string officialSequence))
            return false;

        animation = meshAnim;
        sequence = officialSequence;
        return true;
    }

    static bool TryTakeExact(
        string stripped,
        string owner,
        string clipName,
        out string animation,
        out string sequence,
        out string error)
    {
        animation = null;
        sequence = null;
        error = null;
        if (!AnimNotifyTable.TryGetAnimations(stripped, out IReadOnlyList<string> owners) || owners.Count == 0)
            return false;

        if (owner != null)
        {
            if (!AnimNotifyTable.AnimationHasSequence(owner, stripped))
                return false;
            animation = owner;
            sequence = CanonicalSequenceName(owner, stripped);
            return true;
        }

        if (owners.Count == 1)
        {
            animation = owners[0];
            sequence = CanonicalSequenceName(animation, stripped);
            return true;
        }

        error = FormatShared(stripped, clipName, owners);
        return true;
    }

    static string FormatShared(string sequence, string clipName, IReadOnlyList<string> owners)
    {
        string sample = owners.Count > 0 ? owners[0] : "";
        if (owners.Count > 1)
            sample = sample + ", " + owners[1];
        return "AnimNotifyPlayback: sequence=\"" + sequence + "\" is shared by "
            + owners.Count + " MeshAnimations (for example " + sample
            + ") and the owner MeshAnimation is missing. clip=\"" + clipName
            + "\". Other packages are not played.";
    }

    static string CanonicalSequenceName(string animation, string sequenceFromClip)
    {
        if (AnimNotifyTable.TryCanonicalSequenceForAnimation(animation, sequenceFromClip, out string canonical))
            return canonical;
        if (AnimNotifyTable.TryCanonicalSequence(sequenceFromClip, out canonical))
            return canonical;
        return sequenceFromClip;
    }

    static string StripCloneSuffix(string name)
    {
        if (name.EndsWith("(Clone)", StringComparison.Ordinal))
            return name.Substring(0, name.Length - 7).Trim();
        return name;
    }

    static int Score(string clip, string sequence, string animationHint)
    {
        if (string.Equals(clip, sequence, StringComparison.OrdinalIgnoreCase))
            return 100;
        if (!string.IsNullOrEmpty(animationHint)
            && sequence.IndexOf(animationHint, StringComparison.OrdinalIgnoreCase) < 0
            && animationHint.IndexOf(sequence, StringComparison.OrdinalIgnoreCase) < 0)
        {
            // Don't reject yet — animation hint is the MeshAnimation name (FDarkElf_anim),
            // sequence is Walk_1HS_FDarkElf. Filter by token later.
        }

        if (sequence.EndsWith("_" + clip, StringComparison.OrdinalIgnoreCase)
            || clip.EndsWith("_" + sequence, StringComparison.OrdinalIgnoreCase))
            return PreferHint(80, sequence, animationHint);
        if (sequence.StartsWith(clip + "_", StringComparison.OrdinalIgnoreCase)
            || clip.StartsWith(sequence + "_", StringComparison.OrdinalIgnoreCase))
            return PreferHint(70, sequence, animationHint);
        if (ContainsToken(sequence, clip) || ContainsToken(clip, sequence))
            return PreferHint(40, sequence, animationHint);
        return -1;
    }

    static int PreferHint(int score, string sequence, string animationHint)
    {
        if (string.IsNullOrEmpty(animationHint))
            return score;
        string token = animationHint;
        if (token.EndsWith("_anim", StringComparison.OrdinalIgnoreCase))
            token = token.Substring(0, token.Length - 5);
        if (sequence.IndexOf(token, StringComparison.OrdinalIgnoreCase) >= 0)
            return score + 15;
        return score;
    }

    static bool ContainsToken(string haystack, string needle)
    {
        if (string.IsNullOrEmpty(needle) || needle.Length < 4)
            return false;
        return haystack.IndexOf(needle, StringComparison.OrdinalIgnoreCase) >= 0;
    }
}