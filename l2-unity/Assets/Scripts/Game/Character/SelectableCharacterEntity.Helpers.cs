using System;
using System.Collections.Generic;
using UnityEngine;
using VContainer;
using System.Collections;

public partial class SelectableCharacterEntity : MonoBehaviour
{
    private void StartWalking() {
        _walking = true;
        string walkClip = AnimationNames.WALK.ToString() + WeaponAnim;
        PlayLocomotion(walkClip);
        ApplyWalkRate(walkClip);
    }

    /// <summary>
    /// Same rate rule as the world (<c>Entity.RefreshLocomotionAnimRates</c> → <c>PlayerLocomotionPlayback.ResolveWalkRate</c>
    /// → <c>LocomotionGait.PlaybackRateForSequence</c>): walk_speed and the planar speed both come from the sequence's GroundSpeed.
    /// The pawn does not walk when the clip, the sequence clock or the baked stride is missing (logged with race/sex/clip).
    /// </summary>
    void ApplyWalkRate(string walkClip)
    {
        _walkGroundMetersPerSecond = 0f;
        if (_baseAnimationController == null || _characterInfoInterlude == null)
        {
            Debug.LogError("[LobbyMotion] cannot resolve walk rate: "
                + (_baseAnimationController == null ? "no BaseAnimationController" : "no CharSelectInfoPackage")
                + " pawn=" + name);
            return;
        }

        CharacterRaceAnimation profile = _characterInfoInterlude.CharacterRaceAnimation;
        var subject = PlayerLocomotionPlayback.Subject.FromProfile(profile);
        Animator animator = _baseAnimationController.GetAnimator();
        // No server template in the lobby: the authored GroundSpeed is the sequence's own (stride / official cycle);
        // the rate is then the world's ResolveWalkRate at current == authored.
        float walkRate = 0f;
        if (!PlayerLocomotionPlayback.TryNativeGroundSpeed(subject, animator, walkClip, out float groundMetersPerSecond)
            || (walkRate = PlayerLocomotionPlayback.ResolveWalkRate(
                subject, animator, walkClip, groundMetersPerSecond, groundMetersPerSecond)) <= 0f)
        {
            Debug.LogError("[LobbyMotion] walk not played: " + subject.Label
                + " clip=\"" + walkClip + "\" pawn=" + name + " (sequence clock / baked stride / clip missing, see above)");
            return;
        }

        _walkGroundMetersPerSecond = groundMetersPerSecond;
        _baseAnimationController.SetWalkSpeed(walkRate);
    }

    /// <summary>
    /// The world's <c>AnimationManager.PlayAnimation</c> (resolve → skip-if-playing → crossfade): the pawn's controller is
    /// registered under <see cref="AnimationObjectId"/> by <c>CharacterCreator</c>, like every world pawn.
    /// </summary>
    void PlayLocomotion(string stateName)
    {
        RequireAnimations().PlayAnimation(AnimationObjectId, stateName, false);
    }

    private void StopWalking() {
        _walking = false;
        PlayLocomotion(AnimationNames.WAIT.ToString() + WeaponAnim);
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
}
