using System.Collections.Generic;
using Fineage.Net.Contract;
using UnityEngine;
using UnityEngine.UIElements;
using VContainer;

public partial class ServerSelectWindow : L2Window
{
    [Inject] LoginRuntime _login;
    [Inject] IZoneTransport _zoneTransport;

    private IZoneTransport Transport =>
        _zoneTransport ?? (App.HasContainer ? App.Resolve<IZoneTransport>() : null);

    private LoginWindow LoginWin => LoginPacketServices.LoginWindow;

    private VisualTreeAsset _rowTemplate;
    private VisualElement _listContentContainer;
    private List<VisualElement> _serverRowElements;
    private List<ServerData> _serverData;
    private ServerSelectListPresentation _listPresentation;
    private ServerListMsg _netLiveList;
    private readonly Dictionary<int, int> _netPingMsByServerId = new Dictionary<int, int>();
    private int _selectedRowIndex = -1;
    private int _selectedServerId = -1;
    private ServerData _selectServerData;
    private Button _confirmButton;
    private Label _netStatusLabel;

    private static ServerSelectWindow _instance;
    [System.Obsolete("Use [Inject] or LoginPacketServices.ServerSelect instead")]
    public static ServerSelectWindow Instance { get { return _instance; } }

    internal ServerSelectListPresentation CurrentPresentationForTest => _listPresentation;
}