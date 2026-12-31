using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Fineage.Net.Contract;
using UnityEngine;

public sealed partial class NetLobbyFlow
{
    const float SelectServerTimeoutSeconds = 15f;
    const float ServerListTimeoutSeconds = 15f;

    uint _lobbyHelloFeatures;
    int _flowSessionId;
    ServerListMsg _serverList;
    ZoneHealthProbeService _healthProbes;
    bool _serverSelectUiVisible;
    bool _selectServerInFlight;
    bool _awaitingServerList;
    bool _serverRequiredRetried;
    int _chosenServerId;
    int _autoSelectServerId;
    int _serverListSession;
    int _selectServerSession;

    public int FlowSessionId => _flowSessionId;
    public int ChosenServerId => _chosenServerId;

    void BumpFlowSession()
    {
        _flowSessionId++;
        StopHealthProbes();
    }

    void StopHealthProbes()
    {
        _healthProbes?.Dispose();
        _healthProbes = null;
    }

    async Task RequestServerListAsync()
    {
        _serverListSession = _flowSessionId;
        NetTransport transport = CommandTransport;
        if (transport == null || !transport.Connected)
            return;
        await transport.SendAsync(
            NetOpcode.ListServers,
            NetCodec.EncodeListServers(new ListServersMsg()),
            _nextSeq()).ConfigureAwait(false);
    }

    async Task BeginServerListAfterAuthAsync()
    {
        _awaitingServerList = true;
        await RequestServerListAsync().ConfigureAwait(false);
        int session = _flowSessionId;
        try
        {
            await WaitUntil(() => !_awaitingServerList || session != _flowSessionId, ServerListTimeoutSeconds)
                .ConfigureAwait(false);
        }
        catch (TimeoutException)
        {
            /* WaitUntil timeout — handle below */
        }

        if (!_awaitingServerList || session != _flowSessionId)
            return;

        _awaitingServerList = false;
        _awaitingLoginUi = false;
        ShowLoginFailure("Game server list timed out. Please try again.");
        DisposeLobby();
    }

    async Task RequestServerListWithTimeoutAsync()
    {
        _awaitingServerList = true;
        await RequestServerListAsync().ConfigureAwait(false);
        int session = _flowSessionId;
        try
        {
            await WaitUntil(() => !_awaitingServerList || session != _flowSessionId, ServerListTimeoutSeconds)
                .ConfigureAwait(false);
        }
        catch (TimeoutException)
        {
            /* WaitUntil timeout — handle below */
        }

        if (!_awaitingServerList || session != _flowSessionId)
            return;

        _awaitingServerList = false;
        ShowServerSelectError("Server list timed out. Try again.");
        SetServerSelectConfirmEnabled(SelectedServerConfirmEnabled());
    }

    public async Task TryAutoSelectServerAfterRestartAsync(int serverId)
    {
        if (serverId <= 0)
        {
            await RequestServerListWithTimeoutAsync().ConfigureAwait(false);
            return;
        }

        _autoSelectServerId = serverId;
        await SendSelectServerAsync(serverId, fromAutoReselect: true).ConfigureAwait(false);
    }

    public async Task ConfirmServerSelection(int serverId)
    {
        if (_selectServerInFlight)
            return;
        if (serverId <= 0)
            return;
        await SendSelectServerAsync(serverId, fromAutoReselect: false).ConfigureAwait(false);
    }

    async Task SendSelectServerAsync(int serverId, bool fromAutoReselect)
    {
        NetTransport transport = CommandTransport;
        if (transport == null || !transport.Connected)
        {
            if (fromAutoReselect)
                await FallBackToServerSelectUiAsync("Could not reach login server.").ConfigureAwait(false);
            else
                ShowServerSelectError("Login connection lost.");
            return;
        }

        _selectServerInFlight = true;
        _selectServerSession = _flowSessionId;
        SetServerSelectConfirmEnabled(false);
        try
        {
            await transport.SendAsync(
                NetOpcode.SelectServer,
                NetCodec.EncodeSelectServer(new SelectServerMsg { ServerId = serverId }),
                _nextSeq()).ConfigureAwait(false);
            try
            {
                await WaitUntil(() => !_selectServerInFlight, SelectServerTimeoutSeconds).ConfigureAwait(false);
            }
            catch (TimeoutException)
            {
                /* WaitUntil timeout — handle below */
            }

            if (!_selectServerInFlight)
                return;

            _selectServerInFlight = false;
            _autoSelectServerId = 0;
            SetServerSelectConfirmEnabled(SelectedServerConfirmEnabled());
            if (fromAutoReselect)
            {
                await FallBackToServerSelectUiAsync("Server selection timed out.").ConfigureAwait(false);
                return;
            }

            ShowServerSelectError("Server selection timed out. Try again.");
        }
        catch (Exception ex)
        {
            _selectServerInFlight = false;
            SetServerSelectConfirmEnabled(SelectedServerConfirmEnabled());
            Debug.LogError("[Net] SelectServer failed: " + ex.Message);
            if (fromAutoReselect)
                await FallBackToServerSelectUiAsync(ex.Message).ConfigureAwait(false);
            else
                ShowServerSelectError("Could not select server.");
        }
    }

    void HandleServerList(ServerListMsg list)
    {
        if (_serverListSession != _flowSessionId)
            return;
        _awaitingServerList = false;
        _serverList = list;
        GameServerEntryNet[] servers = list.Servers ?? Array.Empty<GameServerEntryNet>();
        if (servers.Length == 0)
        {
            StopHealthProbes();
            ShowServerSelectEmpty("No game servers are available.");
            return;
        }

        ServerSelectWindow window = LoginPacketServices.ServerSelect;
        if (window == null)
        {
            Debug.LogError("[Net] ServerSelectWindow missing during ServerList");
            return;
        }

        int preserveServerId = window.GetSelectedServerIdForNet();
        _serverSelectUiVisible = true;
        ShowNetServerSelectUi();

        window.BindLiveNetServerList(list, preserveServerId);
        window.ClearNetStatusMessage();
        SetServerSelectConfirmEnabled(window.IsSelectedServerSelectableForNet());
        StartHealthProbes(servers);
        TryDevAutoConfirm(window);
    }

    void HandleSelectServerResult(SelectServerResultMsg result)
    {
        if (_selectServerSession != _flowSessionId)
            return;
        _selectServerInFlight = false;

        if (result.Ok)
        {
            _chosenServerId = result.ServerId > 0 ? result.ServerId : _chosenServerId;
            _autoSelectServerId = 0;
            StopHealthProbes();
            LockServerSelectForRosterPending();
            _ = RequestRoster();
            return;
        }

        SetServerSelectConfirmEnabled(SelectedServerConfirmEnabled());
        if (_autoSelectServerId > 0)
        {
            int failedAuto = _autoSelectServerId;
            _autoSelectServerId = 0;
            _ = FallBackToServerSelectUiAsync(LobbyCharacterText.ErrorMessage(result.Code, result.Message), failedAuto);
            return;
        }

        ShowServerSelectError(LobbyCharacterText.ErrorMessage(result.Code, result.Message));
    }

    async Task FallBackToServerSelectUiAsync(string message, int failedAutoServerId = 0)
    {
        _autoSelectServerId = 0;
        _ = failedAutoServerId;
        await RequestServerListWithTimeoutAsync().ConfigureAwait(false);
        if (!string.IsNullOrWhiteSpace(message))
            ShowServerSelectError(message);
    }

    static void ShowNetServerSelectUi()
    {
        GameManager manager = LoginPacketServices.Manager;
        if (manager != null)
            manager.GameState = GameState.SERVER_LIST;
        LoginPacketServices.Ui?.ShowServerSelectWindow();
    }

    void StartHealthProbes(IReadOnlyList<GameServerEntryNet> servers)
    {
        StopHealthProbes();
        int session = _flowSessionId;
        _healthProbes = new ZoneHealthProbeService(_post, (serverId, pingMs) =>
        {
            if (session != _flowSessionId)
                return;
            ServerSelectWindow window = LoginPacketServices.ServerSelect;
            window?.ApplyNetPingSample(serverId, pingMs);
        });
        _healthProbes.Start(session, servers);
    }

    void OnServerSelectLobbyClosed(string reason)
    {
        if (!_serverSelectUiVisible)
            return;
        StopHealthProbes();
        _serverSelectUiVisible = false;
        _selectServerInFlight = false;
        ShowServerSelectError("Login connection lost (" + reason + ").");
    }

    public void CancelServerSelection()
    {
        BumpFlowSession();
        _serverSelectUiVisible = false;
        _selectServerInFlight = false;
        HideServerSelectUi();
        DisposeLobby();
        ShowLoginFailure("Server selection cancelled.");
    }

    public void OnServerSelectWindowHidden()
    {
        if (!_serverSelectUiVisible)
            return;
        BumpFlowSession();
        _serverSelectUiVisible = false;
        StopHealthProbes();
    }

    bool HasSelectableServer()
    {
        ServerSelectWindow window = LoginPacketServices.ServerSelect;
        return window != null && window.HasSelectableNetRow();
    }

    static bool SelectedServerConfirmEnabled()
    {
        ServerSelectWindow window = LoginPacketServices.ServerSelect;
        return window != null && window.IsSelectedServerSelectableForNet();
    }

    static void SetServerSelectConfirmEnabled(bool enabled)
    {
        LoginPacketServices.ServerSelect?.SetNetConfirmEnabled(enabled);
    }

    static void HideServerSelectUi()
    {
        LoginPacketServices.ServerSelect?.HideWindow();
    }

    static void LockServerSelectForRosterPending()
    {
        ServerSelectWindow window = LoginPacketServices.ServerSelect;
        if (window == null)
            return;
        window.SetCharSelectEntryLock(true, "Loading characters…");
    }

    static void ShowServerSelectEmpty(string message)
    {
        LoginPacketServices.ServerSelect?.ShowNetEmptyListMessage(message);
    }

    static void ShowServerSelectError(string message)
    {
        if (string.IsNullOrWhiteSpace(message))
            return;
        LoginPacketServices.ServerSelect?.ShowNetStatusMessage(message);
    }

    static void TryDevAutoConfirm(ServerSelectWindow window)
    {
        if (!FineageDev.AutoAdvanceLobby || window == null)
            return;
        int serverId = window.GetFirstSelectableServerIdForNet();
        if (serverId <= 0)
            return;
        window.DevAutoConfirmNet(serverId);
    }

    bool HandleServerRequiredReject()
    {
        if (_serverRequiredRetried)
            return false;
        _serverRequiredRetried = true;
        _ = RequestServerListWithTimeoutAsync();
        return true;
    }
}