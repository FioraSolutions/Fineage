using System;
using System.Threading.Tasks;
using Fineage.Net.Contract;
using UnityEngine;
using System.Collections.Concurrent;
using VContainer;

public sealed partial class NetSession : MonoBehaviour
{
    [VContainer.Inject]
    public void ConstructApplyServices(
        CombatAttackApplyService combatAttack,
        CombatDieApplyService combatDie,
        CombatTargetApplyService combatTarget,
        StatusUpdateApplyService statusUpdate,
        DeleteObjectGroundApplyService deleteObjectGround,
        StatusApplyService status,
        SkillApplyService skills,
        PresenceApplyService presence,
        InventoryApplyService inventory,
        PartyApplyService party,
        TradeApplyService trade,
        TradeRequestApplyService tradeRequest,
        IWorldDomainSink domain)
    {
        _combatAttack = combatAttack;
        _combatDie = combatDie;
        _combatTarget = combatTarget;
        _statusUpdate = statusUpdate;
        _deleteObjectGround = deleteObjectGround;
        _status = status;
        _skills = skills;
        _presence = presence;
        _inventoryApply = inventory;
        _party = party;
        _trade = trade;
        _tradeRequest = tradeRequest;
        // The sink used to be injected into the static facades only, so this seam never ran.
        // Wire it here as well: with a sink bound, NetSession applies domain moves directly.
        if (domain != null)
            BindDomainSink(domain);
    }

    public Task BeginLobby(string account, string password, bool registerIfMissing = false)
    {
        ResetWorldSessionLossHandlingForNewSession();
        return _lobbyFlow.BeginLobby(account, password, registerIfMissing);
    }

    public Task RequestRoster()
    {
        if (_lobbyFlow == null)
        {
            LogMissingLobbyFlow(nameof(RequestRoster));
            return Task.CompletedTask;
        }

        return _lobbyFlow.RequestRoster();
    }

    public Task SelectCharacter(int characterId, string name = "", int slot = -1)
    {
        if (_lobbyFlow == null)
        {
            LogMissingLobbyFlow(nameof(SelectCharacter));
            return Task.CompletedTask;
        }

        return _lobbyFlow.SelectCharacter(characterId, name, slot);
    }

    public Task CreateCharacter(
        string name,
        int classId,
        int race,
        int sex,
        int hairStyle = 0,
        int hairColor = 0,
        int face = 0) =>
        _lobbyFlow.CreateCharacter(name, classId, race, sex, hairStyle, hairColor, face);

    /// <summary>Deletes a character by id (slot = -1) or by roster slot (id = 0).</summary>
    public Task DeleteCharacter(int characterId, int slot = -1) =>
        _lobbyFlow.DeleteCharacter(characterId, slot);

    /// <summary>Clears a pending delete timer. Same identifying convention as <see cref="DeleteCharacter"/>.</summary>
    public Task RestoreCharacter(int characterId, int slot = -1) =>
        _lobbyFlow.RestoreCharacter(characterId, slot);

    public Task EnterZoneWithHandoff(HandoffMsg handoff) =>
        _lobbyFlow.EnterZoneWithHandoff(handoff);

    public Task ConfirmServerSelection(int serverId)
    {
        if (_lobbyFlow == null)
        {
            LogMissingLobbyFlow(nameof(ConfirmServerSelection));
            return Task.CompletedTask;
        }

        return _lobbyFlow.ConfirmServerSelection(serverId);
    }

    public void CancelServerSelection()
    {
        if (_lobbyFlow == null)
        {
            LogMissingLobbyFlow(nameof(CancelServerSelection));
            return;
        }

        _lobbyFlow.CancelServerSelection();
    }

    public void NotifyServerSelectWindowHidden() => _lobbyFlow?.OnServerSelectWindowHidden();

    public int LastChosenServerId => _lobbyFlow != null ? _lobbyFlow.ChosenServerId : 0;


    void OnZonePacket(PacketEnvelope envelope)
    {
        bool handedOff = false;
        try
        {
            // Read thread: stamp inbound time / HelloAck features / Pong for link health (#2898).
            ConnectionHealth.OnZoneFrameReceived(envelope);
            // Pong is fully handled by the link-health monitor; it has no world apply.
            if (envelope.Opcode == NetOpcode.Pong)
                return;

            ZoneApplyPacket decoded;
            using (NetReceiveProfiling.Decode.Auto())
                decoded = NetZonePacketDecoder.Decode(envelope);

            if (decoded.Opcode == NetOpcode.HelloAck)
                _helloZone = true;

            int epoch = ZoneEpoch;
            Post(
                () =>
                {
                    try
                    {
                        ApplyZoneIfCurrent(epoch, decoded);
                    }
                    finally
                    {
                        NetRxPayloadAccess.ReleasePayload(decoded.Envelope);
                    }
                },
                decoded.Opcode,
                decoded.Body,
                decoded);
            handedOff = true;
        }
        finally
        {
            if (!handedOff)
                NetRxPayloadAccess.ReleasePayload(envelope);
        }
    }

    void ApplyZoneIfCurrent(int epoch, ZoneApplyPacket packet)
    {
        if (!ZoneEpochGate.IsCurrent(epoch, ZoneEpoch))
            return;
        HandleZone(packet);
    }

    internal void BumpZoneEpoch(string reason)
    {
        ZoneEpoch++;
        SessionObjectId = 0;
        _helloZone = false;
        _zoneConnecting = false;
        FineageZoneRttRegistry.Clear();
        Debug.Log("[Net] zone epoch → " + ZoneEpoch + " (" + reason + ")");
    }
}
