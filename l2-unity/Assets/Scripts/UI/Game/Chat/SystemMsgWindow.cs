using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;
using VContainer;

public partial class SystemMsgWindow : L2Window
{
    const int MaxLines = 80;
    const float LineHeight = 14f;
    const float FramePad = 8f;

    static SystemMsgWindow _instance;
    [Obsolete("Use [Inject] / PacketServices instead")]
    public static SystemMsgWindow Instance => _instance;

    VisualElement _content;
    ScrollView _list;
    readonly List<Label> _lines = new();
    readonly List<string> _pending = new();
    VisualElement _chatAnchor;
    bool _ready;






    /// <summary>SystemMsgWnd lives in ChatStack above ChatWnd (xdat gap 5 px).</summary>






}
