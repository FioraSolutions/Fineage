using UnityEngine.Animations;
using UnityEngine.Playables;
using System;
using UnityEngine;

public sealed partial class CastClipPlayable
{
    private void SwitchToIdle()
    {
        MagicGaitTrace.EventId(_objectId, "CastClip.SwitchToIdle",
            "local=" + EntityActionSkill.IsLocalPlayer(_objectId));
        if (!EntityActionSkill.IsLocalPlayer(_objectId))
        {
            EntityActionSkill.FinishRemoteCast(_objectId);
            return;
        }

        if (DomainPacketServices.LocalPlayer != null)
        {
            DomainPacketServices.LocalPlayer.IsAttack = false;
        }

        if (PlayerStatePacketServices.PlayerState != null && PlayerStatePacketServices.PlayerState.ShouldKeepLocomotion())
        {
            return;
        }

        if (PlayerStatePacketServices.PlayerState == null)
        {
            return;
        }

        PlayerStatePacketServices.PlayerState.ChangeIntention(Intention.INTENTION_IDLE);
        PlayerStatePacketServices.PlayerState.NotifyEvent(Event.WAIT_RETURN, NewIdleState.WaitReturnFromCombatSmb);
    }

    float ResolveStanceExitBlendOut(int skillId, bool crossfadeBaseLayer)
    {
        float blendOut = LocomotionCrossFadeDefaults.RemoteStopDuration;
        if (Animations == null)
            return blendOut;

        string stance = Animations.ResolveSkillRunStanceState(_objectId);
        IAnimationController controller = Animations.GetRegisteredController(_objectId);
        if (string.IsNullOrEmpty(stance) || controller == null)
            return blendOut;

        blendOut = SkillRunBlend.ResolveStanceExitSeconds(skillId, stance, controller);
        if (crossfadeBaseLayer)
            _owner?.CrossFadeInFixedTime(stance, blendOut);
        return blendOut;
    }

    bool ShouldCrossfadeBaseOnFinalPhase() =>
        _finalPhase && !(_finalShot && EntityActionSkill.IsLocalPlayer(_objectId));

    void TryReleaseMidChainOverlayHeldForHandoff()
    {
        if (_finalPhase || !_phaseNotified || !_finished || !_active)
            return;

        if (ShouldHoldMidChainOverlayForLiveCastOverride())
            return;

        int skillId = EntityActionSkill.RequireCastData(_objectId, "CastClip.midChainRelease").SkillId;
        Stop(ResolveStanceExitBlendOut(skillId, crossfadeBaseLayer: false), CastClipExitReason.Completed);
    }

    bool ShouldHoldMidChainOverlayForLiveCastOverride()
    {
        if (Animations == null)
            return false;

        return Animations.TryGetLivePhase(_objectId, out SkillPlanPhase phase) == RunPhaseSpeedStatus.Found
            && phase.Playback == SkillPlanPlayback.CastOverride;
    }

    bool ResolveIsFinalPlanPhase(int objectId, SkillPlanPhase? knownPhase = null)
    {
        if (Animations == null)
            return false;

        SkillPlanPhase phase;
        if (knownPhase.HasValue)
        {
            phase = knownPhase.Value;
        }
        else if (Animations.TryGetLivePhase(objectId, out phase) != RunPhaseSpeedStatus.Found)
        {
            return false;
        }

        if (Animations.TryGetLivePlanPhaseCount(objectId, out int count) != RunPhaseSpeedStatus.Found)
            return false;

        return phase.Index == count - 1;
    }

    private static int StateIndex(string triggerName)
    {
        if (string.IsNullOrEmpty(triggerName))
        {
            return 1;
        }

        if (triggerName.StartsWith("CastMid", System.StringComparison.Ordinal))
        {
            return 0;
        }

        if (triggerName.StartsWith("MagicShot", System.StringComparison.Ordinal))
        {
            return 2;
        }

        return 1;
    }
}
