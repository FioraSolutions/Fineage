using System.Collections.Generic;
using System.Threading.Tasks;
using UnityEngine;
using UnityEngine.UIElements;
using VContainer;

public partial class ServerSelectWindow
{
    string ParseServerName(int serverId) => ServerNameDAO.GetServer(serverId);

    string ParseServerTraffic(int status)
    {
        switch (status)
        {
            case 0: return "Down";
            case 1: return "Light";
            case 2: return "Good";
            case 3: return "Heavy";
            case 4: return "Full";
            case 5: return "GM Only";
            default: return "Unknown";
        }
    }

    void ResetWindow()
    {
        if (_serverRowElements != null)
        {
            foreach (VisualElement row in _serverRowElements)
                row?.RemoveFromHierarchy();
            _serverRowElements.Clear();
        }

        _listContentContainer?.Clear();
        _listPresentation = null;

        if (_serverData != null)
        {
            _serverData.Clear();
            _serverData = null;
        }

        _selectedRowIndex = -1;
        SetServerId(-1);
        _selectServerData = null;
    }

    void SetServerId(int id) => _selectedServerId = id;

    void ConfirmButtonPressed()
    {
        if (_charSelectEntryLock)
            return;

        if (_netLiveList != null)
        {
            if (_selectedServerId <= 0 || !IsSelectedServerSelectableForNet())
                return;
            if (_confirmButton != null && !_confirmButton.enabledSelf)
                return;
            NetSession session = NetSession.TryGetBound();
            if (session != null)
                _ = session.ConfirmServerSelection(_selectedServerId);
            return;
        }

        bool online = false;
        if (_selectServerData != null)
            online = _selectServerData.status != 0 && _selectedServerId >= 0;

        LobbyFlowLog.Info("Confirm serverId=" + _selectedServerId +
                          " status=" + (_selectServerData != null ? _selectServerData.status.ToString() : "null") +
                          " online=" + online);

        if (online)
            LobbyFlowLog.Warn("ServerSelect: RequestServerLogin has no Net equivalent — Net lobby skips server select");
        else
        {
            LobbyFlowLog.Warn("Confirm rejected — server offline/invalid; disconnect zone session");
            if (LoginWin != null)
                LoginWin.ShowErrorText("Your login attempt failed due to high server load. Please try again later");
        }

        IZoneTransport transport = Transport;
        if (transport != null)
            transport.Disconnect();
    }

    void CancelButtonPressed()
    {
        if (_netLiveList != null)
        {
            NetSession session = NetSession.TryGetBound();
            session?.CancelServerSelection();
            return;
        }

        IZoneTransport transport = Transport;
        if (transport != null)
            transport.Disconnect();
    }
}