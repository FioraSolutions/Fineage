using System.Collections;
using System.Collections.Generic;
using Fineage.Net.Contract;
using UnityEngine;

public partial class ServerSelectWindow : L2Window
{
    /// <summary>L2J ServerList path — still used by live lobby until #3037 PR3 wires Net.</summary>
    public void UpdateServerList(int lastServer, List<ServerData> serverData, Dictionary<int, int> charsOnServers)
    {
        _ = charsOnServers;
        _netPreviewList = null;
        ResetWindow();

        _serverData = serverData;
        var legacyRows = new List<(int serverId, string name, string traffic, string type, bool online)>();
        for (int i = 0; i < serverData.Count; i++)
        {
            ServerData entry = serverData[i];
            legacyRows.Add((
                entry.serverId,
                ParseServerName(entry.serverId),
                ParseServerTraffic(entry.status),
                "Normal",
                entry.status != 0));
        }

        ApplyPresentation(ServerSelectPresentation.FromLegacyRows(legacyRows, lastServer));

        for (int i = 0; i < serverData.Count; i++)
        {
            if (serverData[i].serverId == lastServer)
                SelectServer(i);
        }

        if (lastServer == 0 && _serverData != null && _serverData.Count > 0)
            SelectServer(0);

        if (FineageDev.AutoAdvanceLobby && _serverData != null && _serverData.Count > 0)
            StartCoroutine(AutoConfirm());
    }

    /// <summary>Native Net contract preview with stub ping samples — not hooked from live lobby in PR2.</summary>
    internal void ApplyNetServerListPreview(
        ServerListMsg message,
        IReadOnlyDictionary<int, int> stubPingMsByServerId)
    {
        _netPreviewList = message;
        _serverData = null;
        _selectServerData = null;
        ResetWindow();
        ApplyPresentation(ServerSelectNetBinding.FromServerList(message, stubPingMsByServerId ?? new Dictionary<int, int>()));

        int selectRow = 0;
        for (int i = 0; i < _listPresentation.Rows.Count; i++)
        {
            if (_listPresentation.Rows[i].ServerId == message.LastServerId)
            {
                selectRow = i;
                break;
            }
        }

        if (_listPresentation.Rows.Count > 0)
            SelectServer(selectRow);
    }

    void ApplyPresentation(ServerSelectListPresentation presentation)
    {
        _listPresentation = presentation;
        if (_listContentContainer == null || _rowTemplate == null)
            return;

        _serverRowElements = ServerSelectUiBinder.BindRows(
            _listContentContainer,
            _rowTemplate,
            presentation,
            SelectServer);
    }

    IEnumerator AutoConfirm()
    {
        yield return null;
        yield return null;
        if (!_isWindowHidden)
            ConfirmButtonPressed();
    }

    public void SelectServer(int rowId)
    {
        _selectedRowIndex = rowId;
        ServerSelectUiBinder.SelectRowIndex(_serverRowElements, rowId);

        if (_listPresentation == null || rowId < 0 || rowId >= _listPresentation.Rows.Count)
            return;

        _selectedServerId = _listPresentation.Rows[rowId].ServerId;

        if (_serverData != null && rowId < _serverData.Count)
        {
            ServerData entry = _serverData[rowId];
            if (entry.ip == null)
                return;
            _selectServerData = entry;
        }
    }
}