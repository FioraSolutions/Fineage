using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Resolves lobby wait locomotion clips for player races without loading combat override controllers.
/// </summary>
public static class LobbyPlayerWaitClipResolver
{
    public const string LogTag = "[LobbyWaitClip]";

    public static bool TryGetResourcesPath(
        CharacterRaceAnimation race,
        string weaponSuffix,
        out string resourcesPathWithoutExtension)
    {
        resourcesPathWithoutExtension = null;
        if (TryResolvePrimaryPath(race, weaponSuffix, out resourcesPathWithoutExtension, out bool usedCatalogFallback))
        {
            if (usedCatalogFallback)
            {
                Debug.LogWarning(
                    LogTag + " AnimTween miss for race=" + race
                    + " weaponSuffix=" + (weaponSuffix ?? "(null)")
                    + " — fell back to catalog wait_hand Resources path " + resourcesPathWithoutExtension);
            }

            return true;
        }

        return false;
    }

    public static bool TryBuildPreloadEntry(
        CharacterRaceAnimation race,
        string weaponToken,
        out LobbyWaitClipPreloadEntry entry)
    {
        entry = null;
        if (!TryGetResourcesPath(race, weaponToken, out string primary))
            return false;

        var paths = new List<string> { primary };
        TryAddAlternateStemPath(race, primary, paths);
        entry = new LobbyWaitClipPreloadEntry
        {
            CacheKey = primary,
            ResourcePathsWithoutExtension = paths,
        };
        return true;
    }

    static bool TryResolvePrimaryPath(
        CharacterRaceAnimation race,
        string weaponSuffix,
        out string resourcesPathWithoutExtension,
        out bool usedCatalogFallback)
    {
        resourcesPathWithoutExtension = null;
        usedCatalogFallback = false;
        string raceName = race.ToString();
        SkillAnimationDatabase.RaceClipProfile profile = SkillAnimationDatabase.ResolveRaceProfile(raceName);
        if (profile == null)
        {
            Debug.LogError(
                LogTag + " no RaceClipProfile row race=" + raceName
                + " weaponSuffix=" + (weaponSuffix ?? "(null)"));
            return false;
        }

        string meshAnim = raceName + "_anim";
        string effectiveWeapon = NormalizeWeaponSuffix(weaponSuffix);
        AnimTweenTable table = TablePacketServices.AnimTweens;
        if (table != null
            && table.TryResolveLocomotionSequence(meshAnim, "wait", effectiveWeapon, out string animTweenSequence)
            && InterludeAnimResourceTakeTable.TryGetResourcesTakeName(meshAnim, animTweenSequence, out string take))
        {
            resourcesPathWithoutExtension = InterludeAnimationClipResolver.BuildResourcesPath(
                profile.Folder,
                profile.MeshStem,
                take);
            return true;
        }

        if (PlayerLocomotionBodyCatalog.TryGet(race, out PlayerLocomotionBodyCatalog.Row row)
            && !string.IsNullOrEmpty(row.WaitHandClipResources))
        {
            resourcesPathWithoutExtension = row.WaitHandClipResources;
            usedCatalogFallback = effectiveWeapon != null;
            return true;
        }

        Debug.LogError(
            LogTag + " could not resolve wait clip race=" + raceName
            + " weaponSuffix=" + (effectiveWeapon ?? "(null)")
            + " meshAnim=" + meshAnim
            + " expected under Resources/" + profile.Folder);
        return false;
    }

    static void TryAddAlternateStemPath(
        CharacterRaceAnimation race,
        string primaryPath,
        ICollection<string> paths)
    {
        if (string.IsNullOrEmpty(primaryPath))
            return;
        SkillAnimationDatabase.RaceClipProfile profile =
            SkillAnimationDatabase.ResolveRaceProfile(race.ToString());
        if (profile == null || string.IsNullOrEmpty(profile.AlternateMeshStem))
            return;
        if (!primaryPath.Contains(profile.MeshStem))
            return;
        string alternate = primaryPath.Replace(profile.MeshStem, profile.AlternateMeshStem);
        if (!string.Equals(alternate, primaryPath, System.StringComparison.Ordinal))
            paths.Add(alternate);
    }

    public static AnimationClip Load(CharacterRaceAnimation race, string weaponSuffix)
    {
        string raceName = race.ToString();
        if (!TryGetResourcesPath(race, weaponSuffix, out string path))
            return null;

        AnimationClip clip = Resources.Load<AnimationClip>(path);
        if (clip != null)
            return clip;

        SkillAnimationDatabase.RaceClipProfile profile = SkillAnimationDatabase.ResolveRaceProfile(raceName);
        if (profile != null && !string.IsNullOrEmpty(profile.AlternateMeshStem))
        {
            string alternatePath = path.Replace(profile.MeshStem, profile.AlternateMeshStem);
            clip = Resources.Load<AnimationClip>(alternatePath);
            if (clip != null)
                return clip;
        }

        Debug.LogError(
            LogTag + " missing AnimationClip race=" + raceName
            + " weaponSuffix=" + (weaponSuffix ?? "(null)")
            + " resourcesPath=" + path);
        return null;
    }

    public static string NormalizeWeaponSuffix(string weaponSuffix)
    {
        if (string.IsNullOrEmpty(weaponSuffix) || weaponSuffix == "hand")
            return null;
        return weaponSuffix.Trim().ToLowerInvariant();
    }
}