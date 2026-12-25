using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Resolves lobby wait/walk locomotion clips for player races without loading combat override controllers.
/// </summary>
public static class LobbyPlayerWaitClipResolver
{
    public const string LogTag = "[LobbyWaitClip]";

    public static bool TryGetResourcesPath(
        CharacterRaceAnimation race,
        string weaponSuffix,
        out string resourcesPathWithoutExtension) =>
        TryGetResourcesPath(race, weaponSuffix, PlayerLocomotionPose.WaitFamily, out resourcesPathWithoutExtension);

    public static bool TryGetResourcesPath(
        CharacterRaceAnimation race,
        string weaponSuffix,
        string locomotionFamily,
        out string resourcesPathWithoutExtension)
    {
        resourcesPathWithoutExtension = null;
        if (TryResolvePrimaryPath(
                race,
                weaponSuffix,
                locomotionFamily,
                out resourcesPathWithoutExtension,
                out bool usedCatalogFallback))
        {
            if (usedCatalogFallback)
            {
                Debug.LogWarning(
                    LogTag + " AnimTween miss for race=" + race
                    + " weaponSuffix=" + (weaponSuffix ?? "(null)")
                    + " gait=" + locomotionFamily
                    + " — fell back to catalog hand Resources path " + resourcesPathWithoutExtension);
            }

            return true;
        }

        return false;
    }

    public static bool TryBuildPreloadEntry(
        CharacterRaceAnimation race,
        string weaponToken,
        out LobbyWaitClipPreloadEntry waitEntry,
        out LobbyWaitClipPreloadEntry walkEntry)
    {
        waitEntry = null;
        walkEntry = null;
        if (!TryBuildPreloadEntryForGait(race, weaponToken, PlayerLocomotionPose.WaitFamily, out waitEntry))
            return false;
        if (!TryBuildPreloadEntryForGait(race, weaponToken, PlayerLocomotionPose.WalkFamily, out walkEntry))
            return false;
        return true;
    }

    static bool TryBuildPreloadEntryForGait(
        CharacterRaceAnimation race,
        string weaponToken,
        string locomotionFamily,
        out LobbyWaitClipPreloadEntry entry)
    {
        entry = null;
        if (!TryGetResourcesPath(race, weaponToken, locomotionFamily, out string primary))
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
        string locomotionFamily,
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
                + " weaponSuffix=" + (weaponSuffix ?? "(null)")
                + " gait=" + locomotionFamily);
            return false;
        }

        string meshAnim = raceName + "_anim";
        string effectiveWeapon = NormalizeWeaponSuffix(weaponSuffix);
        AnimTweenTable table = TablePacketServices.AnimTweens;
        if (table != null
            && table.TryResolveLocomotionSequence(meshAnim, locomotionFamily, effectiveWeapon, out string animTweenSequence)
            && InterludeAnimResourceTakeTable.TryGetResourcesTakeName(meshAnim, animTweenSequence, out string take))
        {
            resourcesPathWithoutExtension = InterludeAnimationClipResolver.BuildResourcesPath(
                profile.Folder,
                profile.MeshStem,
                take);
            return true;
        }

        if (PlayerLocomotionBodyCatalog.TryGet(race, out PlayerLocomotionBodyCatalog.Row row))
        {
            string catalogPath = locomotionFamily == PlayerLocomotionPose.WalkFamily
                ? row.WalkHandClipResources
                : row.WaitHandClipResources;
            if (!string.IsNullOrEmpty(catalogPath))
            {
                resourcesPathWithoutExtension = catalogPath;
                usedCatalogFallback = effectiveWeapon != null;
                return true;
            }
        }

        Debug.LogError(
            LogTag + " could not resolve " + locomotionFamily + " clip race=" + raceName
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

    /// <summary>
    /// True when an armed pawn's wait or walk clip cannot come from AnimTween (table not loaded yet, or no row)
    /// and the resolver falls back to the unarmed hand clip. Such a result must not be cached.
    /// </summary>
    public static bool UsesHandCatalogFallback(CharacterRaceAnimation race, string weaponToken)
    {
        if (NormalizeWeaponSuffix(weaponToken) == null)
            return false;
        return GaitUsesHandCatalogFallback(race, weaponToken, PlayerLocomotionPose.WaitFamily)
            || GaitUsesHandCatalogFallback(race, weaponToken, PlayerLocomotionPose.WalkFamily);
    }

    static bool GaitUsesHandCatalogFallback(
        CharacterRaceAnimation race,
        string weaponToken,
        string locomotionFamily)
    {
        if (!TryResolvePrimaryPath(
                race,
                weaponToken,
                locomotionFamily,
                out string _,
                out bool usedCatalogFallback))
        {
            return false;
        }

        return usedCatalogFallback;
    }

    public static AnimationClip Load(CharacterRaceAnimation race, string weaponSuffix) =>
        Load(race, weaponSuffix, PlayerLocomotionPose.WaitFamily);

    public static AnimationClip LoadWalk(CharacterRaceAnimation race, string weaponSuffix) =>
        Load(race, weaponSuffix, PlayerLocomotionPose.WalkFamily);

    public static AnimationClip Load(
        CharacterRaceAnimation race,
        string weaponSuffix,
        string locomotionFamily)
    {
        string raceName = race.ToString();
        if (!TryGetResourcesPath(race, weaponSuffix, locomotionFamily, out string path))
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
            + " gait=" + locomotionFamily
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