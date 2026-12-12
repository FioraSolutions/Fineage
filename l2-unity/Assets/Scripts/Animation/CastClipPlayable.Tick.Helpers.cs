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

    /// <summary>
    /// The speed of cast state <paramref name="stateIndex"/> from the run that plays it (its plan, #2178). A phase played
    /// with no live run carrying speeds is a defect: it is reported, never defaulted silently.
    /// </summary>
    private float PhaseSpeed(int stateIndex)
    {
        if (Animations != null && Animations.TryGetRunPhaseSpeed(_objectId, stateIndex, out float speed))
            return speed;

        Debug.LogError(
            "[CastSync] cast phase has no run speed objectId=" + _objectId + " stateIndex=" + stateIndex +
            " — the phase was started outside a skill run");
        return AnimPlayback.AuthoredRate;
    }
}
