using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using UnityEditor;
using UnityEngine;
using static UnityEngine.Rendering.DebugUI;

public abstract partial class BaseAnimationManager
{
    public string GetCurrentAnimationName(int objectId)
    {
        if (!_recentAnimationNames.ContainsKey(objectId) ||
            _recentAnimationNames[objectId][0] == null)
        {
            return "";
        }
        return _recentAnimationNames[objectId][0];
    }

    public void PlayerSetAllFloat(int objectId , Dictionary<string, float> floatValues)
    {
        PlayerAnimationController controller = GetPlayerController(objectId);
        controller.SetParametrs(floatValues);
    }

    public void PlayOriginalAnimation(int objectId , string animationName)
    {
        IAnimationController controller = GetPlayerController(objectId);
        if (controller == null)
        {
            return;
        }

        // death / rebirth (no weapon suffix) → CrossFade, not SetBool.
        if (PlayerDeathAnim.TryResolve(animationName, out string bareState))
        {
            DesableLastPlayerAnimationElseTrue(objectId, controller);
            SetRecentName(objectId, bareState);
            AnimPlayback.RestoreAnimatorSpeed(controller);
            controller.CrossFadeInFixedTime(bareState, LocomotionCrossFadeSettings.FixedDuration);
            // Debug.Log(
                // $"AnimationManager> start crossfade {bareState} player objectId={objectId} " +
                // $"duration={LocomotionCrossFadeSettings.FixedDuration:F3}s");
            return;
        }

        controller.SetBool(animationName, true);
    }

    public string GetFinalNameAnim(int objectId , string animationName)
    {
        if(animationName.IndexOf("sit") > -1)
        {
            return "sit";
        }

        return animationName + GetEquipAnimName(objectId);
    }

    /// <summary>Player body controller name registered for this objectId; throws when the pawn has no controller.</summary>
    string BodyNameOf(int objectId)
    {
        IAnimationController controller = GetRegisteredController(objectId);
        if (controller == null)
            throw new InvalidOperationException(
                "[Animation] objectId=" + objectId + " has no registered animation controller: body weapon token cannot be resolved");
        string bodyName = controller.GetAnimatorName();
        if (string.IsNullOrEmpty(bodyName))
            throw new InvalidOperationException(
                "[Animation] objectId=" + objectId + " animation controller has no animator/body name: body weapon token cannot be resolved");
        return bodyName;
    }

    public string GetEquipAnimName(int objectId)
    {
        Entity entity = GetEntity(objectId);
        if (entity is PlayerEntity player)
            return LineageWarriorBodyWeapon.Token(BodyNameOf(objectId), player.Gear, player.GetEquippedWeaponName());

        UserEntity user = entity as UserEntity;
        if (user != null)
            return LineageWarriorBodyWeapon.Token(BodyNameOf(objectId), user.Gear, user.WeaponAnim);

        // Char-select pawn: not an Entity, the actor itself carries the weapon token.
        if (entity == null)
        {
            AnimationModel model = GetModel(objectId);
            if (model != null)
                return model.GetActor().LocomotionWeaponToken;
        }

        return "";
    }

    /// <summary>
    /// Weapon suffix for SpAtk skill phases (<see cref="LineageWarriorBodyWeapon.SpAtkToken"/>): keyed on the equipped
    /// weapon's weapongrp handness. Gear with no weapon in hand (bare hands) and a pawn without gear (char-select,
    /// EditMode timing pawns) keep the locomotion token. There is no WeaponType fallback.
    /// </summary>
    public string GetSpAtkEquipAnimName(int objectId)
    {
        Entity entity = GetEntity(objectId);
        Weapon equipped = LineageWarriorBodyWeapon.EquippedWeapon(entity != null ? entity.Gear : null);
        string bodyToken = GetEquipAnimName(objectId);
        if (equipped == null)
            return bodyToken;
        return LineageWarriorBodyWeapon.SpAtkToken(bodyToken, equipped.Id, equipped.Weapongrp);
    }

    public string GetLastAnimationName(int objectId)
    {
        if (!_recentAnimationNames.ContainsKey(objectId) ||
            _recentAnimationNames[objectId][1] == null)
        {
            return "";
        }
        return _recentAnimationNames[objectId][1];
    }
}
