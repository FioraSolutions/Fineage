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
        ApplyLocalizedLabels();
        L10n.LocaleChanged += ApplyLocalizedLabels;
        RegisterCallback<DetachFromPanelEvent>(_ =>
        {
            L10n.LocaleChanged -= ApplyLocalizedLabels;
            RevertAudioPreview();
        });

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
        RevertAudioPreview();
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
        OptionWndToggle.MarkEscapeClosed();
        Cancel();
    }

    bool _audioPreviewed;

    void PreviewAudio()
    {
        if (!(_store is LiveOptionWndStore))
            return;
        _audioPreviewed = true;
        ApplyAudioState(_draft);
    }

    void RevertAudioPreview()
    {
        if (!_audioPreviewed)
            return;
        _audioPreviewed = false;
        ApplyAudioState(_committed);
    }

    static void ApplyAudioState(OptionWndState state)
    {
        float sfx = GameSettings.AudioStepToVolume(state.SfxVolumeTick);
        GameSettings.Sfx = sfx;
        GameSettings.Ambient = sfx;
        GameSettings.Music = GameSettings.AudioStepToVolume(state.MusicVolumeTick);
        GameSettings.SystemVoice = GameSettings.AudioStepToVolume(state.SystemVoiceTick);
        GameSettings.TutorialVoice = GameSettings.AudioStepToVolume(state.TutorialVoiceTick);
        GameSettings.Mute = state.MuteAll;
        GameSettings.ApplyAudio();
    }

    /// <summary>
    /// Game tab Initialize restores default window positions in Interlude.
    /// It also clears legacy custom settings that the native OptionWnd no longer exposes:
    /// graphics quality, VSync, and render scale. FPS limit is controlled by RefreshRateBox.
    /// </summary>
    public static void ResetLegacyCustomSettings()
    {
        GameSettings.RenderScale = 1f;
        GameSettings.VSync = false;
        int max = UnityEngine.QualitySettings.names.Length - 1;
        if (max >= 0)
            GameSettings.GraphicsQualityLevelIndex = UnityEngine.QualitySettings.GetQualityLevel();
        GameSettings.ApplyVideoOptions();
    }

    void ApplyLocalizedLabels()
    {
        SetLabelText("TitleLabel", "ui.options.title", "Options");
        if (_videoTabBtn != null)
            _videoTabBtn.text = L10nOrFallback("ui.options.tab.video", "Video");
        if (_audioTabBtn != null)
            _audioTabBtn.text = L10nOrFallback("ui.options.tab.audio", "Audio");
        if (_gameTabBtn != null)
            _gameTabBtn.text = L10nOrFallback("ui.options.tab.game", "Game");

        SetLabelText("text0", "ui.options.resolution", "Resolution");
        SetLabelText("text1", "ui.options.refresh_rate", "Refresh Rate");
        SetLabelText("text2", "ui.options.gamma", "Gamma");
        SetLabelText("text3", "ui.options.texture_detail", "Texture");
        SetLabelText("text4", "ui.options.model_detail", "Modeling Detail");
        SetLabelText("text5", "ui.options.motion_detail", "Motion Detail");
        SetLabelText("text6", "ui.options.terrain_range", "Terrain Range");
        SetLabelText("text7", "ui.options.pawn_range", "PC/NPC Range");
        SetLabelText("text8", "ui.options.pawn_limit", "PC/NPC Limit");
        SetLabelText("text9", "ui.options.reflections", "Reflections");
        SetLabelText("text10", "ui.options.anti_aliasing", "Anti-Aliasing");
        SetLabelText("text11", "ui.options.screenshot", "Screenshot");
        SetLabelText("text12", "ui.options.shader", "Shader");
        SetLabelText("text13", "ui.options.weather_effects", "Weather Effects");
        SetLabelText("InterfaceLabel", "ui.options.interface", "Interface");
        SetLabelText("DisplayLabel", "ui.options.display", "Display");
        SetLabelText("PartyLootLabel", "ui.options.party_loot", "Party Loot");
        SetLabelText("AudioText13", "ui.options.sfx_vol", "SFX Vol.");
        SetLabelText("AudioText14", "ui.options.music_vol", "Music Vol.");
        SetLabelText("AudioText15", "ui.options.system_voice", "System Voice");
        SetLabelText("AudioText16", "ui.options.tutorial_voice", "Tutorial Voice");
        SetLabelText("LanguageLabel", "ui.options.language", "Language");

        if (_frameBox != null)
            _frameBox.label = L10nOrFallback("ui.options.lower_detail", "Lower Detail");
        if (_fullscreenBox != null)
            _fullscreenBox.label = L10nOrFallback("ui.options.fullscreen", "Fullscreen");
        if (_shadowBox != null)
            _shadowBox.label = L10nOrFallback("ui.options.shadows", "Shadows");
        if (_decoBox != null)
            _decoBox.label = L10nOrFallback("ui.options.ground_detail", "Ground Detail");
        if (_gpuAnimBox != null)
            _gpuAnimBox.label = L10nOrFallback("ui.options.gpu_animation", "GPU Animation");
        if (_triBox != null)
            _triBox.label = L10nOrFallback("ui.options.texture_filter", "Texture Filter");
        if (_muteBox != null)
            _muteBox.label = L10nOrFallback("ui.options.mute_all_sounds", "Mute all sounds.");
        if (_opacityBox != null)
            _opacityBox.label = L10nOrFallback("ui.options.transparent", "Transparent");
        if (_nameBox0 != null)
            _nameBox0.label = L10nOrFallback("ui.options.name_player", "Player");
        if (_nameBox1 != null)
            _nameBox1.label = L10nOrFallback("ui.options.name_monsters", "Monsters");
        if (_nameBox2 != null)
            _nameBox2.label = L10nOrFallback("ui.options.name_other_pcs", "Other PCs");
        if (_nameBox3 != null)
            _nameBox3.label = L10nOrFallback("ui.options.name_clan", "Clan");
        if (_nameBox4 != null)
            _nameBox4.label = L10nOrFallback("ui.options.name_party", "Party");
        if (_nameBox5 != null)
            _nameBox5.label = L10nOrFallback("ui.options.name_general", "General");
        if (_zoneNameBox != null)
            _zoneNameBox.label = L10nOrFallback("ui.options.show_region", "Show Region");
        if (_gametipBox != null)
            _gametipBox.label = L10nOrFallback("ui.options.disable_game_tips", "Disable Game Tips");
        if (_cursorBox != null)
            _cursorBox.label = L10nOrFallback("ui.options.graphic_cursor", "Graphic Cursor");
        if (_arrowBox != null)
            _arrowBox.label = L10nOrFallback("ui.options.arrow_3d", "3D Arrow");
        if (_enterChatBox != null)
            _enterChatBox.label = L10nOrFallback("ui.options.enter_chat", "Enter Chat");
        if (_oldChatBox != null)
            _oldChatBox.label = L10nOrFallback("ui.options.auto_code", "Auto Code");
        if (_keyboardBox != null)
            _keyboardBox.label = L10nOrFallback("ui.options.key_security", "Key Security");
        if (_joypadBox != null)
            _joypadBox.label = L10nOrFallback("ui.options.game_pad", "Game Pad");
        if (_cameraBox != null)
            _cameraBox.label = L10nOrFallback("ui.options.tracking", "Tracking");
        if (_duelBox != null)
            _duelBox.label = L10nOrFallback("ui.options.decline_duels", "Decline Duels");
        if (_dropItemBox != null)
            _dropItemBox.label = L10nOrFallback("ui.options.hide_dropped_items", "Hide Dropped Item(s)");
        if (_windowInitBtn != null)
            _windowInitBtn.text = L10nOrFallback("ui.options.initialize", "Initialize");

        if (_okBtn != null)
            _okBtn.text = L10nOrFallback("ui.options.ok", "OK");
        if (_cancelBtn != null)
            _cancelBtn.text = L10nOrFallback("ui.options.cancel", "Cancel");
        if (_applyBtn != null)
            _applyBtn.text = L10nOrFallback("ui.options.apply", "Apply");
    }

    void SetLabelText(string elementName, string key, string fallback)
    {
        Label label = this.Q<Label>(elementName);
        if (label != null)
            label.text = L10nOrFallback(key, fallback);
    }

    static string L10nOrFallback(string key, string fallback)
    {
        string value = L10n.Get(key);
        return string.IsNullOrEmpty(value) || value == key ? fallback : value;
    }
}
