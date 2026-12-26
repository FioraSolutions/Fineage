using UnityEngine.UIElements;

public sealed partial class OptionWndController
{
        static readonly string[] DefaultRefreshRates = { "60 Hz", "75 Hz", "120 Hz", "144 Hz" };
    static readonly string[] DefaultGammaLevels = { "Very High", "High", "Average", "Low", "Very Low" };
    static readonly string[] DefaultDetailLevels = { "High", "Average", "Low" };
    static readonly string[] DefaultRangeLevels = { "Very Near", "Near", "Normal", "Far", "Very Far" };
    static readonly string[] DefaultLimitLevels = { "Low", "Medium", "High", "Very High", "Unlimited" };
    static readonly string[] DefaultReflectionLevels = { "None", "All", "Sky" };
    static readonly string[] DefaultAntiAliasingLevels = { "None", "2X", "4X", "8X" };
    static readonly string[] DefaultCaptureFormats = { "Bitmap", "High", "Average", "Low" };
    static readonly string[] DefaultShaderLevels = { "None", "Glow Effect A", "Glow Effect B" };
    static readonly string[] DefaultWeatherLevels = { "None", "High", "Average", "Low" };
    static readonly string[] DefaultLanguages = { "English", "Russian" };
    static readonly string[] DefaultPartyLootModes =
    {
        "Finders Keepers",
        "Random",
        "Random including spoil",
        "By turn",
        "By turn including spoil",
    };

    static string[] PawnLimitLabels()
    {
        int[] presets = InterludeVisibilityOptions.RenderCharacterCountPresets;
        var labels = new string[presets.Length];
        for (int i = 0; i < presets.Length; i++)
            labels[i] = presets[i].ToString();
        return labels;
    }

    bool BindElements()
    {
        bool ok = true;
        _windowRoot = Require<VisualElement>("OptionWnd", ref ok);
        _titleBar = Require<VisualElement>("TitleBar", ref ok);
        _tabContentHost = Require<VisualElement>("TabContentHost", ref ok);
        _closeBtn = Require<Button>("CloseButton", ref ok);

        _videoTabBtn = Require<Button>("VideoTabButton", ref ok);
        _audioTabBtn = Require<Button>("AudioTabButton", ref ok);
        _gameTabBtn = Require<Button>("GameTabButton", ref ok);
        _videoPage = Require<VisualElement>("VideoTabPage", ref ok);
        _audioPage = Require<VisualElement>("AudioTabPage", ref ok);
        _gamePage = Require<VisualElement>("GameTabPage", ref ok);

        _okBtn = Require<Button>("OkButton", ref ok);
        _cancelBtn = Require<Button>("CancelButton", ref ok);
        _applyBtn = Require<Button>("ApplyButton", ref ok);
        _windowInitBtn = Require<Button>("WindowInitBtn", ref ok);

        // Video tab
        _resBox = MountCombo("ResBox", ref ok);
        _refreshRateBox = MountCombo("RefreshRateBox", ref ok);
        _gammaBox = MountCombo("GammaBox", ref ok);
        _textureBox = MountCombo("TextureBox", ref ok);
        _modelBox = MountCombo("ModelBox", ref ok);
        _animBox = MountCombo("AnimBox", ref ok);
        _terrainBox = MountCombo("TerrainBox", ref ok);
        _charBox = MountCombo("CharBox", ref ok);
        _pawnBox = MountCombo("PawnBox", ref ok);
        _frameBox = Require<Toggle>("FrameBox", ref ok);
        _fullscreenBox = Require<Toggle>("FullscreenBox", ref ok);
        _reflectBox = MountCombo("ReflectBox", ref ok);
        _aaBox = MountCombo("AABox", ref ok);
        _shadowBox = Require<Toggle>("ShadowBox", ref ok);
        _decoBox = Require<Toggle>("DecoBox", ref ok);
        _gpuAnimBox = Require<Toggle>("GPUAnimationCheckBox", ref ok);
        _triBox = Require<Toggle>("TriBox", ref ok);
        _captureBox = MountCombo("CaptureBox", ref ok);
        _hdrBox = MountCombo("HDRBox", ref ok);
        _weatherBox = MountCombo("WeatherEffectComboBox", ref ok);

        // Audio tab
        _sfxSlider = MountSlider("EffectVolumeSliderCtrl", ref ok);
        _musicSlider = MountSlider("MusicVolumeSliderCtrl", ref ok);
        _systemVoiceSlider = MountSlider("SystemVolumeSliderCtrl", ref ok);
        _tutorialVoiceSlider = MountSlider("TutorialVolumeSliderCtrl", ref ok);
        _muteBox = Require<Toggle>("mutecheckbox", ref ok);

        // Game tab
        _opacityBox = Require<Toggle>("OpacityBox", ref ok);
        _languageBox = MountCombo("LanguageBox", ref ok);
        _nameBox0 = Require<Toggle>("NameBox0", ref ok);
        _nameBox1 = Require<Toggle>("NameBox1", ref ok);
        _nameBox2 = Require<Toggle>("NameBox2", ref ok);
        _nameBox3 = Require<Toggle>("NameBox3", ref ok);
        _nameBox4 = Require<Toggle>("NameBox4", ref ok);
        _nameBox5 = Require<Toggle>("NameBox5", ref ok);
        _zoneNameBox = Require<Toggle>("ZoneNameBox", ref ok);
        _gametipBox = Require<Toggle>("GametipBox", ref ok);
        _cursorBox = Require<Toggle>("CursorBox", ref ok);
        _arrowBox = Require<Toggle>("ArrowBox", ref ok);
        _enterChatBox = Require<Toggle>("EnterChatBox", ref ok);
        _oldChatBox = Require<Toggle>("OldChatBox", ref ok);
        _keyboardBox = Require<Toggle>("KeyboardBox", ref ok);
        _joypadBox = Require<Toggle>("JoypadBox", ref ok);
        _cameraBox = Require<Toggle>("CameraBox", ref ok);
        _duelBox = Require<Toggle>("DuelBox", ref ok);
        _dropItemBox = Require<Toggle>("DropItemBox", ref ok);
        _lootingBox = MountCombo("LootingBox", ref ok);

        return ok;
    }

    void PopulateDefaultChoices()
    {
        _resBox.SetChoices(OptionWndResolutionCatalog.Labels(OptionWndResolutionCatalog.BuildChoices()), _draft.ResolutionIndex);
        _refreshRateBox.SetChoices(DefaultRefreshRates, _draft.RefreshRateIndex);
        _gammaBox.SetChoices(DefaultGammaLevels, _draft.GammaIndex);
        _textureBox.SetChoices(DefaultDetailLevels, _draft.TextureDetailIndex);
        _modelBox.SetChoices(DefaultDetailLevels, _draft.ModelDetailIndex);
        _animBox.SetChoices(DefaultDetailLevels, _draft.MotionDetailIndex);
        _terrainBox.SetChoices(InterludeVisibilityOptions.RangePresetLabels, _draft.TerrainRangeIndex);
        _charBox.SetChoices(InterludeVisibilityOptions.RangePresetLabels, _draft.PcNpcRangeIndex);
        _pawnBox.SetChoices(PawnLimitLabels(), _draft.PcNpcLimitIndex);
        _reflectBox.SetChoices(DefaultReflectionLevels, _draft.ReflectionsIndex);
        _aaBox.SetChoices(DefaultAntiAliasingLevels, _draft.AntiAliasingIndex);
        _captureBox.SetChoices(DefaultCaptureFormats, _draft.ScreenshotFormatIndex);
        _hdrBox.SetChoices(DefaultShaderLevels, _draft.ShaderIndex);
        _weatherBox.SetChoices(DefaultWeatherLevels, _draft.WeatherEffectIndex);
        _languageBox.SetChoices(LiveOptionWndStore.LanguageLabels(), _draft.LanguageIndex);
        _lootingBox.SetChoices(DefaultPartyLootModes, _draft.PartyLootIndex);
    }

    void WireControlEvents()
    {
        _videoTabBtn.RegisterCallback<ClickEvent>(_ => SelectTab(OptionWndTab.Video));
        _audioTabBtn.RegisterCallback<ClickEvent>(_ => SelectTab(OptionWndTab.Audio));
        _gameTabBtn.RegisterCallback<ClickEvent>(_ => SelectTab(OptionWndTab.Game));

        _okBtn.RegisterCallback<ClickEvent>(_ => Ok());
        _cancelBtn.RegisterCallback<ClickEvent>(_ => Cancel());
        _applyBtn.RegisterCallback<ClickEvent>(_ => Apply());
        _closeBtn.RegisterCallback<ClickEvent>(_ => Cancel());
        _windowInitBtn.RegisterCallback<ClickEvent>(_ =>
        {
            ResetLegacyCustomSettings();
            InitializeWindowsRequested?.Invoke();
        });

        // Video bindings
        _resBox.SelectedIndexChanged += i => _draft.ResolutionIndex = i;
        _refreshRateBox.SelectedIndexChanged += i => _draft.RefreshRateIndex = i;
        _gammaBox.SelectedIndexChanged += i => _draft.GammaIndex = i;
        _textureBox.SelectedIndexChanged += i => _draft.TextureDetailIndex = i;
        _modelBox.SelectedIndexChanged += i => _draft.ModelDetailIndex = i;
        _animBox.SelectedIndexChanged += i => _draft.MotionDetailIndex = i;
        _terrainBox.SelectedIndexChanged += i => _draft.TerrainRangeIndex = i;
        _charBox.SelectedIndexChanged += i => _draft.PcNpcRangeIndex = i;
        _pawnBox.SelectedIndexChanged += i => _draft.PcNpcLimitIndex = i;
        _frameBox.RegisterValueChangedCallback(e => _draft.LowerDetail = e.newValue);
        _fullscreenBox.RegisterValueChangedCallback(e => _draft.Fullscreen = e.newValue);
        _reflectBox.SelectedIndexChanged += i => _draft.ReflectionsIndex = i;
        _aaBox.SelectedIndexChanged += i => _draft.AntiAliasingIndex = i;
        _shadowBox.RegisterValueChangedCallback(e => _draft.Shadows = e.newValue);
        _decoBox.RegisterValueChangedCallback(e => _draft.GroundDetail = e.newValue);
        _gpuAnimBox.RegisterValueChangedCallback(e => _draft.GpuAnimation = e.newValue);
        _triBox.RegisterValueChangedCallback(e => _draft.TextureFilter = e.newValue);
        _captureBox.SelectedIndexChanged += i => _draft.ScreenshotFormatIndex = i;
        _hdrBox.SelectedIndexChanged += i => _draft.ShaderIndex = i;
        _weatherBox.SelectedIndexChanged += i => _draft.WeatherEffectIndex = i;

        // Audio bindings
        _sfxSlider.TickChanged += t => { _draft.SfxVolumeTick = t; PreviewAudio(); };
        _musicSlider.TickChanged += t => { _draft.MusicVolumeTick = t; PreviewAudio(); };
        _systemVoiceSlider.TickChanged += t => { _draft.SystemVoiceTick = t; PreviewAudio(); };
        _tutorialVoiceSlider.TickChanged += t => { _draft.TutorialVoiceTick = t; PreviewAudio(); };
        _muteBox.RegisterValueChangedCallback(e => { _draft.MuteAll = e.newValue; PreviewAudio(); });

        // Game bindings
        _opacityBox.RegisterValueChangedCallback(e => _draft.TransparentUi = e.newValue);
        _languageBox.SelectedIndexChanged += i => _draft.LanguageIndex = i;
        _nameBox0.RegisterValueChangedCallback(e => _draft.ShowPlayerName = e.newValue);
        _nameBox1.RegisterValueChangedCallback(e => _draft.ShowMonsterName = e.newValue);
        _nameBox2.RegisterValueChangedCallback(e => _draft.ShowOtherPcName = e.newValue);
        _nameBox3.RegisterValueChangedCallback(e => _draft.ShowClanName = e.newValue);
        _nameBox4.RegisterValueChangedCallback(e => _draft.ShowPartyName = e.newValue);
        _nameBox5.RegisterValueChangedCallback(e => _draft.ShowGeneralName = e.newValue);
        _zoneNameBox.RegisterValueChangedCallback(e => _draft.ShowRegion = e.newValue);
        _gametipBox.RegisterValueChangedCallback(e => _draft.DisableGameTips = e.newValue);
        _cursorBox.RegisterValueChangedCallback(e => _draft.GraphicCursor = e.newValue);
        _arrowBox.RegisterValueChangedCallback(e => _draft.Show3DArrow = e.newValue);
        _enterChatBox.RegisterValueChangedCallback(e => _draft.EnterChat = e.newValue);
        _oldChatBox.RegisterValueChangedCallback(e => _draft.AutoCode = e.newValue);
        _keyboardBox.RegisterValueChangedCallback(e => _draft.KeySecurity = e.newValue);
        _joypadBox.RegisterValueChangedCallback(e => _draft.GamePad = e.newValue);
        _cameraBox.RegisterValueChangedCallback(e => _draft.CameraTracking = e.newValue);
        _duelBox.RegisterValueChangedCallback(e => _draft.DeclineDuels = e.newValue);
        _dropItemBox.RegisterValueChangedCallback(e => _draft.HideDroppedItems = e.newValue);
        _lootingBox.SelectedIndexChanged += i => _draft.PartyLootIndex = i;
    }

    void SyncUiFromDraft()
    {
        _resBox.SetSelectedIndexWithoutNotify(_draft.ResolutionIndex);
        _refreshRateBox.SetSelectedIndexWithoutNotify(_draft.RefreshRateIndex);
        _gammaBox.SetSelectedIndexWithoutNotify(_draft.GammaIndex);
        _textureBox.SetSelectedIndexWithoutNotify(_draft.TextureDetailIndex);
        _modelBox.SetSelectedIndexWithoutNotify(_draft.ModelDetailIndex);
        _animBox.SetSelectedIndexWithoutNotify(_draft.MotionDetailIndex);
        _terrainBox.SetSelectedIndexWithoutNotify(_draft.TerrainRangeIndex);
        _charBox.SetSelectedIndexWithoutNotify(_draft.PcNpcRangeIndex);
        _pawnBox.SetSelectedIndexWithoutNotify(_draft.PcNpcLimitIndex);
        _frameBox.SetValueWithoutNotify(_draft.LowerDetail);
        _fullscreenBox.SetValueWithoutNotify(_draft.Fullscreen);
        _reflectBox.SetSelectedIndexWithoutNotify(_draft.ReflectionsIndex);
        _aaBox.SetSelectedIndexWithoutNotify(_draft.AntiAliasingIndex);
        _shadowBox.SetValueWithoutNotify(_draft.Shadows);
        _decoBox.SetValueWithoutNotify(_draft.GroundDetail);
        _gpuAnimBox.SetValueWithoutNotify(_draft.GpuAnimation);
        _triBox.SetValueWithoutNotify(_draft.TextureFilter);
        _captureBox.SetSelectedIndexWithoutNotify(_draft.ScreenshotFormatIndex);
        _hdrBox.SetSelectedIndexWithoutNotify(_draft.ShaderIndex);
        _weatherBox.SetSelectedIndexWithoutNotify(_draft.WeatherEffectIndex);

        _sfxSlider.SetTickWithoutNotify(_draft.SfxVolumeTick);
        _musicSlider.SetTickWithoutNotify(_draft.MusicVolumeTick);
        _systemVoiceSlider.SetTickWithoutNotify(_draft.SystemVoiceTick);
        _tutorialVoiceSlider.SetTickWithoutNotify(_draft.TutorialVoiceTick);
        _muteBox.SetValueWithoutNotify(_draft.MuteAll);

        _opacityBox.SetValueWithoutNotify(_draft.TransparentUi);
        _languageBox.SetSelectedIndexWithoutNotify(_draft.LanguageIndex);
        _nameBox0.SetValueWithoutNotify(_draft.ShowPlayerName);
        _nameBox1.SetValueWithoutNotify(_draft.ShowMonsterName);
        _nameBox2.SetValueWithoutNotify(_draft.ShowOtherPcName);
        _nameBox3.SetValueWithoutNotify(_draft.ShowClanName);
        _nameBox4.SetValueWithoutNotify(_draft.ShowPartyName);
        _nameBox5.SetValueWithoutNotify(_draft.ShowGeneralName);
        _zoneNameBox.SetValueWithoutNotify(_draft.ShowRegion);
        _gametipBox.SetValueWithoutNotify(_draft.DisableGameTips);
        _cursorBox.SetValueWithoutNotify(_draft.GraphicCursor);
        _arrowBox.SetValueWithoutNotify(_draft.Show3DArrow);
        _enterChatBox.SetValueWithoutNotify(_draft.EnterChat);
        _oldChatBox.SetValueWithoutNotify(_draft.AutoCode);
        _keyboardBox.SetValueWithoutNotify(_draft.KeySecurity);
        _joypadBox.SetValueWithoutNotify(_draft.GamePad);
        _cameraBox.SetValueWithoutNotify(_draft.CameraTracking);
        _duelBox.SetValueWithoutNotify(_draft.DeclineDuels);
        _dropItemBox.SetValueWithoutNotify(_draft.HideDroppedItems);
        _lootingBox.SetSelectedIndexWithoutNotify(_draft.PartyLootIndex);
    }
}
