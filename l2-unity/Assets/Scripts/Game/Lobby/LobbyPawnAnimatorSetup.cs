using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Binds a shared lightweight lobby animator before pawn activation so SetActive does not import combat overrides.
/// </summary>
public static class LobbyPawnAnimatorSetup
{
    public const string LobbyBasicResourcesPath = "Data/Animations/Animator/_Template/Lobby_Basic";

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
            // An armed pawn built on the hand fallback (AnimTween not loaded yet) is used for this pawn only:
            // caching it would keep the raised unarmed pose for every later lobby build of this race+weapon.
            if (LobbyPlayerWaitClipResolver.UsesHandCatalogFallback(race, cacheWeapon))
            {
                Debug.LogError(
                    LobbyPlayerWaitClipResolver.LogTag + " AnimTween miss for armed lobby pawn race=" + race
                    + " weapon=" + cacheWeapon
                    + " — AnimTween table is not loaded or has no locomotion row; built the hand fallback override"
                    + " for this pawn only and did not cache it.");
            }
            else
            {
                s_sharedOverrides[key] = shared;
                s_sharedOverrideInstanceIds.Add(shared.GetInstanceID());
            }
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

        AnimationClip walkClip = LobbyPlayerWaitClipResolver.LoadWalk(race, weaponToken);
        if (walkClip == null)
        {
            throw new System.InvalidOperationException(
                LobbyPlayerWaitClipResolver.LogTag + " lobby pawn could not load walk clip race=" + raceName
                + " weaponToken=" + weaponToken);
        }

        BindLocomotionClip(built, waitClip, weaponToken, PlayerLocomotionPose.WaitFamily);
        if (!string.Equals(weaponToken, "hand", System.StringComparison.OrdinalIgnoreCase))
            BindLocomotionClip(built, waitClip, "hand", PlayerLocomotionPose.WaitFamily);
        BindLocomotionClip(built, walkClip, weaponToken, PlayerLocomotionPose.WalkFamily);
        AnimatorOverrideControllerRuntime.MaterializeOnMainThread(built);
        return built;
    }

    public static void BindWaitLocomotionClip(
        AnimatorOverrideController target,
        AnimationClip waitClip,
        string weaponToken) =>
        BindLocomotionClip(target, waitClip, weaponToken, PlayerLocomotionPose.WaitFamily);

    public static void BindLocomotionClip(
        AnimatorOverrideController target,
        AnimationClip clip,
        string weaponToken,
        string locomotionFamily)
    {
        string wantedState = PlayerLocomotionPose.Resolve(
            string.IsNullOrEmpty(weaponToken) ? "hand" : weaponToken,
            locomotionFamily);
        var overrides = new List<KeyValuePair<AnimationClip, AnimationClip>>(target.overridesCount);
        target.GetOverrides(overrides);
        bool bound = false;
        for (int i = 0; i < overrides.Count; i++)
        {
            AnimationClip original = overrides[i].Key;
            if (original == null)
                continue;
            if (!IsLocomotionSlot(original.name, wantedState))
                continue;
            target[original] = clip;
            bound = true;
        }

        if (!bound)
        {
            throw new System.InvalidOperationException(
                LobbyPlayerWaitClipResolver.LogTag
                + " lobby override template has no " + locomotionFamily + " slot for state=" + wantedState
                + " (template clip names must include placeholders named " + locomotionFamily + "_hand, …)");
        }
    }

    static bool IsLocomotionSlot(string templateClipName, string wantedAnimatorState)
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