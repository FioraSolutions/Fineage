using System;
using System.Collections.Generic;
using UnityEngine;
using System.Threading.Tasks;

public partial class AnimationManager
{
    public void SetSpTimeAtk(int objectId, int timeAtk)
    {
        IAnimationController controller = GetRegisteredController(objectId);
        if (controller == null)
            return;

        controller.SetInt(SP_TIME_ATK, timeAtk);
    }

    public void RestoreAnimatorSpeed(int objectId)
    {
        IAnimationController controller = GetRegisteredController(objectId);
        if (controller == null)
        {
            // Debug.LogWarning($"[AnimSpeed] reset skipped objectId={objectId} reason=no_controller");
            return;
        }

        AnimPlayback.RestoreAnimatorSpeed(controller);
        // Debug.Log($"[AnimSpeed] reset objectId={objectId} speed={speed:F3}");
    }

    public void SetPAtkSpeed(int objectId, float patkspd)
    {
        IAnimationController controller = GetRegisteredController(objectId);
        if (controller == null)
            return;

        controller.SetPAtkSpeed(patkspd);
    }

    /// <summary>
    /// patkspd written by a SpAtk/jatk state behaviour or the cast playable, through the one rule
    /// <see cref="RunPhaseSpeedLookup.PatkSpeedOwnedByRun"/> (#2178).
    /// </summary>
    public void SetStatePAtkSpeed(int objectId, float ownSpeed, string who)
    {
        SetPAtkSpeed(objectId, RunPhaseSpeedLookup.PatkSpeedOwnedByRun(this, objectId, ownSpeed, who));
    }

    public float ApplyLinearMeleePAtkSpeed(int objectId, string animName, float clipLengthSec)
    {
        IAnimationController controller = GetRegisteredController(objectId);
        Entity entity = GetEntity(objectId);
        if (controller == null)
            return 1f;

        float clipSec = clipLengthSec;
        if (clipSec <= 0f)
            clipSec = ResolveAttackClipLength(controller.GetAnimator(), animName);

        float cycleMs = AttackTimingHelper.ResolveAttackCycleMs(entity, animName);
        float linear = AttackTimingHelper.ComputeLinearPAtkSpeed(clipSec, cycleMs);
        // Through the one run-plan rule (#2178): inside a live skill run the plan phase speed wins.
        SetStatePAtkSpeed(objectId, linear, "ApplyLinearMeleePAtkSpeed " + animName);

        // Debug.Log(
            // $"[PATKSPD] ApplyLinear objectId={objectId} entity={entity?.name} anim={animName} " +
            // $"pAtkSpd={AttackTimingHelper.ResolvePAtkSpd(entity):F1} cycleMs={cycleMs:F1} " +
            // $"clipSec={clipSec:F3} patkspd={linear:F3}");
        return linear;
    }
}
