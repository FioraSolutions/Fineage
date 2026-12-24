using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Binds a shared lightweight lobby animator before pawn activation so SetActive does not import combat overrides.
/// </summary>
public static class LobbyPawnAnimatorSetup
{
    const string LobbyBasicResourcesPath = "Data/Animations/Animator/_Template/Lobby_Basic";
    const string PlayerBasicResourcesPath = "Data/Animations/Animator/_Template/Player_Basic";

    static RuntimeAnimatorController s_lobbyBaseController;
    static readonly Dictionary<LobbyOverrideKey, AnimatorOverrideController> s_sharedOverrides = new();

    readonly struct LobbyOverrideKey
    {
        public LobbyOverrideKey(CharacterRaceAnimation race, string weaponSuffix)
        {
            Race = race;
            WeaponSuffix = weaponSuffix ?? string.Empty;
        }

        public CharacterRaceAnimation Race { get; }
        public string WeaponSuffix { get; }
    }

    public static void PrepareInactivePawn(
        GameObject pawnRoot,
        CharacterRaceAnimation race,
        string weaponSuffix)
    {
        if (!LobbyPawnAnimationPolicy.IsLobbyPresentationPawn(pawnRoot))
            return;

        Animator animator = pawnRoot.GetComponentInChildren<Animator>(true);
        if (animator == null)
        {
            throw new System.InvalidOperationException(
                "[LobbyMotion] pawn '" + pawnRoot.name + "' has no Animator — lobby wait pose cannot be bound.");
        }

        string cacheWeapon = string.IsNullOrEmpty(weaponSuffix) ? "hand" : weaponSuffix;
        var key = new LobbyOverrideKey(race, cacheWeapon);
        if (!s_sharedOverrides.TryGetValue(key, out AnimatorOverrideController shared))
        {
            shared = BuildSharedOverride(key.Race, key.WeaponSuffix);
            s_sharedOverrides[key] = shared;
        }

        animator.runtimeAnimatorController = shared;
    }

    static AnimatorOverrideController BuildSharedOverride(CharacterRaceAnimation race, string weaponSuffix)
    {
        RuntimeAnimatorController baseController = EnsureLobbyBaseController();
        string raceName = race.ToString();
        var built = new AnimatorOverrideController(baseController) { name = raceName };

        AnimationClip waitClip = LobbyPlayerWaitClipResolver.Load(race, weaponSuffix);
        if (waitClip == null)
        {
            throw new System.InvalidOperationException(
                LobbyPlayerWaitClipResolver.LogTag + " lobby pawn could not load wait clip race=" + raceName
                + " weaponSuffix=" + weaponSuffix);
        }

        BindWaitLocomotionClip(built, waitClip, weaponSuffix);
        AnimatorOverrideControllerRuntime.MaterializeOnMainThread(built);
        return built;
    }

    static void BindWaitLocomotionClip(
        AnimatorOverrideController target,
        AnimationClip waitClip,
        string weaponSuffix)
    {
        string wantedState = PlayerLocomotionPose.Resolve(
            string.IsNullOrEmpty(weaponSuffix) ? "hand" : weaponSuffix,
            PlayerLocomotionPose.WaitFamily);
        var overrides = new List<KeyValuePair<AnimationClip, AnimationClip>>(target.overridesCount);
        target.GetOverrides(overrides);
        bool bound = false;
        for (int i = 0; i < overrides.Count; i++)
        {
            AnimationClip original = overrides[i].Key;
            if (original == null)
                continue;
            if (!IsWaitLocomotionSlot(original.name, wantedState))
                continue;
            target[original] = waitClip;
            bound = true;
        }

        if (!bound)
        {
            throw new System.InvalidOperationException(
                LobbyPlayerWaitClipResolver.LogTag
                + " lobby override template has no wait slot for state=" + wantedState);
        }
    }

    static bool IsWaitLocomotionSlot(string templateClipName, string wantedAnimatorState)
    {
        if (string.IsNullOrEmpty(templateClipName) || string.IsNullOrEmpty(wantedAnimatorState))
            return false;
        if (LocomotionGait.SameLocomotionTake(templateClipName, wantedAnimatorState))
            return true;
        return templateClipName.IndexOf(wantedAnimatorState, System.StringComparison.OrdinalIgnoreCase) >= 0;
    }

    static RuntimeAnimatorController EnsureLobbyBaseController()
    {
        if (s_lobbyBaseController != null)
            return s_lobbyBaseController;

        s_lobbyBaseController = Resources.Load<RuntimeAnimatorController>(LobbyBasicResourcesPath);
        if (s_lobbyBaseController == null)
            s_lobbyBaseController = Resources.Load<RuntimeAnimatorController>(PlayerBasicResourcesPath);
        if (s_lobbyBaseController == null)
        {
            throw new System.InvalidOperationException(
                "[LobbyMotion] missing lobby animator template Resources/" + LobbyBasicResourcesPath
                + " and Resources/" + PlayerBasicResourcesPath);
        }

        return s_lobbyBaseController;
    }

    /// <summary>EditMode tests only — clears cached shared lobby overrides.</summary>
    public static void ClearSharedOverridesForTests()
    {
        foreach (KeyValuePair<LobbyOverrideKey, AnimatorOverrideController> pair in s_sharedOverrides)
            AnimatorOverrideControllerRuntime.DestroyRuntimeObject(pair.Value);
        s_sharedOverrides.Clear();
        s_lobbyBaseController = null;
    }
}