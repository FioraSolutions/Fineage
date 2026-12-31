using System;
using System.Threading.Tasks;
using Fineage.Net.Contract;
using UnityEngine;

public sealed partial class NetLobbyFlow
{
    readonly Func<NetTransport> _lobbyCommandTransport;
    readonly Func<bool> _handoffConnectInFlight;
    readonly Func<bool> _consumeReturnToLoginOnHandoffFailure;

    public NetLobbyFlow(
        Func<uint> nextSeq,
        Action<Action> post,
        Action resetLobbySession,
        Action<int> setCharacterId,
        Action resetSessionObjectId,
        Func<HandoffMsg, Task> connectZoneForHandoff,
        Func<NetTransport> lobbyCommandTransport,
        Func<bool> handoffConnectInFlight,
        Func<bool> consumeReturnToLoginOnHandoffFailure,
        Action<AuthResultMsg> authResult,
        Action<CharacterRosterMsg> rosterReceived,
        Action<DeleteResultMsg> deleteResultReceived,
        Action<HandoffMsg> handoffReceived)
    {
        _nextSeq = nextSeq ?? throw new ArgumentNullException(nameof(nextSeq));
        _post = post ?? throw new ArgumentNullException(nameof(post));
        _resetLobbySession = resetLobbySession ?? throw new ArgumentNullException(nameof(resetLobbySession));
        _setCharacterId = setCharacterId ?? throw new ArgumentNullException(nameof(setCharacterId));
        _resetSessionObjectId = resetSessionObjectId ?? throw new ArgumentNullException(nameof(resetSessionObjectId));
        _connectZoneForHandoff = connectZoneForHandoff ?? throw new ArgumentNullException(nameof(connectZoneForHandoff));
        _lobbyCommandTransport = lobbyCommandTransport ?? throw new ArgumentNullException(nameof(lobbyCommandTransport));
        _handoffConnectInFlight = handoffConnectInFlight ?? throw new ArgumentNullException(nameof(handoffConnectInFlight));
        _consumeReturnToLoginOnHandoffFailure = consumeReturnToLoginOnHandoffFailure;
        _authResult = authResult;
        _rosterReceived = rosterReceived;
        _deleteResultReceived = deleteResultReceived;
        _handoffReceived = handoffReceived;
    }

    NetTransport CommandTransport => _lobbyCommandTransport();

    public void Dispose()
    {
        DisposeLobby();
    }

    public bool IsLobbyConnected => _lobby != null && _lobby.Connected;

    public void DisposeLobby()
    {
        StopHealthProbes();
        NetTransport previous = _lobby;
        _lobby = null;
        previous?.Dispose();
    }

    public void ResetForDisconnect()
    {
        _awaitingLoginUi = false;
        _helloLobby = false;
        _handoff = null;
        BumpFlowSession();
        _serverSelectUiVisible = false;
        LoginPacketServices.Characters?.CancelLobbyRosterBuild();
        LobbyRosterLoginWarmup.Cancel();
        DisposeLobby();
    }

    void OnLobbyClosed(NetTransport closed, string reason)
    {
        if (!ReferenceEquals(_lobby, closed))
            return;

        _lobby = null;
        closed?.Dispose();
        Debug.Log("[Net] lobby " + reason);
        OnServerSelectLobbyClosed(reason);
        _awaitingLoginUi = false;
        // Login commonly drops the lobby socket after Handoff. Zone enter is already
        // in flight — aborting it here left Start appearing to do nothing.
        if (HasHandoff)
            return;
        if (CharSelectEnterWorld.IsEntering)
        {
            CharSelectEnterWorld.Failed("Login connection lost.");
            return;
        }
        ShowLoginFailure("Connection lost.");
    }
}
