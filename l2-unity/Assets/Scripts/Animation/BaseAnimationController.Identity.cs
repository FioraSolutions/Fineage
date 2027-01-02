using System;
using UnityEngine;

public partial class BaseAnimationController
{
    RuntimeAnimatorController _originalRaceAnimatorController;
    int _objectId;
    bool _hasCharacterRace;
    CharacterRaceAnimation _characterRace;

    /// <summary>Authoritative spawn object id; the animator <c>objectId</c> int is a synced copy for behaviours.</summary>
    public int ObjectId => _objectId;

    public void SetObjectId(int objectId)
    {
        _objectId = objectId;
        if (objectId != 0 && TryGetAnimator() && AnimatorNonTriggerParameters.CanSample(_animator))
            DriveInt(AnimatorUtils.OBJECT_ID, objectId);
    }

    public void SetCharacterRace(CharacterRaceAnimation race)
    {
        _hasCharacterRace = true;
        _characterRace = race;
    }

    public bool TryGetCharacterRace(out CharacterRaceAnimation race)
    {
        if (_hasCharacterRace)
        {
            race = _characterRace;
            return true;
        }

        race = default;
        return false;
    }

    /// <summary>
    /// Race override used to build runtime / social wraps — always the template assigned before any <c>_player_rt</c> copy.
    /// </summary>
    public AnimatorOverrideController GetSocialOverrideSourceTemplate()
    {
        if (_originalRaceAnimatorController is AnimatorOverrideController original)
            return original;
        if (_overrideController != null && !AnimatorOverrideControllerRuntime.IsSocialRuntimeController(_overrideController))
            return _overrideController;
        if (_runtimeWrap != null && !AnimatorOverrideControllerRuntime.IsSocialRuntimeController(_runtimeWrap))
            return _runtimeWrap;
        return _originalRaceAnimatorController as AnimatorOverrideController;
    }

    internal RuntimeAnimatorController OriginalRaceAnimatorController => _originalRaceAnimatorController;

    /// <summary>Clears spawn identity when the pawn leaves the animation roster (pool / despawn).</summary>
    public void ClearSpawnIdentity()
    {
        _objectId = 0;
        _animationManager = null;
        _hasCharacterRace = false;
        if (AnimatorNonTriggerParameters.CanSample(_animator))
            DriveInt(AnimatorUtils.OBJECT_ID, 0);
    }

    internal bool TryGetRaceTokenForClipLookup(out string raceToken)
    {
        if (_hasCharacterRace)
        {
            raceToken = _characterRace.ToString();
            return true;
        }

        if (TryParseRaceTokenFromControllerName(_originalRaceAnimatorController != null
                ? _originalRaceAnimatorController.name
                : null, out raceToken))
            return true;

        if (TryGetAnimator() && _animator.runtimeAnimatorController != null
            && TryParseRaceTokenFromControllerName(_animator.runtimeAnimatorController.name, out raceToken))
            return true;

        raceToken = null;
        return false;
    }

    static bool TryParseRaceTokenFromControllerName(string controllerName, out string raceToken)
    {
        raceToken = null;
        if (string.IsNullOrEmpty(controllerName))
            return false;

        string name = controllerName;
        while (name.EndsWith(AnimatorOverrideControllerRuntime.SocialRuntimeSuffix, StringComparison.Ordinal))
            name = name.Substring(0, name.Length - AnimatorOverrideControllerRuntime.SocialRuntimeSuffix.Length);
        if (name.EndsWith("_player_rt", StringComparison.Ordinal))
            name = name.Substring(0, name.Length - "_player_rt".Length);

        if (Enum.TryParse(name, out CharacterRaceAnimation race)
            && Enum.IsDefined(typeof(CharacterRaceAnimation), race))
        {
            raceToken = race.ToString();
            return true;
        }

        return false;
    }
}