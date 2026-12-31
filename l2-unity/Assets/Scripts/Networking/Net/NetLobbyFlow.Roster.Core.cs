using System;
using System.Threading.Tasks;
using Fineage.Net.Contract;
using UnityEngine;

public sealed partial class NetLobbyFlow
{
    public async Task BeginLobby(string account, string password, bool registerIfMissing = false)
    {
        // A new login attempt replaces the previous "Disconnected from server" banner (#2898).
        ConnectionHealth.OnLoginAttempt();
        _resetLobbySession();
        BumpFlowSession();
        _serverSelectUiVisible = false;
        _selectServerInFlight = false;
        _awaitingServerList = false;
        _serverRequiredRetried = false;
        _autoSelectServerId = 0;
        _lobbyHelloFeatures = 0;
        // Dispose of a previous lobby may fire OnLobbyClosed — ignore until the new connect sticks.
        _awaitingLoginUi = false;
        try
        {
            DisposeLobby();
            _helloLobby = false;
            NetTransport lobby = null;
            lobby = new NetTransport(OnLobbyPacket, reason =>
            {
                NetTransport closed = lobby;
                _post(() => OnLobbyClosed(closed, reason));
            });
            _lobby = lobby;
            await _lobby.ConnectAsync(FineageWireConfig.LoginHost, FineageWireConfig.LoginPort);
            _awaitingLoginUi = true;
            await SendHelloAsync(_lobby, "unity-net");
            await WaitUntil(() => _helloLobby, 5f);
            if ((ProtocolCapabilities.FeatureServerSelect & _lobbyHelloFeatures) == 0)
            {
                Debug.LogError("[Net] Login HelloAck missing FeatureServerSelect");
                _awaitingLoginUi = false;
                ShowLoginFailure("Server list not supported by login server");
                DisposeLobby();
                return;
            }

            await _lobby.SendAsync(
                NetOpcode.Auth,
                NetCodec.EncodeAuth(new AuthMsg
                {
                    Account = account,
                    Password = password,
                    RegisterIfMissing = registerIfMissing,
                    Language = PlayerLanguage.Tag
                }),
                _nextSeq());
        }
        catch (Exception ex)
        {
            Debug.LogError("[Net] BeginLobby failed: " + ex.Message);
            _awaitingLoginUi = false;
            _post(() => ShowLoginFailure(ex.Message));
        }
    }

    static void ShowLoginFailure(string message)
    {
        LoginWindow loginWindow = LoginPacketServices.LoginWindow;
        if (loginWindow == null)
            return;
        string text = string.IsNullOrWhiteSpace(message) ? "Login failed." : message.Trim();
        loginWindow.ShowErrorText(text);
    }

    public async Task RequestRoster()
    {
        NetTransport transport = CommandTransport;
        if (transport == null || !transport.Connected)
            return;
        await transport.SendAsync(
            NetOpcode.ListCharacters,
            NetCodec.EncodeListCharacters(new ListCharactersMsg()),
            _nextSeq());
    }

    public async Task SelectCharacter(int characterId, string name = "", int slot = -1)
    {
        if (_handoffConnectInFlight())
            return;

        NetTransport transport = CommandTransport;
        if (transport == null || !transport.Connected)
        {
            _post(() => CharSelectEnterWorld.Failed("Login connection lost."));
            return;
        }
        try
        {
            await transport.SendAsync(
                NetOpcode.SelectCharacter,
                NetCodec.EncodeSelectCharacter(new SelectCharacterMsg
                {
                    CharacterId = characterId,
                    Name = name ?? "",
                    Slot = slot
                }),
                _nextSeq());
        }
        catch (Exception ex)
        {
            Debug.LogError("[Net] SelectCharacter failed: " + ex.Message);
            _post(() => CharSelectEnterWorld.Failed("Login connection lost."));
        }
    }
}
