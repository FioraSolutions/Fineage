using System;
using System.Collections.Generic;
using UnityEngine;

public partial class SkillAnimationDatabase
{
    static readonly Dictionary<string, string> SpAtkWeaponClipStem =
        new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            { "hand", "Hand" },
            { "1HS", "1HS" },
            { "2HS", "2HS" },
            { "pole", "Pole" },
            { "dual", "Dual" },
            { "bow", "Bow" },
        };

    static readonly Dictionary<string, AnimationClip> SpAtkClipCache =
        new Dictionary<string, AnimationClip>(StringComparer.Ordinal);

    /// <summary>
    /// Clips the catalog proved absent (AnimTween mesh loaded, take or Resources asset not there),
    /// remembered by clip name like the found ones. The miss is still reported by the caller's miss
    /// log on every resolution; only the repeated catalog + Resources lookup is skipped.
    /// </summary>
    static readonly HashSet<string> SpAtkClipMissCache = new HashSet<string>(StringComparer.Ordinal);

    /// <summary>
    /// The catalog (AnimTween / take tables) was (re)loaded: take the clip loader and forget every
    /// remembered hit and miss so the next lookup resolves against the new catalog. Called by the table
    /// loader (TableInitializer).
    /// </summary>
    public static void InitializeSpAtkCatalog(IAnimationClipLoader loader)
    {
        SpAtkClipLoader = loader ?? throw new ArgumentNullException(nameof(loader), "[SkillAnimation] SpAtk catalog needs a clip loader");
        SpAtkClipCache.Clear();
        SpAtkClipMissCache.Clear();
    }

    /// <summary>The loader the catalog was initialized with (Resources until the table loader runs).</summary>
    internal static IAnimationClipLoader SpAtkClipLoader { get; private set; } = new ResourcesAnimationClipLoader();

    static readonly HashSet<string> SpAtkProfileMissLogged = new HashSet<string>(StringComparer.Ordinal);

    public static IReadOnlyList<string> AllSpAtkRaceTokens() => AllRaceTokens;

    public static bool IsMixComboTag(string tag) =>
        !string.IsNullOrEmpty(tag) &&
        tag.IndexOf("Mix", StringComparison.OrdinalIgnoreCase) >= 0;

    /// <summary>
    /// Non-<c>none</c> SpAtk phase tokens from an AnimationCombo row, in column order (anim_name → anim_name2 → anime_name3).
    /// Mix tags therefore yield up to three swings in retail playback order.
    /// </summary>
    public static string[] GetOrderedSpAtkPhases(AnimationCombo combo)
    {
        if (combo == null)
            return Array.Empty<string>();

        string[] cycle = combo.GetAnimCycle();
        if (cycle == null || cycle.Length == 0)
            return Array.Empty<string>();

        var phases = new List<string>();
        for (int i = 0; i < cycle.Length; i++)
        {
            string token = cycle[i];
            if (string.IsNullOrWhiteSpace(token))
                continue;
            token = token.Trim();
            if (string.Equals(token, "none", StringComparison.OrdinalIgnoreCase))
                continue;
            if (token.IndexOf("SpAtk", StringComparison.OrdinalIgnoreCase) < 0)
                continue;
            // Ready/loop/shot charge combos (SpAtk_ready01…) are not swing indices.
            int spAtkAt = token.IndexOf("SpAtk", StringComparison.OrdinalIgnoreCase);
            int digitAt = spAtkAt + 5;
            if (digitAt >= token.Length || !char.IsDigit(token[digitAt]))
                continue;
            phases.Add(token);
        }

        return phases.ToArray();
    }

    public static bool TryBuildSpAtkStateName(string comboPhaseToken, PlayerAnimWeapon weapon, out string stateName)
    {
        string trigger = comboPhaseToken + ToWeaponTriggerSuffix(weapon);
        return PlayerSpAtkAnim.TryResolve(trigger, out stateName);
    }

    /// <summary>Resources path without extension, for EditMode coverage checks (#1620).</summary>
    public static bool TryGetSpAtkCombatResourcePath(string stateName, string raceName, out string resourcesPath) =>
        PlayerSpAtkLineageWarriorResolve.TryGetResourcesPath(stateName, raceName, out resourcesPath);

    static string ToWeaponTriggerSuffix(PlayerAnimWeapon weapon)
    {
        switch (weapon)
        {
            case PlayerAnimWeapon.Hand: return "_hand";
            case PlayerAnimWeapon.OneHS: return "_1HS";
            case PlayerAnimWeapon.TwoHS: return "_2HS";
            case PlayerAnimWeapon.Pole: return "_pole";
            case PlayerAnimWeapon.Dual: return "_dual";
            case PlayerAnimWeapon.Bow: return "_bow";
            default: return "_hand";
        }
    }

    static string CanonicalClipWeaponStem(string weaponSuffix)
    {
        if (string.IsNullOrEmpty(weaponSuffix))
            return weaponSuffix;

        if (SpAtkWeaponClipStem.TryGetValue(weaponSuffix, out string mapped))
            return mapped;

        return weaponSuffix;
    }

    static bool TrySplitSpAtkState(string stateName, out string spatkStem, out string weaponSuffix)
    {
        spatkStem = null;
        weaponSuffix = null;
        if (!PlayerSpAtkAnim.TryParse(stateName, out int number, out PlayerAnimWeapon weapon, out _))
            return false;

        spatkStem = "SpAtk" + number.ToString("00");
        weaponSuffix = PlayerAnimStateMapBase.ToWeaponSuffix(weapon);
        return true;
    }

    /// <summary>
    /// Loads a race-specific SpAtk swing when Player_Basic has no matching state
    /// (SpAtk03..SpAtk28). Resources path:
    /// Data/Animations/.../{mesh}.ao_SpAtk18_Dual_MFighter
    /// </summary>
    /// <summary>
    /// True when the state is a player SpAtk swing whose LineageWarrior.int slot is not set (or names a sequence
    /// the body's MeshAnimation does not have): retail plays nothing there. False for NPCs and non-SpAtk states.
    /// </summary>
    public static bool IsRetailEmptySpAtkSlot(string stateName, string raceName) =>
        PlayerSpAtkLineageWarriorResolve.IsRetailEmptyPlayback(stateName, raceName);

    /// <summary>
    /// A player SpAtk phase whose LineageWarrior.int slot names a sequence that the body's MeshAnimation has
    /// (AnimTween) but whose clip is not imported is a broken import, not a retail miss: throw naming body, state,
    /// sequence and the expected Resources path.
    /// </summary>
    public static void ThrowIfRetailSpAtkClipNotImported(string stateName, string raceName, string expectedPath) =>
        PlayerSpAtkLineageWarriorResolve.ThrowIfClipNotImported(stateName, raceName, expectedPath);

    public static AnimationClip GetSpAtkCombatClip(string stateName, string raceName)
    {
        PlayerSpAtkLineageWarriorResolve.Lookup lookup;
        try
        {
            lookup = PlayerSpAtkLineageWarriorResolve.Analyze(stateName, raceName);
        }
        catch (InvalidOperationException)
        {
            return null;
        }

        if (!lookup.IsPlayerSpAtk)
            return null;

        if (lookup.IsRetailEmptyPlayback)
            return null;

        RaceClipProfile profile = ResolveRaceProfile(raceName);
        if (profile == null)
        {
            if (SpAtkProfileMissLogged.Add(raceName ?? "<null>"))
            {
                Debug.LogError(
                    "[SkillAnimation] SpAtk profile missing raceName=" + raceName
                    + " state=" + lookup.NormalizedState + " (no row in RaceClipTable).");
            }

            return null;
        }

        if (!TrySplitSpAtkState(lookup.NormalizedState, out string spatkStem, out string weaponToken))
            return null;

        string weaponStem = CanonicalClipWeaponStem(weaponToken);
        string clipStateStem = spatkStem + "_" + weaponStem;
        string cacheKey = clipStateStem + "_" + profile.Race;
        if (SpAtkClipCache.TryGetValue(cacheKey, out AnimationClip cached))
        {
            if (cached != null)
                return cached;
            SpAtkClipCache.Remove(cacheKey);
        }
        if (SpAtkClipMissCache.Contains(cacheKey))
            return null;

        PlayerSpAtkLineageWarriorResolve.LoadResult load = PlayerSpAtkLineageWarriorResolve.LoadCombatClip(
            stateName, raceName, logMissing: false, out bool definitiveMiss);
        AnimationClip loaded = load.Clip;
        if (loaded != null)
            SpAtkClipCache[cacheKey] = loaded;
        else if (definitiveMiss && load.Status == PlayerSpAtkLineageWarriorResolve.CatalogStatus.SequenceResolved)
            SpAtkClipMissCache.Add(cacheKey);
        return loaded;
    }

    /// <summary>
    /// True when Interlude routes this weapon token and the bare hand onto the same original take
    /// (LineageWarriorAnimAlias collapses slot 6), i.e. the requested state is the shared gesture.
    /// Compares the resolved Resources takes, so no skill id, race or phase is hardcoded.
    /// </summary>
    public static bool SpAtkWeaponTakeCollapsesToHand(string stateName, string handState, string raceName)
    {
        if (string.IsNullOrEmpty(stateName) || string.IsNullOrEmpty(handState))
            return false;
        if (!TrySplitSpAtkState(stateName, out _, out string weaponToken))
            return false;
        if (string.Equals(weaponToken, "hand", StringComparison.OrdinalIgnoreCase))
            return false;
        if (!TryGetSpAtkCombatResourcePath(stateName, raceName, out string weaponTake))
            return false;
        if (!TryGetSpAtkCombatResourcePath(handState, raceName, out string handTake))
            return false;
        return string.Equals(weaponTake, handTake, StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>
    /// AttackShot time in seconds from the lossless notify table
    /// (normalized time × the loaded clip length). 0 when the sequence has no AttackShot.
    /// SpAtk swings resolve <c>SpAtkNN_Weapon_Race</c>; every other override clip
    /// (MagicShot, CastMid, MagicThrow …) is the original <c>State_Race</c> sequence of <c>Race_anim</c>.
    /// </summary>
    public static float OfficialAttackShotSeconds(string stateName, string raceName, float clipLength)
    {
        if (clipLength <= 0f)
            return 0f;

        string mesh;
        string sequence;
        if (TrySplitSpAtkState(stateName, out _, out _))
        {
            sequence = PlayerSpAtkLineageWarriorResolve.ResolveAnimTweenSequenceForNotify(stateName, raceName);
            if (string.IsNullOrEmpty(sequence))
                return 0f;
            RaceClipProfile profile = ResolveRaceProfile(raceName);
            if (profile == null)
                return 0f;
            mesh = profile.Race + "_anim";
        }
        else
        {
            if (string.IsNullOrEmpty(stateName) || string.IsNullOrEmpty(raceName))
                return 0f;
            sequence = stateName + "_" + raceName;
            mesh = raceName + "_anim";
        }

        if (!AnimNotifyTable.TryGetByMeshSequence(mesh, sequence, out IReadOnlyList<AnimNotifyBinding> bindings))
            return 0f;

        for (int i = 0; i < bindings.Count; i++)
        {
            if (string.Equals(bindings[i].ClassName, "AnimNotify_AttackShot", StringComparison.Ordinal))
                return bindings[i].Time * clipLength;
        }

        return 0f;
    }
}
