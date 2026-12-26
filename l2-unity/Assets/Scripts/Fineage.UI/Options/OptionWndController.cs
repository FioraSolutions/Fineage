using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;

/// <summary>
/// Native UI Toolkit controller for Interlude OptionWnd (256x480, Video / Audio / Game tabs,
/// OK / Cancel / Apply footer, transactional Apply/Cancel state model, overlay-safe dropdowns).
/// PR 1 builds layout, tabs, controls, and transactional state; PR 2 wires live GameSettings.
/// </summary>
public sealed partial class OptionWndController : VisualElement
{
    readonly IOptionWndStore _store;
    readonly List<OptionWndComboBox> _comboBoxes = new List<OptionWndComboBox>();

    OptionWndState _committed;
    OptionWndState _draft;
    OptionWndTab _activeTab = OptionWndTab.Video;

    VisualElement _windowRoot;
    VisualElement _titleBar;
    VisualElement _tabContentHost;
    Button _closeBtn;
    Button _videoTabBtn;
    Button _audioTabBtn;
    Button _gameTabBtn;
    VisualElement _videoPage;
    VisualElement _audioPage;
    VisualElement _gamePage;
    Button _okBtn;
    Button _cancelBtn;
    Button _applyBtn;
    Button _windowInitBtn;

    // Video controls
    OptionWndComboBox _resBox;
    OptionWndComboBox _refreshRateBox;
    OptionWndComboBox _gammaBox;
    OptionWndComboBox _textureBox;
    OptionWndComboBox _modelBox;
    OptionWndComboBox _animBox;
    OptionWndComboBox _terrainBox;
    OptionWndComboBox _charBox;
    OptionWndComboBox _pawnBox;
    Toggle _frameBox;
    Toggle _fullscreenBox;
    OptionWndComboBox _reflectBox;
    OptionWndComboBox _aaBox;
    Toggle _shadowBox;
    Toggle _decoBox;
    Toggle _gpuAnimBox;
    Toggle _triBox;
    OptionWndComboBox _captureBox;
    OptionWndComboBox _hdrBox;
    OptionWndComboBox _weatherBox;

    // Audio controls
    OptionWndTickSlider _sfxSlider;
    OptionWndTickSlider _musicSlider;
    OptionWndTickSlider _systemVoiceSlider;
    OptionWndTickSlider _tutorialVoiceSlider;
    Toggle _muteBox;

    // Game controls
    Toggle _opacityBox;
    OptionWndComboBox _languageBox;
    Toggle _nameBox0;
    Toggle _nameBox1;
    Toggle _nameBox2;
    Toggle _nameBox3;
    Toggle _nameBox4;
    Toggle _nameBox5;
    Toggle _zoneNameBox;
    Toggle _gametipBox;
    Toggle _cursorBox;
    Toggle _arrowBox;
    Toggle _enterChatBox;
    Toggle _oldChatBox;
    Toggle _keyboardBox;
    Toggle _joypadBox;
    Toggle _cameraBox;
    Toggle _duelBox;
    Toggle _dropItemBox;
    OptionWndComboBox _lootingBox;

    public event Action<OptionWndState> Applied;
    public event Action<OptionWndState> Reverted;
    public event Action Closed;
    public event Action InitializeWindowsRequested;

    public OptionWndTab ActiveTab => _activeTab;
    public OptionWndState CommittedState => _committed.Clone();
    public OptionWndState DraftState => _draft.Clone();
    public VisualElement WindowRoot => _windowRoot;
    public VisualElement OverlayHost { get; set; }
    public bool IsInitialized { get; private set; }
    public IReadOnlyList<OptionWndComboBox> ComboBoxes => _comboBoxes;

    public OptionWndController(IOptionWndStore store)
    {
        if (store == null)
            throw new ArgumentNullException(nameof(store));
        _store = store;
        name = "OptionWndHost";
        pickingMode = PickingMode.Ignore;
        AddToClassList("optionwnd-host");

        VisualTreeAsset uxml = Resources.Load<VisualTreeAsset>(OptionWndAssets.UxmlResourcePath);
        if (uxml == null)
        {
            Debug.LogError("[OptionWnd] Missing required UXML at Resources/" + OptionWndAssets.UxmlResourcePath + ".uxml");
            return;
        }

        StyleSheet uss = Resources.Load<StyleSheet>(OptionWndAssets.UssResourcePath);
        if (uss == null)
        {
            Debug.LogError("[OptionWnd] Missing required USS at Resources/" + OptionWndAssets.UssResourcePath + ".uss");
            return;
        }

        styleSheets.Add(uss);
        uxml.CloneTree(this);

        ValidateRequiredTextures();
        if (!BindElements())
            return;

        _committed = _store.Load();
        _draft = _committed.Clone();

        PopulateDefaultChoices();
        WireControlEvents();
        SyncUiFromDraft();
        SelectTab(OptionWndTab.Video);
        WireHeaderDrag();

        IsInitialized = true;
        focusable = true;
        RegisterCallback<KeyDownEvent>(OnOptionWndKeyDown);
    }

    public void SelectTab(OptionWndTab tab)
    {
        CloseAllPopups();
        _activeTab = tab;
        SetTabState(_videoTabBtn, _videoPage, tab == OptionWndTab.Video);
        SetTabState(_audioTabBtn, _audioPage, tab == OptionWndTab.Audio);
        SetTabState(_gameTabBtn, _gamePage, tab == OptionWndTab.Game);
    }

    public void Apply()
    {
        CloseAllPopups();
        _store.Save(_draft);
        _committed = _draft.Clone();
        Applied?.Invoke(_committed.Clone());
    }

    public void Ok()
    {
        Apply();
        Close();
    }

    public void Cancel()
    {
        CloseAllPopups();
        _draft = _committed.Clone();
        SyncUiFromDraft();
        Reverted?.Invoke(_committed.Clone());
        Close();
    }

    public void ResetToDefaults()
    {
        CloseAllPopups();
        _draft = OptionWndState.CreateDefault();
        SyncUiFromDraft();
    }

    public void CloseAllPopups()
    {
        for (int i = 0; i < _comboBoxes.Count; i++)
            _comboBoxes[i].ClosePopup();
    }

    public OptionWndComboBox GetComboBox(string controlName)
    {
        for (int i = 0; i < _comboBoxes.Count; i++)
        {
            if (_comboBoxes[i].name == controlName)
                return _comboBoxes[i];
        }
        return null;
    }

    void Close()
    {
        CloseAllPopups();
        RemoveFromHierarchy();
        Closed?.Invoke();
    }

    VisualElement ResolveOverlayRoot()
    {
        if (panel != null && panel.visualTree != null)
            return panel.visualTree;
        if (OverlayHost != null)
            return OverlayHost;
        return parent ?? this;
    }

    void CloseOtherPopups(OptionWndComboBox opening)
    {
        for (int i = 0; i < _comboBoxes.Count; i++)
        {
            if (_comboBoxes[i] != opening)
                _comboBoxes[i].ClosePopup();
        }
    }

    static void SetTabState(Button tabBtn, VisualElement page, bool active)
    {
        tabBtn.EnableInClassList("optionwnd-tab-btn--active", active);
        page.style.display = active ? DisplayStyle.Flex : DisplayStyle.None;
    }

    static void ValidateRequiredTextures()
    {
        foreach (string path in OptionWndAssets.RequiredTexturePaths)
        {
            if (Resources.Load<Texture2D>(path) == null)
                Debug.LogError("[OptionWnd] Missing required Interlude UI texture at Resources/" + path + ".png");
        }
    }

    T Require<T>(string elementName, ref bool ok) where T : VisualElement
    {
        T el = this.Q<T>(elementName);
        if (el == null)
        {
            Debug.LogError("[OptionWnd] Missing required UI element '" + elementName + "' (" + typeof(T).Name + ") in OptionWnd.uxml");
            ok = false;
        }
        return el;
    }

    OptionWndComboBox MountCombo(string slotName, ref bool ok)
    {
        VisualElement slot = Require<VisualElement>(slotName, ref ok);
        if (slot == null)
            return null;
        OptionWndComboBox combo = new OptionWndComboBox(slotName, ResolveOverlayRoot, CloseOtherPopups);
        slot.name = slotName + "_Slot";
        slot.Add(combo);
        _comboBoxes.Add(combo);
        return combo;
    }

    OptionWndTickSlider MountSlider(string slotName, ref bool ok)
    {
        VisualElement slot = Require<VisualElement>(slotName, ref ok);
        if (slot == null)
            return null;
        OptionWndTickSlider slider = new OptionWndTickSlider(slotName);
        slot.name = slotName + "_Slot";
        slot.Add(slider);
        return slider;
    }

    void WireHeaderDrag()
    {
        bool dragging = false;
        Vector2 startPointer = Vector2.zero;
        Vector2 startPos = Vector2.zero;

        _titleBar.RegisterCallback<PointerDownEvent>(evt =>
        {
            if (evt.button != 0 || evt.target == _closeBtn)
                return;
            dragging = true;
            startPointer = evt.position;
            Rect r = _windowRoot.layout;
            _windowRoot.style.marginLeft = 0;
            _windowRoot.style.marginTop = 0;
            _windowRoot.style.left = r.x;
            _windowRoot.style.top = r.y;
            startPos = new Vector2(r.x, r.y);
            _titleBar.CapturePointer(evt.pointerId);
            CloseAllPopups();
            evt.StopPropagation();
        });

        _titleBar.RegisterCallback<PointerMoveEvent>(evt =>
        {
            if (!dragging)
                return;
            Vector2 delta = (Vector2)evt.position - startPointer;
            float x = startPos.x + delta.x;
            float y = startPos.y + delta.y;
            ClampWindowPosition(ref x, ref y);
            _windowRoot.style.left = x;
            _windowRoot.style.top = y;
        });

        _titleBar.RegisterCallback<PointerUpEvent>(evt =>
        {
            if (!dragging)
                return;
            dragging = false;
            if (_titleBar.HasPointerCapture(evt.pointerId))
                _titleBar.ReleasePointer(evt.pointerId);
        });

        _titleBar.RegisterCallback<PointerCaptureOutEvent>(_ =>
        {
            dragging = false;
        });
    }

    void ClampWindowPosition(ref float x, ref float y)
    {
        VisualElement bounds = _windowRoot.parent;
        if (bounds == null || bounds.layout.width < 2f || float.IsNaN(bounds.layout.width))
            bounds = panel != null ? panel.visualTree : bounds;
        if (bounds == null)
            return;

        float bw = bounds.layout.width;
        float bh = bounds.layout.height;
        float ww = _windowRoot.layout.width > 1f ? _windowRoot.layout.width : 256f;
        float wh = _windowRoot.layout.height > 1f ? _windowRoot.layout.height : 480f;
        if (!float.IsNaN(bw) && bw > 1f)
            x = Mathf.Clamp(x, 0f, Mathf.Max(0f, bw - ww));
        if (!float.IsNaN(bh) && bh > 1f)
            y = Mathf.Clamp(y, 0f, Mathf.Max(0f, bh - wh));
    }

    void OnOptionWndKeyDown(KeyDownEvent evt)
    {
        if (evt.keyCode != KeyCode.Escape)
            return;
        evt.StopPropagation();
        Cancel();
    }
}
