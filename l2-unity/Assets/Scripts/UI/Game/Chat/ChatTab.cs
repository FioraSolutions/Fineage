using System;
using UnityEngine;
using UnityEngine.UIElements;

[System.Serializable]
public class ChatTab
{
    [SerializeField] string _tabName = "Tab";
    [SerializeField] private ChatType _chatType;

    public ChatType ChatType => _chatType;
    public int TabId => (int)_chatType;

    private bool _autoscroll = true;
    private ScrollView _scrollView;
    private VisualElement _content;
    private Scroller _scroller;
    private VisualElement _tabContainer;
    private VisualElement _tabHeader;
    private static int _defaultlabelCount = 161;
    public string TabName { get { return _tabName; } }

    private DataLabel[] _labelArray = new DataLabel[_defaultlabelCount];
    public VisualElement TabContainer { get { return _tabContainer; } }
    public VisualElement TabHeader { get { return _tabHeader; } }
    public Scroller Scroller { get { return _scroller; } }
    private VisualTreeAsset _messageLabelTemplate;

    // True while ScrollToBottomIfFollowing writes the scroll position itself, so the resulting
    // scroller valueChanged is not mistaken for a player scroll.
    private bool _applyingFollowScroll;
    private bool _missingViewportLogged;

    // Scroll position of this page while it was laid out. A page hidden with display:none loses its layout
    // and the ScrollView resets to 0, so a page the player scrolled up is restored from here when shown again.
    private float _lastLaidOutScrollOffset;

    public void SetMessageTemplate(VisualTreeAsset messageLabelTemplate)
    {
        _messageLabelTemplate = messageLabelTemplate;
    }

    public void Initialize(VisualElement chatWindowEle, VisualElement tabContainer, VisualElement tabHeader) {
        _tabContainer = tabContainer;
        _tabHeader = tabHeader;
        // Pages are authored in ChatWindow.uxml; each page owns its ScrollView and Content.
        _scrollView = tabContainer.Q<ScrollView>();
        if (_scrollView == null)
        {
            Debug.LogError($"[ChatTab] ScrollView is missing in tab '{_tabName}'.");
            return;
        }
        // Interlude always draws the chat scrollbar, also for a short log.
        L2InterludeScrollView.ApplyLeftColumn(_scrollView, alwaysVisible: true);
        _scroller = _scrollView.verticalScroller;
        if (_scroller == null)
        {
            Debug.LogError($"[ChatTab] verticalScroller is missing in tab '{_tabName}'.");
            return;
        }
        _content = tabContainer.Q<VisualElement>("Content");
        if (_content == null)
        {
            Debug.LogError($"[ChatTab] Content container is missing in tab '{_tabName}'.");
            return;
        }
        if (_scrollView.contentViewport == null)
        {
            Debug.LogError($"[ChatTab] contentViewport is missing in tab '{_tabName}'.");
            return;
        }

        // Interlude draws the lines against the tab row, not the top of the frame.
        // The scrollable box (contentContainer) keeps the default top-down flow, so its layout height is
        // always the full log height and the ScrollView range matches what is drawn. A short log is pushed
        // to the bottom by the inner Content instead: it is at least as tall as the viewport and lays its
        // lines out from the bottom (see ApplyShortLogBottomAlignment).
        _scrollView.contentContainer.style.flexGrow = 0f;
        _scrollView.contentContainer.style.justifyContent = Justify.FlexStart;
        _content.style.justifyContent = Justify.FlexEnd;

        tabHeader.AddManipulator(new ButtonClickSoundManipulator(tabHeader));

        tabHeader.RegisterCallback<MouseDownEvent>(evt => {
            if(MessagePacketServices.Chat.SwitchTab(this)) {
                AudioPacketServices.Audio.PlayUISound("window_open");
            }
        }, TrickleDown.TrickleDown);

        RegisterPlayerScrollEvent();
        RegisterLayoutFollowEvents();
        CreateEmptyLabel();
    }

    private void CreateEmptyLabel()
    {
        for(int i = 0; i < _defaultlabelCount; i++){
            var template = _messageLabelTemplate.CloneTree();
            var label = template.Q<Label>("Text");

            if(label != null)
            {
                _labelArray[i] = new DataLabel(i, label, false);
                _content.Add(label);
            }
        }
    }

    public void ConcatMessage(string message)
    {
        DataLabel dl = GetDataLabel();
        Label chatContent = dl.GetLabel();
        SetText(chatContent, message);
        dl.SetVisible(true);
        // The new line changes the content geometry; the layout callback then follows the bottom.
        ScrollToBottomIfFollowing();
    }

    private void SetText(Label chatContent , string message)
    {
        if (chatContent.text.Length > 0)
        {
            chatContent.text += "\r\n";
        }
        chatContent.text += message;
    }

    public DataLabel GetDataLabel()
    {
        var hiddenLabel = Array.Find(_labelArray, dl => !dl.IsVisible());
        if (hiddenLabel != null)
        {
            return hiddenLabel;
        }
        else
        {
            return IfDlNotEmpty();
        }
    }

    private DataLabel IfDlNotEmpty()
    {
        ShiftElements(_labelArray);
        return _labelArray[_labelArray.Length - 1];
    }

    public void ShiftElements(DataLabel[] array)
    {
        for (int i = 0; i < array.Length - 1; i++)
        {
            array[i].SetText(array[i + 1].GetLabel().text);
        }

        array[array.Length - 1].GetLabel().text = "";
    }

    public void SetLabelVisible(DataLabel dl , bool visible)
    {
        dl.SetVisible(visible);
    }

    private void RegisterPlayerScrollEvent() {
        var highBtn = _scroller.Q<RepeatButton>("unity-high-button");
        var lowBtn = _scroller.Q<RepeatButton>("unity-low-button");
        var dragger = _scroller.Q<VisualElement>("unity-drag-container");

        if (highBtn == null || lowBtn == null || dragger == null)
        {
            Debug.LogError($"[ChatTab] Scrollbar controls missing in tab '{_tabName}' (high={highBtn != null}, low={lowBtn != null}, dragger={dragger != null}).");
        }
        else
        {
            highBtn.RegisterCallback<MouseUpEvent>(evt => {
                VerifyScrollValue();
            });
            lowBtn.RegisterCallback<MouseUpEvent>(evt => {
                VerifyScrollValue();
            });
            highBtn.AddManipulator(new ButtonClickSoundManipulator(highBtn));
            lowBtn.AddManipulator(new ButtonClickSoundManipulator(lowBtn));
            dragger.RegisterCallback<MouseUpEvent>(evt => {
                VerifyScrollValue();
            });
        }

        // valueChanged fires after the scroll value really changed (wheel, drag, buttons, keys),
        // unlike WheelEvent which is raised before ScrollView applies the wheel delta.
        _scroller.valueChanged += _ => VerifyScrollValue();
    }

    /// <summary>
    /// Single layout-driven scroll pipeline: whenever the viewport or the scrollable content changes size
    /// (new line, resize, page shown again after display:none), realign a short log and follow the bottom.
    /// </summary>
    private void RegisterLayoutFollowEvents()
    {
        _scrollView.contentViewport.RegisterCallback<GeometryChangedEvent>(_ => OnChatLayoutChanged());
        _scrollView.contentContainer.RegisterCallback<GeometryChangedEvent>(_ => OnChatLayoutChanged());
    }

    private void OnChatLayoutChanged()
    {
        ApplyShortLogBottomAlignment();
        if (_autoscroll)
            ScrollToBottomIfFollowing();
        else
            RestoreScrolledUpPositionIfLaidOut();
    }

    private bool IsLaidOut()
    {
        return TryGetViewportHeight(out float viewportHeight) && !float.IsNaN(viewportHeight) && viewportHeight > 0f;
    }

    private void RestoreScrolledUpPositionIfLaidOut()
    {
        if (_scrollView == null || _scroller == null)
            return;
        if (!TryGetViewportHeight(out float viewportHeight))
            return;
        float contentHeight = _scrollView.contentContainer.layout.height;
        if (float.IsNaN(viewportHeight) || viewportHeight <= 0f || float.IsNaN(contentHeight))
            return;

        float maxOffset = Mathf.Max(0f, contentHeight - viewportHeight);
        float target = Mathf.Clamp(_lastLaidOutScrollOffset, 0f, maxOffset);
        float current = _scrollView.scrollOffset.y;
        if (!float.IsNaN(current) && Mathf.Abs(current - target) < 0.01f)
            return;
        _scrollView.scrollOffset = new Vector2(_scrollView.scrollOffset.x, target);
    }

    private bool TryGetViewportHeight(out float viewportHeight)
    {
        viewportHeight = 0f;
        VisualElement viewport = _scrollView != null ? _scrollView.contentViewport : null;
        if (viewport == null)
        {
            if (!_missingViewportLogged)
            {
                Debug.LogError($"[ChatTab] contentViewport is missing in tab '{_tabName}'.");
                _missingViewportLogged = true;
            }
            return false;
        }
        viewportHeight = viewport.layout.height;
        return true;
    }

    private void ApplyShortLogBottomAlignment()
    {
        if (_content == null)
            return;
        if (!TryGetViewportHeight(out float viewportHeight))
            return;
        // A hidden page (display:none) has no layout; keep the last known viewport height.
        if (float.IsNaN(viewportHeight) || viewportHeight <= 0f)
            return;
        if (_content.style.minHeight.keyword == StyleKeyword.Undefined
            && _content.style.minHeight.value.unit == LengthUnit.Pixel
            && Mathf.Approximately(_content.style.minHeight.value.value, viewportHeight))
            return;
        _content.style.minHeight = viewportHeight;
    }

    /// <summary>
    /// Tab switch: the page may have been display:none. Scroll to the bottom now if its layout is valid;
    /// otherwise the viewport/content geometry callbacks do it once the page is laid out again.
    /// Does nothing when the player scrolled this page up.
    /// </summary>
    public void ScrollToBottomAfterLayout()
    {
        ScrollToBottomIfFollowing();
    }

    /// <summary>
    /// The only writer of the chat scroll position for bottom-following.
    /// </summary>
    void ScrollToBottomIfFollowing()
    {
        if (!_autoscroll || _scrollView == null || _scroller == null)
            return;
        if (!TryGetViewportHeight(out float viewportHeight))
            return;

        VisualElement contentContainer = _scrollView.contentContainer;
        float contentHeight = contentContainer.layout.height;
        // Layout pending or page hidden: never treat an unknown range as "bottom = 0".
        if (float.IsNaN(viewportHeight) || viewportHeight <= 0f || float.IsNaN(contentHeight))
            return;

        float bottom = Mathf.Max(0f, contentHeight - viewportHeight);
        float current = _scrollView.scrollOffset.y;
        if (!float.IsNaN(current) && Mathf.Abs(current - bottom) < 0.01f)
            return;

        _applyingFollowScroll = true;
        try
        {
            _scrollView.scrollOffset = new Vector2(_scrollView.scrollOffset.x, bottom);
        }
        finally
        {
            _applyingFollowScroll = false;
        }
    }

    public bool AutoScroll => _autoscroll;

    public ScrollView ScrollView => _scrollView;

    private void VerifyScrollValue() {
        if (_scroller == null || _applyingFollowScroll)
            return;
        // Hidden page (display:none): the ScrollView collapses to value=0/high=0, which is not a player scroll.
        if (!IsLaidOut())
            return;
        _lastLaidOutScrollOffset = _scroller.value;
        if (_scroller.highValue <= 0f || _scroller.value >= _scroller.highValue - 0.5f) {
            _autoscroll = true;
        } else {
            _autoscroll = false;
        }
    }
}
