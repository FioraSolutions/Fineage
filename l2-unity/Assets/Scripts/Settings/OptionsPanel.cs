using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;

/// <summary>
/// Interlude-styled Options window (Video / Audio / Game tabs with OK / Cancel / Apply).
/// Loaded from OptionsWindow.uxml + OptionsWindow.uss using original Interlude UI textures (#2270).
/// </summary>
public class OptionsPanel : VisualElement
{
    enum OptionsTab
    {
        Video,
        Audio,
        Game,
    }

    const string ActiveTabClass = "options-tab-btn--active";

    readonly List<Vector2Int> _resolutionChoices = new List<Vector2Int>();
    readonly List<string> _qualityNames = new List<string>();
    readonly List<string> _localeChoices = new List<string>();

    OptionsSnapshot _committed;
    OptionsSnapshot _draft;
    string _committedLanguage;
    string _draftLanguage;

    VisualElement _windowRoot;
    VisualElement _header;
    Button _closeBtn;

    Button _videoTabBtn;
    Button _audioTabBtn;
    Button _gameTabBtn;
    VisualElement _videoPage;
    VisualElement _audioPage;
    VisualElement _gamePage;

    // Video controls
    DropdownField _resolutionDropdown;
    DropdownField _qualityPresetDropdown;
    DropdownField _textureDetailDropdown;
    DropdownField _modelDetailDropdown;
    DropdownField _fpsLimitDropdown;
    Toggle _fullscreenToggle;
    Toggle _vsyncToggle;

    DropdownField _terrainRangeDropdown;
    DropdownField _pawnRangeDropdown;
    DropdownField _pawnLimitDropdown;
    Toggle _lowerDetailToggle;

    DropdownField _antiAliasingDropdown;
    DropdownField _renderScaleDropdown;
    Toggle _shadowsToggle;
    Toggle _textureFilterToggle;
    Toggle _perfOverlayToggle;

    // Audio controls (4 Interlude 6-step dropdowns + Mute)
    DropdownField _sfxVolumeDropdown;
    DropdownField _musicVolumeDropdown;
    DropdownField _systemVoiceDropdown;
    DropdownField _tutorialVoiceDropdown;
    Toggle _muteToggle;

    // Game controls
    DropdownField _languageDropdown;

    // Footer buttons
    Button _okBtn;
    Button _cancelBtn;
    Button _applyBtn;

    // Drag state
    bool _dragging;
    Vector2 _dragStartPointer;
    Vector2 _dragStartOffset;

    public OptionsPanel()
    {
        name = "OptionsPanelHost";
        style.position = Position.Absolute;
        style.left = 0;
        style.top = 0;
        style.right = 0;
        style.bottom = 0;
        pickingMode = PickingMode.Ignore;

        ValidateInterludeTextures();

        VisualTreeAsset uxml = Resources.Load<VisualTreeAsset>(OptionsInterludeAssets.UxmlResourcePath);
        if (uxml == null)
        {
            Debug.LogError("[OptionsPanel] Missing required UXML at Resources/" + OptionsInterludeAssets.UxmlResourcePath + ".uxml");
            return;
        }

        uxml.CloneTree(this);

        StyleSheet uss = Resources.Load<StyleSheet>(OptionsInterludeAssets.UssResourcePath);
        if (uss == null)
            Debug.LogError("[OptionsPanel] Missing required USS at Resources/" + OptionsInterludeAssets.UssResourcePath + ".uss");
        else if (!styleSheets.Contains(uss))
            styleSheets.Add(uss);

        if (!BindControls())
            return;

        _committed = OptionsSnapshot.CaptureCurrent();
        _draft = _committed.Clone();
        _committedLanguage = PlayerLanguage.Tag;
        _draftLanguage = _committedLanguage;

        PopulateChoices();
        SyncUiFromDraft();
        WireEvents();
        ApplyLocalizedLabels();
        SelectTab(OptionsTab.Video);

        L10n.LocaleChanged += ApplyLocalizedLabels;
        RegisterCallback<DetachFromPanelEvent>(_ => L10n.LocaleChanged -= ApplyLocalizedLabels);
    }

    static void ValidateInterludeTextures()
    {
        foreach (string path in OptionsInterludeAssets.RequiredTexturePaths)
        {
            Texture2D tex = L2UiResources.LoadTexture(path);
            if (tex == null)
                Debug.LogError("[OptionsPanel] Missing required Interlude UI texture at Resources/" + path + ".png");
        }
    }

    bool BindControls()
    {
        bool ok = true;

        _windowRoot = Require<VisualElement>("OptionsWindow", ref ok);
        _header = Require<VisualElement>("Header", ref ok);
        _closeBtn = Require<Button>("CloseButton", ref ok);

        _videoTabBtn = Require<Button>("VideoTabButton", ref ok);
        _audioTabBtn = Require<Button>("AudioTabButton", ref ok);
        _gameTabBtn = Require<Button>("GameTabButton", ref ok);
        _videoPage = Require<VisualElement>("VideoTabPage", ref ok);
        _audioPage = Require<VisualElement>("AudioTabPage", ref ok);
        _gamePage = Require<VisualElement>("GameTabPage", ref ok);

        _resolutionDropdown = Require<DropdownField>("ResolutionDropdown", ref ok);
        _qualityPresetDropdown = Require<DropdownField>("QualityPresetDropdown", ref ok);
        _textureDetailDropdown = Require<DropdownField>("TextureDetailDropdown", ref ok);
        _modelDetailDropdown = Require<DropdownField>("ModelDetailDropdown", ref ok);
        _fpsLimitDropdown = Require<DropdownField>("FpsLimitDropdown", ref ok);
        _fullscreenToggle = Require<Toggle>("FullscreenToggle", ref ok);
        _vsyncToggle = Require<Toggle>("VSyncToggle", ref ok);

        _terrainRangeDropdown = Require<DropdownField>("TerrainRangeDropdown", ref ok);
        _pawnRangeDropdown = Require<DropdownField>("PawnRangeDropdown", ref ok);
        _pawnLimitDropdown = Require<DropdownField>("PawnLimitDropdown", ref ok);
        _lowerDetailToggle = Require<Toggle>("LowerDetailToggle", ref ok);

        _antiAliasingDropdown = Require<DropdownField>("AntiAliasingDropdown", ref ok);
        _renderScaleDropdown = Require<DropdownField>("RenderScaleDropdown", ref ok);
        _shadowsToggle = Require<Toggle>("ShadowsToggle", ref ok);
        _textureFilterToggle = Require<Toggle>("TextureFilterToggle", ref ok);
        _perfOverlayToggle = Require<Toggle>("PerfOverlayToggle", ref ok);

        _sfxVolumeDropdown = Require<DropdownField>("SfxVolumeDropdown", ref ok);
        _musicVolumeDropdown = Require<DropdownField>("MusicVolumeDropdown", ref ok);
        _systemVoiceDropdown = Require<DropdownField>("SystemVoiceVolumeDropdown", ref ok);
        _tutorialVoiceDropdown = Require<DropdownField>("TutorialVoiceVolumeDropdown", ref ok);
        _muteToggle = Require<Toggle>("MuteAudioToggle", ref ok);

        _languageDropdown = Require<DropdownField>("LanguageDropdown", ref ok);

        _okBtn = Require<Button>("OkButton", ref ok);
        _cancelBtn = Require<Button>("CancelButton", ref ok);
        _applyBtn = Require<Button>("ApplyButton", ref ok);

        return ok;
    }

    T Require<T>(string elementName, ref bool ok) where T : VisualElement
    {
        T element = this.Q<T>(elementName);
        if (element == null)
        {
            Debug.LogError("[OptionsPanel] Missing required UI element '" + elementName + "' (" + typeof(T).Name + ") in " + OptionsInterludeAssets.UxmlResourcePath + ".uxml");
            ok = false;
        }
        return element;
    }

    void PopulateChoices()
    {
        _resolutionChoices.Clear();
        var resLabels = new List<string>();
        bool hasCurrent = false;
        for (int i = 0; i < GameSettings.Resolutions.Length; i++)
        {
            Vector2Int r = GameSettings.Resolutions[i];
            _resolutionChoices.Add(r);
            resLabels.Add(r.x + "x" + r.y);
            if (r.x == _draft.ResolutionWidth && r.y == _draft.ResolutionHeight)
                hasCurrent = true;
        }
        if (!hasCurrent && _draft.ResolutionWidth > 0 && _draft.ResolutionHeight > 0)
        {
            var current = new Vector2Int(_draft.ResolutionWidth, _draft.ResolutionHeight);
            _resolutionChoices.Add(current);
            resLabels.Add(current.x + "x" + current.y);
        }
        _resolutionDropdown.choices = resLabels;

        _qualityNames.Clear();
        _qualityNames.AddRange(QualitySettings.names);
        _qualityPresetDropdown.choices = new List<string>(_qualityNames);

        _textureDetailDropdown.choices = new List<string>(GameSettings.DetailLevelLabels);
        _modelDetailDropdown.choices = new List<string>(GameSettings.DetailLevelLabels);
        _fpsLimitDropdown.choices = new List<string>(GameSettings.FpsLimitLabels);

        _terrainRangeDropdown.choices = new List<string>(InterludeVisibilityOptions.RangePresetLabels);
        _pawnRangeDropdown.choices = new List<string>(InterludeVisibilityOptions.RangePresetLabels);

        var pawnLimitLabels = new List<string>();
        for (int i = 0; i < InterludeVisibilityOptions.RenderCharacterCountPresets.Length; i++)
            pawnLimitLabels.Add(InterludeVisibilityOptions.RenderCharacterCountPresets[i].ToString());
        _pawnLimitDropdown.choices = pawnLimitLabels;

        _antiAliasingDropdown.choices = new List<string>(GameSettings.AntiAliasingLabels);
        _renderScaleDropdown.choices = new List<string>(GameSettings.RenderScaleLabels);

        var audioSteps = new List<string>(GameSettings.AudioStepLabels);
        _sfxVolumeDropdown.choices = new List<string>(audioSteps);
        _musicVolumeDropdown.choices = new List<string>(audioSteps);
        _systemVoiceDropdown.choices = new List<string>(audioSteps);
        _tutorialVoiceDropdown.choices = new List<string>(audioSteps);

        _localeChoices.Clear();
        _localeChoices.AddRange(PlayerLanguage.AvailableTags);
        _languageDropdown.choices = new List<string>(_localeChoices);
    }

    void SyncUiFromDraft()
    {
        int resIdx = 0;
        for (int i = 0; i < _resolutionChoices.Count; i++)
        {
            if (_resolutionChoices[i].x == _draft.ResolutionWidth && _resolutionChoices[i].y == _draft.ResolutionHeight)
            {
                resIdx = i;
                break;
            }
        }
        SetDropdownIndex(_resolutionDropdown, resIdx);
        SetDropdownIndex(_qualityPresetDropdown, _draft.GraphicsQualityLevelIndex);
        SetDropdownIndex(_textureDetailDropdown, _draft.TextureDetail);
        SetDropdownIndex(_modelDetailDropdown, _draft.ModelDetail);
        SetDropdownIndex(_fpsLimitDropdown, FindClosestIntIndex(GameSettings.FpsLimitValues, _draft.FpsLimit));
        _fullscreenToggle.SetValueWithoutNotify(_draft.Fullscreen);
        _vsyncToggle.SetValueWithoutNotify(_draft.VSync);

        SetDropdownIndex(_terrainRangeDropdown, _draft.TerrainRangePresetIndex);
        SetDropdownIndex(_pawnRangeDropdown, _draft.PawnRangePresetIndex);
        SetDropdownIndex(_pawnLimitDropdown, FindClosestIntIndex(InterludeVisibilityOptions.RenderCharacterCountPresets, _draft.RenderCharacterCount));
        _lowerDetailToggle.SetValueWithoutNotify(_draft.LowerDetail);

        SetDropdownIndex(_antiAliasingDropdown, FindClosestIntIndex(GameSettings.AntiAliasingValues, _draft.AntiAliasing));
        SetDropdownIndex(_renderScaleDropdown, FindClosestFloatIndex(GameSettings.RenderScaleValues, _draft.RenderScale));
        _shadowsToggle.SetValueWithoutNotify(_draft.ShadowsEnabled);
        _textureFilterToggle.SetValueWithoutNotify(_draft.TextureFilterEnabled);
        _perfOverlayToggle.SetValueWithoutNotify(_draft.ShowPerfOverlay);

        SetDropdownIndex(_sfxVolumeDropdown, _draft.SfxStep);
        SetDropdownIndex(_musicVolumeDropdown, _draft.MusicStep);
        SetDropdownIndex(_systemVoiceDropdown, _draft.SystemVoiceStep);
        SetDropdownIndex(_tutorialVoiceDropdown, _draft.TutorialVoiceStep);
        _muteToggle.SetValueWithoutNotify(_draft.Mute);

        int langIdx = Mathf.Max(0, _localeChoices.IndexOf(_draftLanguage));
        SetDropdownIndex(_languageDropdown, langIdx);
    }

    void WireEvents()
    {
        _videoTabBtn.clicked += () => SelectTab(OptionsTab.Video);
        _audioTabBtn.clicked += () => SelectTab(OptionsTab.Audio);
        _gameTabBtn.clicked += () => SelectTab(OptionsTab.Game);

        _resolutionDropdown.RegisterValueChangedCallback(_ =>
        {
            int idx = Mathf.Clamp(_resolutionDropdown.index, 0, _resolutionChoices.Count - 1);
            if (_resolutionChoices.Count > 0)
            {
                _draft.ResolutionWidth = _resolutionChoices[idx].x;
                _draft.ResolutionHeight = _resolutionChoices[idx].y;
            }
        });
        _qualityPresetDropdown.RegisterValueChangedCallback(_ =>
        {
            if (_qualityPresetDropdown.index >= 0)
                _draft.GraphicsQualityLevelIndex = _qualityPresetDropdown.index;
        });
        _textureDetailDropdown.RegisterValueChangedCallback(_ =>
        {
            if (_textureDetailDropdown.index >= 0)
                _draft.TextureDetail = _textureDetailDropdown.index;
        });
        _modelDetailDropdown.RegisterValueChangedCallback(_ =>
        {
            if (_modelDetailDropdown.index >= 0)
                _draft.ModelDetail = _modelDetailDropdown.index;
        });
        _fpsLimitDropdown.RegisterValueChangedCallback(_ =>
        {
            int idx = Mathf.Clamp(_fpsLimitDropdown.index, 0, GameSettings.FpsLimitValues.Length - 1);
            _draft.FpsLimit = GameSettings.FpsLimitValues[idx];
        });
        _fullscreenToggle.RegisterValueChangedCallback(e => _draft.Fullscreen = e.newValue);
        _vsyncToggle.RegisterValueChangedCallback(e => _draft.VSync = e.newValue);

        _terrainRangeDropdown.RegisterValueChangedCallback(_ =>
        {
            if (_terrainRangeDropdown.index >= 0)
                _draft.TerrainRangePresetIndex = _terrainRangeDropdown.index;
        });
        _pawnRangeDropdown.RegisterValueChangedCallback(_ =>
        {
            if (_pawnRangeDropdown.index >= 0)
                _draft.PawnRangePresetIndex = _pawnRangeDropdown.index;
        });
        _pawnLimitDropdown.RegisterValueChangedCallback(_ =>
        {
            int idx = Mathf.Clamp(_pawnLimitDropdown.index, 0, InterludeVisibilityOptions.RenderCharacterCountPresets.Length - 1);
            _draft.RenderCharacterCount = InterludeVisibilityOptions.RenderCharacterCountPresets[idx];
        });
        _lowerDetailToggle.RegisterValueChangedCallback(e => _draft.LowerDetail = e.newValue);

        _antiAliasingDropdown.RegisterValueChangedCallback(_ =>
        {
            int idx = Mathf.Clamp(_antiAliasingDropdown.index, 0, GameSettings.AntiAliasingValues.Length - 1);
            _draft.AntiAliasing = GameSettings.AntiAliasingValues[idx];
        });
        _renderScaleDropdown.RegisterValueChangedCallback(_ =>
        {
            int idx = Mathf.Clamp(_renderScaleDropdown.index, 0, GameSettings.RenderScaleValues.Length - 1);
            _draft.RenderScale = GameSettings.RenderScaleValues[idx];
        });
        _shadowsToggle.RegisterValueChangedCallback(e => _draft.ShadowsEnabled = e.newValue);
        _textureFilterToggle.RegisterValueChangedCallback(e => _draft.TextureFilterEnabled = e.newValue);
        _perfOverlayToggle.RegisterValueChangedCallback(e => _draft.ShowPerfOverlay = e.newValue);

        // Audio dropdowns preview live immediately (Interlude OptionWnd.uc behavior) and roll back on Cancel
        _sfxVolumeDropdown.RegisterValueChangedCallback(_ =>
        {
            if (_sfxVolumeDropdown.index >= 0)
            {
                _draft.SfxStep = _sfxVolumeDropdown.index;
                _draft.ApplyAudioToSettings();
            }
        });
        _musicVolumeDropdown.RegisterValueChangedCallback(_ =>
        {
            if (_musicVolumeDropdown.index >= 0)
            {
                _draft.MusicStep = _musicVolumeDropdown.index;
                _draft.ApplyAudioToSettings();
            }
        });
        _systemVoiceDropdown.RegisterValueChangedCallback(_ =>
        {
            if (_systemVoiceDropdown.index >= 0)
            {
                _draft.SystemVoiceStep = _systemVoiceDropdown.index;
                _draft.ApplyAudioToSettings();
            }
        });
        _tutorialVoiceDropdown.RegisterValueChangedCallback(_ =>
        {
            if (_tutorialVoiceDropdown.index >= 0)
            {
                _draft.TutorialVoiceStep = _tutorialVoiceDropdown.index;
                _draft.ApplyAudioToSettings();
            }
        });
        _muteToggle.RegisterValueChangedCallback(e =>
        {
            _draft.Mute = e.newValue;
            _draft.ApplyAudioToSettings();
        });

        _languageDropdown.RegisterValueChangedCallback(e =>
        {
            if (!string.IsNullOrEmpty(e.newValue))
                _draftLanguage = e.newValue;
        });

        _applyBtn.clicked += ApplyDraft;
        _okBtn.clicked += () =>
        {
            ApplyDraft();
            CloseWindow();
        };
        _cancelBtn.clicked += CancelAndClose;
        _closeBtn.clicked += CancelAndClose;

        WireHeaderDrag();
    }

    void ApplyDraft()
    {
        bool resolutionChanged = _draft.ResolutionWidth != _committed.ResolutionWidth
            || _draft.ResolutionHeight != _committed.ResolutionHeight
            || _draft.Fullscreen != _committed.Fullscreen;

        _draft.ApplyAllToSettings(applyScreenResolution: resolutionChanged);
        if (!string.IsNullOrEmpty(_draftLanguage) && _draftLanguage != _committedLanguage)
        {
            PlayerLanguage.SetTag(_draftLanguage);
            _committedLanguage = _draftLanguage;
        }

        _committed = _draft.Clone();
    }

    void CancelAndClose()
    {
        _committed.ApplyAudioToSettings();
        _draft = _committed.Clone();
        _draftLanguage = _committedLanguage;
        CloseWindow();
    }

    void CloseWindow()
    {
        RemoveFromHierarchy();
    }

    void SelectTab(OptionsTab tab)
    {
        SetTabState(_videoTabBtn, _videoPage, tab == OptionsTab.Video);
        SetTabState(_audioTabBtn, _audioPage, tab == OptionsTab.Audio);
        SetTabState(_gameTabBtn, _gamePage, tab == OptionsTab.Game);
    }

    static void SetTabState(Button tabBtn, VisualElement page, bool active)
    {
        if (active)
            tabBtn.AddToClassList(ActiveTabClass);
        else
            tabBtn.RemoveFromClassList(ActiveTabClass);
        page.style.display = active ? DisplayStyle.Flex : DisplayStyle.None;
    }

    void ApplyLocalizedLabels()
    {
        SetLabelText("TitleLabel", "ui.options.title", "Options");
        _videoTabBtn.text = L10nOrFallback("ui.options.tab.video", "Video");
        _audioTabBtn.text = L10nOrFallback("ui.options.tab.audio", "Audio");
        _gameTabBtn.text = L10nOrFallback("ui.options.tab.game", "Game");

        SetLabelText("VideoDisplayGroupTitle", "ui.options.video.group_display", "Display & Detail");
        SetLabelText("VideoVisibilityGroupTitle", "ui.options.video.group_visibility", "Visibility Range");
        SetLabelText("VideoEffectsGroupTitle", "ui.options.video.group_effects", "Effects & Performance");
        SetLabelText("AudioVolumeGroupTitle", "ui.options.audio.group_volume", "Sound Volume");
        SetLabelText("GameGeneralGroupTitle", "ui.options.game.group_general", "General");

        _resolutionDropdown.label = L10nOrFallback("ui.options.resolution", "Resolution");
        _qualityPresetDropdown.label = L10nOrFallback("ui.options.graphics_quality", "Quality");
        _textureDetailDropdown.label = L10nOrFallback("ui.options.texture_detail", "Texture");
        _modelDetailDropdown.label = L10nOrFallback("ui.options.model_detail", "Model Detail");
        _fpsLimitDropdown.label = L10nOrFallback("ui.options.fps_limit", "FPS Limit");
        _fullscreenToggle.label = L10nOrFallback("ui.options.fullscreen", "Fullscreen");
        _vsyncToggle.label = L10nOrFallback("ui.options.vsync", "VSync");

        _terrainRangeDropdown.label = L10nOrFallback("ui.options.terrain_range", "Terrain Range");
        _pawnRangeDropdown.label = L10nOrFallback("ui.options.pawn_range", "PC/NPC Range");
        _pawnLimitDropdown.label = L10nOrFallback("ui.options.pawn_limit", "PC/NPC Limit");
        _lowerDetailToggle.label = L10nOrFallback("ui.options.lower_detail", "Lower Detail");

        _antiAliasingDropdown.label = L10nOrFallback("ui.options.anti_aliasing", "Anti-Aliasing");
        _renderScaleDropdown.label = L10nOrFallback("ui.options.render_scale", "Render Scale");
        _shadowsToggle.label = L10nOrFallback("ui.options.shadows", "Shadows");
        _textureFilterToggle.label = L10nOrFallback("ui.options.texture_filter", "Texture Filter");
        _perfOverlayToggle.label = L10nOrFallback("ui.options.perf_overlay", "Perf Overlay (F11)");

        _sfxVolumeDropdown.label = L10nOrFallback("ui.options.sfx_vol", "SFX Vol.");
        _musicVolumeDropdown.label = L10nOrFallback("ui.options.music_vol", "Music Vol.");
        _systemVoiceDropdown.label = L10nOrFallback("ui.options.system_voice", "System Voice");
        _tutorialVoiceDropdown.label = L10nOrFallback("ui.options.tutorial_voice", "Tutorial Voice");
        _muteToggle.label = L10nOrFallback("ui.options.mute_all", "Mute all");

        _languageDropdown.label = L10nOrFallback("ui.options.language", "Language");

        _okBtn.text = L10nOrFallback("ui.options.ok", "OK");
        _cancelBtn.text = L10nOrFallback("ui.options.cancel", "Cancel");
        _applyBtn.text = L10nOrFallback("ui.options.apply", "Apply");
    }

    void SetLabelText(string elementName, string key, string fallback)
    {
        Label lbl = this.Q<Label>(elementName);
        if (lbl != null)
            lbl.text = L10nOrFallback(key, fallback);
    }

    static string L10nOrFallback(string key, string fallback)
    {
        string value = L10n.Get(key);
        return string.IsNullOrEmpty(value) || value == key ? fallback : value;
    }

    void WireHeaderDrag()
    {
        _header.RegisterCallback<PointerDownEvent>(evt =>
        {
            if (evt.button != 0 || evt.target == _closeBtn)
                return;
            _dragging = true;
            _dragStartPointer = evt.position;
            _dragStartOffset = _windowRoot.transform.position;
            _header.CapturePointer(evt.pointerId);
            evt.StopPropagation();
        });

        _header.RegisterCallback<PointerMoveEvent>(evt =>
        {
            if (!_dragging || !_header.HasPointerCapture(evt.pointerId))
                return;
            Vector2 delta = (Vector2)evt.position - _dragStartPointer;
            _windowRoot.transform.position = _dragStartOffset + delta;
        });

        _header.RegisterCallback<PointerUpEvent>(evt =>
        {
            if (!_dragging)
                return;
            _dragging = false;
            if (_header.HasPointerCapture(evt.pointerId))
                _header.ReleasePointer(evt.pointerId);
        });
    }

    static void SetDropdownIndex(DropdownField dropdown, int index)
    {
        if (dropdown.choices == null || dropdown.choices.Count == 0)
            return;
        int clamped = Mathf.Clamp(index, 0, dropdown.choices.Count - 1);
        dropdown.SetValueWithoutNotify(dropdown.choices[clamped]);
    }

    static int FindClosestIntIndex(int[] values, int target)
    {
        int best = 0;
        int bestDiff = Mathf.Abs(values[0] - target);
        for (int i = 1; i < values.Length; i++)
        {
            int diff = Mathf.Abs(values[i] - target);
            if (diff < bestDiff)
            {
                bestDiff = diff;
                best = i;
            }
        }
        return best;
    }

    static int FindClosestFloatIndex(float[] values, float target)
    {
        int best = 0;
        float bestDiff = Mathf.Abs(values[0] - target);
        for (int i = 1; i < values.Length; i++)
        {
            float diff = Mathf.Abs(values[i] - target);
            if (diff < bestDiff)
            {
                bestDiff = diff;
                best = i;
            }
        }
        return best;
    }
}
