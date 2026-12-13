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

    public string GetEquipAnimName(int objectId)
    {
        Entity entity = GetEntity(objectId);
        if (entity is PlayerEntity player)
            return player.GetEquippedWeaponName();

        UserEntity user = entity as UserEntity;
        if (user != null)
            return user.WeaponAnim;

        // Char-select pawn: not an Entity, the actor itself carries the weapon token.
        if (entity == null)
        {
            AnimationModel model = GetModel(objectId);
            if (model != null)
                return model.GetActor().LocomotionWeaponToken;
        }

        return "";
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
