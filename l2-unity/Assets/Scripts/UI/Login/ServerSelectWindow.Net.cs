using System.Collections;
using System.Collections.Generic;
using Fineage.Net.Contract;
using UnityEngine;

public partial class ServerSelectWindow
{
    public void BindLiveNetServerList(ServerListMsg message, int preserveSelectedServerId)
    {
        _netLiveList = message;
        _serverData = null;
        _selectServerData = null;
        _netPingMsByServerId.Clear();
        ResetWindow();

        int selectRow = ResolveInitialRow(message, preserveSelectedServerId);
        ApplyNetPresentation();
        if (_listPresentation.Rows.Count > 0)
            SelectServer(selectRow);
    }

    public void ApplyNetPingSample(int serverId, int? pingMs)
    {
        if (_netLiveList == null || _listPresentation == null)
            return;

        if (pingMs != null && pingMs >= 0)
            _netPingMsByServerId[serverId] = pingMs.Value;
        else
            _netPingMsByServerId.Remove(serverId);

        for (int i = 0; i < _listPresentation.Rows.Count; i++)
        {
            ServerSelectRowPresentation row = _listPresentation.Rows[i];
            if (row.ServerId != serverId)
                continue;
            bool pingable = ServerSelectPresentation.IsPingableStatus(FindNetStatus(serverId));
            int? sample = pingMs;
            if (_netPingMsByServerId.TryGetValue(serverId, out int stored))
                sample = stored;
            row.PingLabel = ServerSelectPresentation.FormatPingLabel(sample, pingable);
            row.PingToneClass = ServerSelectPresentation.ToneForPingMs(sample, pingable);
            RefreshNetRowPing(i, row);
            break;
        }
    }

    string FindNetStatus(int serverId)
    {
        GameServerEntryNet[] servers = _netLiveList?.Servers;
        if (servers == null)
            return "offline";
        for (int i = 0; i < servers.Length; i++)
        {
            if (servers[i].ServerId == serverId)
                return servers[i].Status;
        }

        return "offline";
    }

    void RefreshNetRowPing(int rowIndex, ServerSelectRowPresentation row)
    {
        if (_serverRowElements == null || rowIndex < 0 || rowIndex >= _serverRowElements.Count)
            return;
        ServerSelectUiBinder.UpdatePingLabel(_serverRowElements[rowIndex], row.PingLabel, row.PingToneClass);
    }

    void ApplyNetPresentation()
    {
        ApplyPresentation(ServerSelectNetBinding.FromServerList(_netLiveList, _netPingMsByServerId));
    }

    int ResolveInitialRow(ServerListMsg message, int preserveSelectedServerId)
    {
        if (message?.Servers == null || message.Servers.Length == 0)
            return 0;

        int preferredId = preserveSelectedServerId > 0 ? preserveSelectedServerId : message.LastServerId;
        int preferredRow = -1;
        int firstSelectableRow = -1;
        for (int i = 0; i < message.Servers.Length; i++)
        {
            GameServerEntryNet entry = message.Servers[i];
            if (!ServerSelectPresentation.IsSelectableStatus(entry.Status))
                continue;
            if (firstSelectableRow < 0)
                firstSelectableRow = i;
            if (entry.ServerId == preferredId)
                preferredRow = i;
        }

        if (preferredRow >= 0)
            return preferredRow;
        if (firstSelectableRow >= 0)
            return firstSelectableRow;
        return 0;
    }

    public int GetSelectedServerIdForNet() => _selectedServerId;

    public int GetFirstSelectableServerIdForNet()
    {
        if (_listPresentation == null)
            return -1;
        for (int i = 0; i < _listPresentation.Rows.Count; i++)
        {
            if (_listPresentation.Rows[i].Selectable)
                return _listPresentation.Rows[i].ServerId;
        }

        return -1;
    }

    public bool HasSelectableNetRow() => GetFirstSelectableServerIdForNet() > 0;

    public bool IsSelectedServerSelectableForNet()
    {
        if (_netLiveList == null || _selectedServerId <= 0)
            return false;
        return ServerSelectPresentation.IsSelectableStatus(FindNetStatus(_selectedServerId));
    }

    public void ClearNetStatusMessage() => SetConnectionStatusMessage(string.Empty);

    public void SetNetConfirmEnabled(bool enabled)
    {
        if (_confirmButton != null)
            _confirmButton.SetEnabled(enabled);
    }

    public void ShowNetEmptyListMessage(string message)
    {
        ShowNetServerSelectUiChrome();
        ResetWindow();
        SetConnectionStatusMessage(message);
        SetNetConfirmEnabled(false);
    }

    /// <summary>Public entry for net/lobby callers; all connection text goes through <see cref="SetConnectionStatusMessage"/>.</summary>
    public void ShowNetStatusMessage(string message) => SetConnectionStatusMessage(message);

    void SetConnectionStatusMessage(string message)
    {
        string body = message ?? string.Empty;
        if (_netStatusLabel != null)
        {
            _netStatusLabel.text = body;
            return;
        }

        if (!string.IsNullOrEmpty(body) && LoginWin != null)
            LoginWin.ShowErrorText(body);
    }

    void ShowNetServerSelectUiChrome()
    {
        GameManager manager = LoginPacketServices.Manager;
        if (manager != null)
            manager.GameState = GameState.SERVER_LIST;
        LoginPacketServices.Ui?.ShowServerSelectWindow();
    }

    public void DevAutoConfirmNet(int serverId)
    {
        StartCoroutine(DevAutoConfirmNetCoroutine(serverId));
    }

    IEnumerator DevAutoConfirmNetCoroutine(int serverId)
    {
        yield return null;
        yield return null;
        if (_isWindowHidden || _netLiveList == null)
            yield break;
        _selectedServerId = serverId;
        ConfirmButtonPressed();
    }

    void NotifyNetServerSelectHidden()
    {
        NetSession session = NetSession.TryGetBound();
        session?.NotifyServerSelectWindowHidden();
    }

    public override void HideWindow()
    {
        _charSelectEntryLock = false;
        base.HideWindow();
        NotifyNetServerSelectHidden();
    }
}