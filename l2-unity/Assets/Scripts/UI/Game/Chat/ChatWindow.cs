using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;
using VContainer;

public partial class ChatWindow : L2Window
{

    private VisualTreeAsset _messageLabelTemplate;
    private TextField _chatInput;
    private VisualElement _chatInputContainer;
    private ChatTab _activeTab;

    [SerializeField] public List<ChatTab> _tabs;
    [SerializeField] private bool _chatOpened = false;
    [SerializeField] private float _chatWindowMinWidth = 348f;
    [SerializeField] private float _chatWindowMaxWidth = 500f;
    [SerializeField] private float _chatWindowMinHeight = 187f;
    [SerializeField] private float _chatWindowMaxHeight = 600f;

    public bool ChatOpened { get { return _chatOpened; } }

    /// <summary>True after the tab labels exist. Zone chat lines wait for this.</summary>
    public bool Ready { get; private set; }

    private static ChatWindow _instance;
    [Obsolete("Use [Inject] / PacketServices instead")]
    public static ChatWindow Instance { get { return _instance; } }
}
