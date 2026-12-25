using Newtonsoft.Json.Linq;
using System;
using System.Collections.Generic;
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
    private VisualElement _chatWindowEle;
    private static int _defaultlabelCount = 161;
    public string TabName { get { return _tabName; } }

    //public Label Content { get { return _content; } }


    private DataLabel[] _labelArray = new DataLabel[_defaultlabelCount];
    public VisualElement TabContainer { get { return _tabContainer; } }
    public VisualElement TabHeader { get { return _tabHeader; } }
    public Scroller Scroller { get { return _scroller; } }
    private VisualTreeAsset _messageLabelTemplate;
    private EventCallback<GeometryChangedEvent> _pendingBottomScroll;

    public void SetMessageTemplate(VisualTreeAsset messageLabelTemplate)
    {
        _messageLabelTemplate = messageLabelTemplate;
    }

    public void Initialize(VisualElement chatWindowEle, VisualElement tabContainer, VisualElement tabHeader) {
        _chatWindowEle = chatWindowEle;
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
        // Interlude draws the lines against the tab row, not the top of the frame.
        _scrollView.contentContainer.style.flexGrow = 1f;
        _scrollView.contentContainer.style.justifyContent = Justify.FlexEnd;
       // _content.text = "";

        tabHeader.AddManipulator(new ButtonClickSoundManipulator(tabHeader));

        tabHeader.RegisterCallback<MouseDownEvent>(evt => {
            if(MessagePacketServices.Chat.SwitchTab(this)) {
                AudioPacketServices.Audio.PlayUISound("window_open");
            }
        }, TrickleDown.TrickleDown);
      
        //RegisterAutoScrollEvent();
        RegisterPlayerScrollEvent();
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
        if (_autoscroll && _scroller != null)
            MessagePacketServices.Chat.ScrollDown(_scroller);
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
    //private void RegisterAutoScrollEvent() {
       // _content.RegisterValueChangedCallback(evt => {
         //   if(_autoscroll) {
          //      MessagePacketServices.Chat.ScrollDown(_scroller);
          //  }
        //});    
   // }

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
            dragger.RegisterCallback<WheelEvent>(evt => {
                VerifyScrollValue();
            });
        }

        _scroller.valueChanged += _ => VerifyScrollValue();
        _scrollView.RegisterCallback<WheelEvent>(_ => VerifyScrollValue());

        _chatWindowEle.RegisterCallback<GeometryChangedEvent>(evt => {
            if(_autoscroll) {
                MessagePacketServices.Chat.ScrollDown(_scroller);
            }
        });
    }

    /// <summary>
    /// Tab switch: a page that was display:none has no fresh scroll range yet, so scroll to the bottom only
    /// after the ScrollView content is laid out again. Does nothing when the player scrolled this page up.
    /// </summary>
    public void ScrollToBottomAfterLayout()
    {
        if (!_autoscroll || _scrollView == null || _scroller == null)
            return;

        VisualElement content = _scrollView.contentContainer;
        if (content == null)
        {
            Debug.LogError($"[ChatTab] contentContainer is missing in tab '{_tabName}'.");
            return;
        }

        if (_pendingBottomScroll != null)
            content.UnregisterCallback(_pendingBottomScroll);

        EventCallback<GeometryChangedEvent> onGeometry = null;
        onGeometry = _ =>
        {
            content.UnregisterCallback(onGeometry);
            if (_pendingBottomScroll == onGeometry)
                _pendingBottomScroll = null;
            ScrollToBottomIfFollowing();
        };
        _pendingBottomScroll = onGeometry;
        content.RegisterCallback(onGeometry);

        // Fallback when the content geometry does not change (same size as before hiding).
        // The geometry listener stays registered until it runs, so a fallback that fires before the
        // range is recalculated cannot cancel the later correction.
        _scrollView.schedule.Execute(ScrollToBottomIfFollowing).ExecuteLater(1);
    }

    void ScrollToBottomIfFollowing()
    {
        if (_autoscroll && _scroller != null)
            _scroller.value = _scroller.highValue > 0f ? _scroller.highValue : 0f;
    }

    public bool AutoScroll => _autoscroll;

    public ScrollView ScrollView => _scrollView;

    private void VerifyScrollValue() {
        if (_scroller == null)
            return;
        if (_scroller.highValue <= 0f || _scroller.value >= _scroller.highValue - 0.5f) {
            _autoscroll = true;
        } else {
            _autoscroll = false;
        }
    }
}
