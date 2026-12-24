using System.Collections.Generic;
using NUnit.Framework;

/// <summary>
/// Documents lobby→world handoff expectations for <see cref="IGameManager.IsSwitchingServer"/> (#2771).
/// </summary>
public sealed class LobbyWorldEntryHandoffEditModeTests
{
    [Test]
    public void IsWorldEntry_still_valid_when_lobby_socket_closed_during_server_switch()
    {
        var game = new FakeGameManagerForWorldEntry { IsSwitchingServer = true };
        Assert.IsTrue(
            LobbyWorldEntryValidityProbe.CanEnterWorld(
                game,
                worldEntryRequested: true,
                lobbyConnected: false));
    }

    [Test]
    public void IsWorldEntry_invalid_when_lobby_drops_without_server_switch()
    {
        var game = new FakeGameManagerForWorldEntry { IsSwitchingServer = false };
        Assert.IsFalse(
            LobbyWorldEntryValidityProbe.CanEnterWorld(
                game,
                worldEntryRequested: true,
                lobbyConnected: false));
    }

    sealed class FakeGameManagerForWorldEntry : IGameManager
    {
        public int ProtocolVersion => 0;
        public bool IsSwitchingServer { get; set; }
        public bool WorldSpawnReady { get; set; }
        public GameState GameState { get; set; } = GameState.CHAR_SELECT;

        public void OnLoginServerConnected() { }
        public void OnLoginServerAuthAllowed() { }
        public void OnLoginServerPlayOk() { }
        public void OnConnectingToGameServer() { }
        public void OnReceivedServerList(byte lastServer, List<ServerData> serverData, Dictionary<int, int> charsOnServers) { }
        public void OnAuthAllowed() { }
        public void OnCharacterSelect() { }
        public void OnCreateUser(List<PlayerTemplates> playerTemplates) { }
        public void OnCreateUserFail(string text) { }
        public void OnWorldSceneLoaded() { }
        public void OnWorldLoading() { }
        public void OnRelogin() { }
        public void OnDisconnect() { }
        public void QuitGame() { }
    }
}

/// <summary>Mirror of <c>LobbyFlowController.IsWorldEntryStillValid</c> lobby/socket branch.</summary>
static class LobbyWorldEntryValidityProbe
{
    public static bool CanEnterWorld(IGameManager game, bool worldEntryRequested, bool lobbyConnected)
    {
        if (!worldEntryRequested)
            return false;

        if (game.GameState == GameState.IN_GAME)
            return false;

        if (!game.IsSwitchingServer && !lobbyConnected)
            return false;

        return game.GameState == GameState.CHAR_SELECT
            || game.GameState == GameState.CHAR_CREATION;
    }
}