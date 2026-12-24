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
            return true;
        }

        Debug.LogError(
            LogTag + " could not resolve wait clip race=" + raceName
            + " weaponSuffix=" + (effectiveWeapon ?? "(null)")
            + " meshAnim=" + meshAnim
            + " expected under Resources/" + profile.Folder);
        return false;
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

    public static readonly string[] LobbyWeaponTokensForTests =
    {
        "hand", "1hs", "2hs", "bow", "dual", "pole", "fist",
    };
}