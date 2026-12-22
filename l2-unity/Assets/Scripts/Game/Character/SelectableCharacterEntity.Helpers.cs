using System;
using System.Collections.Generic;
using UnityEngine;
using VContainer;
using System.Collections;

public partial class SelectableCharacterEntity : MonoBehaviour, ILocomotionActor
{
    private void StartWalking() {
        _walking = true;
        PlayLocomotion(AnimationNames.WALK.ToString());
    }

    /// <summary>
    /// The world's <c>AnimationManager.PlayAnimation</c> (resolve → skip-if-playing → crossfade → <see cref="LocomotionRates"/>):
    /// the pawn's controller is registered under <see cref="AnimationObjectId"/> with this pawn as its
    /// <see cref="ILocomotionActor"/>, like every world pawn. The registry appends <see cref="LocomotionWeaponToken"/>.
    /// </summary>
    void PlayLocomotion(string stateName)
    {
        RequireAnimations().PlayAnimation(AnimationObjectId, stateName, false);
    }

    private void StopWalking() {
        _walking = false;
        PlayLocomotion(AnimationNames.WAIT.ToString());
    }

    int ILocomotionActor.LocomotionObjectId => AnimationObjectId;

    IAnimationController ILocomotionActor.LocomotionController => RequireLobbyData(_baseAnimationController, "BaseAnimationController");

    public string LocomotionWeaponToken => _weaponAnim ?? "";

    bool ILocomotionActor.UsesNpcLocomotionClipNames => false;

    PlayerLocomotionPlayback.Subject ILocomotionActor.LocomotionSubject =>
        PlayerLocomotionPlayback.Subject.FromProfile(RequireLobbyData(_characterInfoInterlude, "CharSelectInfoPackage").CharacterRaceAnimation);

    /// <summary>
    /// No server template in the lobby: the authored GroundSpeed is the sequence's own (baked stride / official cycle,
    /// <see cref="PlayerLocomotionPlayback.TryNativeGroundSpeed"/>) and the pawn plays it as is (current == authored).
    /// The planar speed of the walk is the same number the rate was derived from.
    /// </summary>
    bool ILocomotionActor.TryResolveSpeeds(
        bool walk, Animator animator, string clipName, out float currentMetersPerSecond, out float authoredMetersPerSecond)
    {
        PlayerLocomotionPlayback.Subject subject = ((ILocomotionActor)this).LocomotionSubject;
        bool ok = PlayerLocomotionPlayback.TryNativeGroundSpeed(subject, animator, walk, clipName, out float ground);
        currentMetersPerSecond = ground;
        authoredMetersPerSecond = ground;
        if (walk)
            _walkGroundMetersPerSecond = ground;
        return ok;
    }

    T RequireLobbyData<T>(T value, string what) where T : class
    {
        if (value == null)
        {
            throw new InvalidOperationException(
                "[LobbyMotion] pawn '" + name + "' has no " + what + " — the locomotion actor cannot resolve speeds or clips.");
        }

        return value;
    }

    IAnimationManager RequireAnimations()
    {
        IAnimationManager animations = Animations;
        if (animations == null)
        {
            throw new InvalidOperationException(
                "[LobbyMotion] IAnimationManager missing — AppLifetimeScope did not register AnimationManager, so the lobby motion was not played.");
        }

        return animations;
    }

    public bool TryPlayVictory() {
        if (_walking)
            return false;
        PlayVictory();
        return true;
    }

    void PlayVictory() {
        if (_baseAnimationController == null || _characterInfoInterlude == null)
            return;
        CharacterRaceAnimation raceAnim = _characterInfoInterlude.CharacterRaceAnimation;
        string race = raceAnim.ToString();
        string folder = CharacterAnimPaths.ClipsFolder(raceAnim);
        string[] names = {
            race + "_m000_b.ao_Social_victory_" + race,
            race + "_M000_b.ao_Social_victory_" + race,
            race + "_m000_b.ao_Social_Victory_" + race,
            race + "_M000_b.ao_Social_Victory_" + race,
        };
        IAnimationManager animations = RequireAnimations();
        for (int i = 0; i < names.Length; i++) {
            AnimationClip clip = Resources.Load<AnimationClip>(folder + names[i]);
            if (clip != null) {
                animations.PlayMotionClip(_baseAnimationController, clip);
                return;
            }
        }
        Debug.LogError("[LobbyVictory] no Social_victory clip for " + race + " in " + folder);
    }

    public void SetDestination(Logongrp destination) {
        Vector3 pawnPosition = new Vector3(destination.X, destination.Y, destination.Z);
        _destination = VectorUtils.ConvertPosToUnity(pawnPosition);
        _destEulerAngles = new Vector3(0, 360.00f * destination.Yaw / 65536, 0);
        _hasDestYaw = true;
    }

    /// <summary>
    /// Lobby rotate buttons turned the pawn: the slot facing becomes the current yaw, otherwise the
    /// arrival facing in Update turns it back to the slot yaw every frame (#2347).
    /// </summary>
    public void KeepCurrentYawAsSlotFacing() {
        _destEulerAngles = new Vector3(0f, transform.eulerAngles.y, 0f);
        _hasDestYaw = true;
    }
}
