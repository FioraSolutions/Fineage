using System;
using UnityEngine.PlayerLoop;
using VContainer;
using System.Collections;
using UnityEngine;
using UnityEngine.UIElements;

public partial class SystemMenuWindow : L2PopupWindow
{
    [Inject] L2GameUI _gameUi;
    [Inject] AudioManager _audio;

    private static SystemMenuWindow _instance;
    [Obsolete("Use [Inject] / PacketServices instead")]
    public static SystemMenuWindow Instance
    {
        get { return _instance; }
    }








    private OptionWndController _options;






}
