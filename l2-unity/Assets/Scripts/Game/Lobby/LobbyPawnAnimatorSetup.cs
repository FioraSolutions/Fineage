using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Binds a shared lightweight lobby animator before pawn activation so SetActive does not import combat overrides.
/// </summary>
public static class LobbyPawnAnimatorSetup
{
    const string LobbyBasicResourcesPath = "Data/Animations/Animator/_Template/Lobby_Basic";

    static RuntimeAnimatorController s_lobbyBaseController;
    static readonly Dictionary<LobbyOverrideKey, AnimatorOverrideController> s_sharedOverrides = new();
    static readonly HashSet<int> s_sharedOverrideInstanceIds = new();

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

    public static bool IsSharedAnimatorController(RuntimeAnimatorController controller)
    {
        if (controller == null)
            return false;
        return s_sharedOverrideInstanceIds.Contains(controller.GetInstanceID());
    }

    public static void PrepareInactivePawn(
        GameObject pawnRoot,
        CharacterRaceAnimation race,
        string weaponToken)
    {
        if (!LobbyPawnAnimationPolicy.IsLobbyPresentationPawn(pawnRoot))
            return;

        Animator animator = pawnRoot.GetComponentInChildren<Animator>(true);
        if (animator == null)
        {
            throw new System.InvalidOperationException(
                "[LobbyMotion] pawn '" + pawnRoot.name + "' has no Animator — lobby wait pose cannot be bound.");
        }

        string cacheWeapon = string.IsNullOrEmpty(weaponToken) ? "hand" : weaponToken;
        var key = new LobbyOverrideKey(race, cacheWeapon);
        if (!s_sharedOverrides.TryGetValue(key, out AnimatorOverrideController shared) || shared == null)
        {
            shared = BuildSharedOverride(key.Race, cacheWeapon);
            s_sharedOverrides[key] = shared;
            s_sharedOverrideInstanceIds.Add(shared.GetInstanceID());
        }

        animator.runtimeAnimatorController = shared;
    }

    static AnimatorOverrideController BuildSharedOverride(CharacterRaceAnimation race, string weaponToken)
    {
        RuntimeAnimatorController baseController = EnsureLobbyBaseController();
        string raceName = race.ToString();
        var built = new AnimatorOverrideController(baseController) { name = raceName };

        AnimationClip waitClip = LobbyPlayerWaitClipResolver.Load(race, weaponToken);
        if (waitClip == null)
        {
            throw new System.InvalidOperationException(
                LobbyPlayerWaitClipResolver.LogTag + " lobby pawn could not load wait clip race=" + raceName
                + " weaponToken=" + weaponToken);
        }

        BindWaitLocomotionClip(built, waitClip, weaponToken);
        AnimatorOverrideControllerRuntime.MaterializeOnMainThread(built);
        return built;
    }

    internal static void BindWaitLocomotionClip(
        AnimatorOverrideController target,
        AnimationClip waitClip,
        string weaponToken)
    {
        string wantedState = PlayerLocomotionPose.Resolve(
            string.IsNullOrEmpty(weaponToken) ? "hand" : weaponToken,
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
                + " lobby override template has no wait slot for state=" + wantedState
                + " (template clip names must include placeholders named wait_hand, wait_1HS, …)");
        }
    }

    static bool IsWaitLocomotionSlot(string templateClipName, string wantedAnimatorState)
    {
        if (string.IsNullOrEmpty(templateClipName) || string.IsNullOrEmpty(wantedAnimatorState))
            return false;
        if (string.Equals(templateClipName, wantedAnimatorState, System.StringComparison.OrdinalIgnoreCase))
            return true;
        if (LocomotionGait.SameLocomotionTake(templateClipName, wantedAnimatorState))
            return true;
        return false;
    }

    static RuntimeAnimatorController EnsureLobbyBaseController()
    {
        if (s_lobbyBaseController != null)
            return s_lobbyBaseController;

        s_lobbyBaseController = Resources.Load<RuntimeAnimatorController>(LobbyBasicResourcesPath);
        if (s_lobbyBaseController == null)
        {
            throw new System.InvalidOperationException(
                "[LobbyMotion] missing lobby animator template Resources/" + LobbyBasicResourcesPath);
        }

        return s_lobbyBaseController;
    }
}