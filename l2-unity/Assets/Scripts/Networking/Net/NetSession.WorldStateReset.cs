using UnityEngine;

public sealed partial class NetSession : MonoBehaviour
{
    /// <summary>
    /// Clears in-world client state that must not leak across characters or menu returns while the zone
    /// transport may stay open (zone-lobby restart) or is about to close (<see cref="DisconnectSession"/>).
    /// </summary>
    internal void ResetActiveWorldClientState()
    {
        ActiveWorldClientTeardown.Run("reset-active-world-client-state");
        SessionObjectId = 0;
        MagicSkillPresentation.EndSession();
        SkillActivationGate.Reset();
        EntityActionPendingDeath.Clear();
        QuestTutorialClientEvents.SetEnabled(0, true);
        SkillCooldownState.Clear();
        _zoneClipAudio?.EndZoneSession();
        LocalCastStop.HaltQueuedLocomotion();
        QuestTargetService.Reset();
        OutboundAttackRequestTracker.Reset();

        TargetManager targets = ControllerPacketServices.Targets;
        if (targets != null)
        {
            targets.ClearAttackTarget();
            targets.ClearTargetSilently();
        }

        ResetLobbySessionState();

        IZoneTransport transport = ZoneCommands.Transport;
        if (transport != null)
            transport.PlayerInfo = new PlayerInfoInterlude();

        AppFlow.CancelActiveWorldEntry();

        WorldApplyPacketServices.WorldApply?.ClearAllExpectedSpawnState();
        ApplyServices.Status?.ClearAllSessionPending();
        SpawnFrameBudget.ClearAllCancelled();
        _mainThread.ResetDespawnBarriers();
        _mainThread.ReleaseAllPendingPayloads();

        World world = WorldApplyIncomingPacketServices.GameWorld;
        if (world != null)
        {
            world.CancelPendingNpcSpawns();
            world.CancelPendingEntityWaits();
        }
    }
}