using System;
using UnityEngine;

/// <summary>
/// Single LineageWarrior.int → AnimTween → Resources path for player SpAtk combat clips (#2289 / DeepSeek review).
/// Parse errors and unknown weapon tokens throw naming body and state; callers must not re-parse SpAtk state elsewhere.
/// </summary>
public static class PlayerSpAtkLineageWarriorResolve
{
    public enum CatalogStatus
    {
        /// <summary>Not a player-body SpAtk state (NPC, override slot, unresolved name).</summary>
        NotPlayerSpAtk = 0,

        /// <summary>SpAtkNNAnimName[weapon] is not set in LineageWarrior.int (retail NAME_None).</summary>
        RetailEmptySlot = 1,

        /// <summary>The .int names a sequence this body's MeshAnimation does not contain (retail FindSeq fails, length 0).</summary>
        MissingInMesh = 2,

        /// <summary>AnimTween resolved the sequence; clip may or may not be imported yet.</summary>
        SequenceResolved = 3,
    }

    public readonly struct Lookup
    {
        public Lookup(
            bool isPlayerSpAtk,
            string normalizedState,
            string weaponToken,
            int spAtkNumber,
            string body,
            CatalogStatus catalogStatus,
            string animTweenSequence,
            string resourcesPathWithoutExtension)
        {
            IsPlayerSpAtk = isPlayerSpAtk;
            NormalizedState = normalizedState;
            WeaponToken = weaponToken;
            SpAtkNumber = spAtkNumber;
            Body = body;
            CatalogStatus = catalogStatus;
            AnimTweenSequence = animTweenSequence;
            ResourcesPathWithoutExtension = resourcesPathWithoutExtension;
        }

        public bool IsPlayerSpAtk { get; }
        public string NormalizedState { get; }
        public string WeaponToken { get; }
        public int SpAtkNumber { get; }
        public string Body { get; }
        public CatalogStatus CatalogStatus { get; }
        public string AnimTweenSequence { get; }
        public string ResourcesPathWithoutExtension { get; }

        public bool IsRetailEmptyPlayback =>
            CatalogStatus == CatalogStatus.RetailEmptySlot || CatalogStatus == CatalogStatus.MissingInMesh;
    }

    public readonly struct LoadResult
    {
        public LoadResult(CatalogStatus status, AnimationClip clip, string resourcesPathWithoutExtension)
        {
            Status = status;
            Clip = clip;
            ResourcesPathWithoutExtension = resourcesPathWithoutExtension;
        }

        public CatalogStatus Status { get; }
        public AnimationClip Clip { get; }
        public string ResourcesPathWithoutExtension { get; }
    }

    public static Lookup Analyze(string stateName, string raceName)
    {
        if (!TryNormalizeState(stateName, out string normalizedState, out int spAtkNumber, out string weaponToken))
            return new Lookup(false, stateName, null, 0, null, CatalogStatus.NotPlayerSpAtk, null, null);

        SkillAnimationDatabase.RaceClipProfile profile = SkillAnimationDatabase.ResolveRaceProfile(raceName);
        if (profile == null || !LineageWarriorAnimAlias.IsPlayerBody(profile.Race))
            return new Lookup(false, normalizedState, weaponToken, spAtkNumber, null, CatalogStatus.NotPlayerSpAtk, null, null);

        string body = profile.Race;
        if (!LineageWarriorAnimAlias.TryWeaponIndex(weaponToken, out int weaponIndex))
        {
            throw new InvalidOperationException(
                "[SkillAnimation] SpAtk state " + normalizedState + " body " + body +
                ": weapon token '" + weaponToken + "' is not a retail weapon index (hand/1HS/2HS/dual/pole/bow/dualfist)");
        }

        if (!LineageWarriorAnimAlias.TryGetSpAtk(body, spAtkNumber, weaponIndex, out string query))
        {
            return new Lookup(true, normalizedState, weaponToken, spAtkNumber, body, CatalogStatus.RetailEmptySlot, null, null);
        }

        string meshAnim = body + "_anim";
        AnimTweenTable table = RequireLoadedAnimTweens(normalizedState, body, meshAnim);
        if (!table.HasMeshAnimation(meshAnim))
        {
            throw new InvalidOperationException(
                "[SkillAnimation] SpAtk state " + normalizedState + " body " + body +
                ": AnimTween has no MeshAnimation '" + meshAnim + "' (retail FindSeq on an unknown mesh has no data; " +
                "expected rows in StreamingAssets/Data/Meta/AnimTween.txt)");
        }

        if (!table.TryResolveExactSequence(meshAnim, query, out string animTweenSequence))
        {
            return new Lookup(true, normalizedState, weaponToken, spAtkNumber, body, CatalogStatus.MissingInMesh, query, null);
        }

        string take = InterludeAnimResourceTakeTable.ResourcesTakeName(meshAnim, animTweenSequence);
        string[] meshStems = SkillAnimationDatabase.MeshStemsForRaceProfile(profile);
        string resourcesPath = InterludeAnimationClipResolver.BuildResourcesPath(profile.Folder, meshStems[0], take);
        return new Lookup(
            true, normalizedState, weaponToken, spAtkNumber, body,
            CatalogStatus.SequenceResolved, animTweenSequence, resourcesPath);
    }

    static AnimTweenTable RequireLoadedAnimTweens(string normalizedState, string body, string meshAnim)
    {
        AnimTweenTable table = TablePacketServices.AnimTweens;
        if (table == null || table.Count == 0)
        {
            throw new InvalidOperationException(
                "[SkillAnimation] SpAtk state " + normalizedState + " body " + body + " meshAnim " + meshAnim +
                ": AnimTween table is not loaded (StreamingAssets/Data/Meta/AnimTween.txt); call AnimTweenTable.Initialize first");
        }

        return table;
    }

    public static bool IsRetailEmptyPlayback(string stateName, string raceName)
    {
        Lookup lookup = Analyze(stateName, raceName);
        return lookup.IsPlayerSpAtk && lookup.IsRetailEmptyPlayback;
    }

    public static bool TryGetResourcesPath(string stateName, string raceName, out string resourcesPath)
    {
        Lookup lookup = Analyze(stateName, raceName);
        if (!lookup.IsPlayerSpAtk || lookup.CatalogStatus != CatalogStatus.SequenceResolved)
        {
            resourcesPath = null;
            return false;
        }

        resourcesPath = lookup.ResourcesPathWithoutExtension;
        return !string.IsNullOrEmpty(resourcesPath);
    }

    public static void ThrowIfClipNotImported(string stateName, string raceName, string expectedPath)
    {
        Lookup lookup = Analyze(stateName, raceName);
        if (!lookup.IsPlayerSpAtk || lookup.CatalogStatus != CatalogStatus.SequenceResolved)
            return;

        string path = lookup.ResourcesPathWithoutExtension;
        if (string.IsNullOrEmpty(path))
            path = expectedPath;

        throw new InvalidOperationException(
            "[SkillAnimation] body " + lookup.Body + " state " + lookup.NormalizedState +
            ": LineageWarrior.int names sequence " + lookup.AnimTweenSequence +
            " but its clip is not imported (expected Resources/" + path + ")");
    }

    public static string ResolveAnimTweenSequenceForNotify(string stateName, string raceName)
    {
        Lookup lookup = Analyze(stateName, raceName);
        if (!lookup.IsPlayerSpAtk || lookup.CatalogStatus != CatalogStatus.SequenceResolved)
            return null;
        return lookup.AnimTweenSequence;
    }

    public static LoadResult LoadCombatClip(
        string stateName,
        string raceName,
        bool logMissing,
        out bool definitiveMiss)
    {
        definitiveMiss = false;
        Lookup lookup = Analyze(stateName, raceName);
        if (!lookup.IsPlayerSpAtk)
            return new LoadResult(CatalogStatus.NotPlayerSpAtk, null, null);

        if (lookup.CatalogStatus == CatalogStatus.RetailEmptySlot)
        {
            definitiveMiss = true;
            return new LoadResult(CatalogStatus.RetailEmptySlot, null, null);
        }

        if (lookup.CatalogStatus == CatalogStatus.MissingInMesh)
        {
            definitiveMiss = true;
            return new LoadResult(CatalogStatus.MissingInMesh, null, null);
        }

        definitiveMiss = true;
        SkillAnimationDatabase.RaceClipProfile profile = SkillAnimationDatabase.ResolveRaceProfile(raceName);
        string take = InterludeAnimResourceTakeTable.ResourcesTakeName(
            lookup.Body + "_anim", lookup.AnimTweenSequence);
        string[] meshStems = SkillAnimationDatabase.MeshStemsForRaceProfile(profile);
        for (int i = 0; i < meshStems.Length; i++)
        {
            string path = InterludeAnimationClipResolver.BuildResourcesPath(profile.Folder, meshStems[i], take);
            AnimationClip clip = SkillAnimationDatabase.SpAtkClipLoader.Load(path);
            if (clip != null)
                return new LoadResult(CatalogStatus.SequenceResolved, clip, path);
        }

        string expectedPath = lookup.ResourcesPathWithoutExtension;
        if (logMissing)
        {
            InterludeAnimationClipResolver.LogMissing(
                "player SpAtk animTween=" + lookup.AnimTweenSequence + " state=" + lookup.NormalizedState,
                expectedPath);
        }

        return new LoadResult(CatalogStatus.SequenceResolved, null, expectedPath);
    }

    static bool TryNormalizeState(
        string stateName,
        out string normalizedState,
        out int spAtkNumber,
        out string weaponToken)
    {
        normalizedState = null;
        spAtkNumber = 0;
        weaponToken = null;

        if (string.IsNullOrEmpty(stateName))
            return false;

        if (stateName.IndexOf("SpAtk", StringComparison.Ordinal) != 0)
            return false;

        if (!PlayerSpAtkAnim.TryResolve(stateName, out normalizedState) &&
            !PlayerSpAtkAnim.TryParse(stateName, out _, out _, out normalizedState))
        {
            throw new InvalidOperationException(
                "[SkillAnimation] SpAtk state '" + stateName + "' is not a recognised player SpAtk name");
        }

        if (!PlayerSpAtkAnim.TryParse(normalizedState, out spAtkNumber, out PlayerAnimWeapon weapon, out _))
        {
            throw new InvalidOperationException(
                "[SkillAnimation] SpAtk state '" + normalizedState + "' could not be parsed into number and weapon suffix");
        }

        weaponToken = PlayerAnimStateMapBase.ToWeaponSuffix(weapon);
        return true;
    }
}