using System.Threading.Tasks;
using Fineage.Net.Contract;
using UnityEngine;

public sealed partial class NetSession : MonoBehaviour
{
    public bool ZoneLobbyActive { get; private set; }

    CharacterRosterMsg _bufferedZoneLobbyRoster;
    bool _zoneLobbyRosterRequestSent;
    bool _suppressDisconnectBannerOnClose;
    bool _handoffConnectInFlight;

    public bool HandoffConnectInFlight => _handoffConnectInFlight;

    /// <summary>RestartResponse ok: keep zone socket, enter zone-lobby char select.</summary>
    public void BeginZoneLobbyRestartToCharacterSelect()
    {
        ResetActiveWorldClientState();
        ZoneLobbyActive = true;
        _bufferedZoneLobbyRoster = null;
        _zoneLobbyRosterRequestSent = false;
        ConnectionHealth.SetZoneLobbyActive(true);
    }

    public void NotifyZoneLobbyFrontEndReady()
    {
        if (!ZoneLobbyActive)
            return;

        NetLobbyFlow lobbyFlow = LobbyFlowOrLogError(nameof(NotifyZoneLobbyFrontEndReady));
        if (lobbyFlow == null)
            return;

        if (_bufferedZoneLobbyRoster != null)
        {
            CharacterRosterMsg roster = _bufferedZoneLobbyRoster;
            _bufferedZoneLobbyRoster = null;
            lobbyFlow.ApplyCharacterRoster(roster);
            return;
        }

        if (_zoneLobbyRosterRequestSent)
            return;

        _zoneLobbyRosterRequestSent = true;
        _ = RequestRoster();
    }

    /// <summary>Explicit Re-Login from char select: close zone without a disconnect banner.</summary>
    public void CloseZoneLobbyForRelogin()
    {
        if (!ZoneLobbyActive)
            return;

        ZoneLobbyActive = false;
        ConnectionHealth.SetZoneLobbyActive(false);
        _bufferedZoneLobbyRoster = null;
        _zoneLobbyRosterRequestSent = false;
        _handoffConnectInFlight = false;

        NetTransport zone = _zone;
        _zone = null;
        _suppressDisconnectBannerOnClose = true;
        _helloZone = false;
        SessionObjectId = 0;
        zone?.Dispose();
        BumpZoneEpoch("zone-lobby-relogin");
    }

    internal void ClearZoneLobbyAtHandoffConnectStart()
    {
        ZoneLobbyActive = false;
        ConnectionHealth.SetZoneLobbyActive(false);
        _bufferedZoneLobbyRoster = null;
        _zoneLobbyRosterRequestSent = false;
        _handoffConnectInFlight = true;
    }

    internal void EndHandoffConnect()
    {
        _handoffConnectInFlight = false;
    }

    internal NetTransport LobbyTransportForTests => _lobbyFlow != null ? _lobbyFlow.LobbyTransport : null;

    internal bool ConsumeSuppressDisconnectBanner()
    {
        bool suppress = _suppressDisconnectBannerOnClose;
        _suppressDisconnectBannerOnClose = false;
        return suppress;
    }

    internal void OnZoneLobbyCharacterRoster(CharacterRosterMsg roster)
    {
        if (!ZoneLobbyActive)
        {
            Debug.LogError("[Net] CharacterRoster on zone socket without ZoneLobbyActive.");
            return;
        }

        if (!AppFlow.IsFrontEndRevealed)
        {
            _bufferedZoneLobbyRoster = roster;
            return;
        }

        NetLobbyFlow lobbyFlow = LobbyFlowOrLogError(nameof(OnZoneLobbyCharacterRoster));
        if (lobbyFlow == null)
            return;

        lobbyFlow.ApplyCharacterRoster(roster);
    }

    internal NetTransport ResolveLobbyCommandTransport()
    {
        if (ZoneLobbyActive)
        {
            if (_zone != null && _zone.Connected)
                return _zone;
            return null;
        }

        return _lobbyFlow != null ? _lobbyFlow.LobbyTransport : null;
    }

    internal void ApplyZoneLobbyOpcode(ZoneApplyPacket packet)
    {
        if (!ZoneLobbyActive || packet == null)
            return;

        if (packet.Envelope == null)
        {
            Debug.LogError(
                "[Net] zone-lobby opcode 0x" + packet.Opcode.ToString("X4") + " missing envelope for lobby dispatch.");
            return;
        }

        NetLobbyFlow lobbyFlow = LobbyFlowOrLogError(nameof(ApplyZoneLobbyOpcode));
        if (lobbyFlow == null)
            return;

        lobbyFlow.DispatchLobbyEnvelope(packet.Envelope);
    }

    NetLobbyFlow LobbyFlowOrLogError(string caller)
    {
        if (_lobbyFlow != null)
            return _lobbyFlow;

        LogMissingLobbyFlow(caller);
        return null;
    }

    static void LogMissingLobbyFlow(string caller) =>
        Debug.LogError(
            "[NetSession] " + caller
            + ": NetLobbyFlow is missing — the session host must be created via AppLifetimeScope "
            + "(CreateForCompositionRoot) or Unity Awake on a NetSession component.");
}