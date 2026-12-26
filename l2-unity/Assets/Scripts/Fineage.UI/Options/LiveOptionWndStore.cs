using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Live OptionWnd persistence over GameSettings / InterludeVisibilityOptions / PlayerPrefs.
/// Resolution is saved as width and height (opt.res.w / opt.res.h), not as a combo index.
/// Party Loot and Decline Duels are stored locally (opt.optionwnd.partyloot, opt.optionwnd.declineduels),
/// as in retail Interlude: gameplay reads the applied values through <see cref="AppliedGameOptions"/>
/// (party invites send Party Loot as ItemDistribution; an incoming duel ask auto-declines on Decline Duels).
/// </summary>
public sealed class LiveOptionWndStore : IOptionWndStore
{
    const string Prefix = "opt.optionwnd.";
    readonly IOptionPreferences _prefs;

    public LiveOptionWndStore() : this(new PlayerPrefsOptionPreferences())
    {
    }

    public LiveOptionWndStore(IOptionPreferences prefs)
    {
        _prefs = prefs ?? new PlayerPrefsOptionPreferences();
    }

    public OptionWndState Load()
    {
        OptionWndState state = OptionWndState.CreateDefault();
        List<Vector2Int> choices = OptionWndResolutionCatalog.BuildChoices();
        state.ResolutionIndex = OptionWndResolutionCatalog.IndexFor(
            GameSettings.SavedResolutionWidth,
            GameSettings.SavedResolutionHeight,
            choices);
        state.Fullscreen = GameSettings.Fullscreen;
        Vector2Int selected = OptionWndResolutionCatalog.At(state.ResolutionIndex, choices);
        state.ResolutionWidth = selected.x;
        state.ResolutionHeight = selected.y;

        state.TextureDetailIndex = GameSettings.TextureDetail;
        state.ModelDetailIndex = Mathf.Clamp(InterludeVisibilityOptions.ModelDetail, 0, 2);
        state.TerrainRangeIndex = InterludeVisibilityOptions.TerrainClippingPresetIndex;
        state.PcNpcRangeIndex = InterludeVisibilityOptions.PawnClippingPresetIndex;
        state.PcNpcLimitIndex = InterludeVisibilityOptions.RenderCharacterCountPresetIndex;
        state.LowerDetail = GameSettings.LowerDetail;
        state.AntiAliasingIndex = AntiAliasingToIndex(GameSettings.AntiAliasing);
        state.Shadows = GameSettings.ShadowsEnabled;
        state.TextureFilter = GameSettings.TextureFilterEnabled;

        state.SfxVolumeTick = GameSettings.VolumeToAudioStep(GameSettings.Sfx);
        state.MusicVolumeTick = GameSettings.VolumeToAudioStep(GameSettings.Music);
        state.SystemVoiceTick = GameSettings.VolumeToAudioStep(GameSettings.SystemVoice);
        state.TutorialVoiceTick = GameSettings.VolumeToAudioStep(GameSettings.TutorialVoice);
        state.MuteAll = GameSettings.Mute;

        state.LanguageIndex = LanguageIndex(PlayerLanguage.Tag);

        state.RefreshRateIndex = FpsLimitToIndex(GameSettings.FpsLimit);
        state.GammaIndex = GetInt("gamma", state.GammaIndex);
        state.MotionDetailIndex = GetInt("motion", state.MotionDetailIndex);
        state.ReflectionsIndex = GetInt("reflections", state.ReflectionsIndex);
        state.GpuAnimation = GetBool("gpuanimation", state.GpuAnimation);
        state.GroundDetail = GetBool("grounddetail", state.GroundDetail);
        state.ScreenshotFormatIndex = GetInt("screenshot", state.ScreenshotFormatIndex);
        state.ShaderIndex = GetInt("shader", state.ShaderIndex);
        state.WeatherEffectIndex = GetInt("weather", state.WeatherEffectIndex);

        state.TransparentUi = GetBool("transparent", state.TransparentUi);
        state.ShowPlayerName = GetBool("name.player", state.ShowPlayerName);
        state.ShowMonsterName = GetBool("name.monster", state.ShowMonsterName);
        state.ShowOtherPcName = GetBool("name.otherpc", state.ShowOtherPcName);
        state.ShowClanName = GetBool("name.clan", state.ShowClanName);
        state.ShowPartyName = GetBool("name.party", state.ShowPartyName);
        state.ShowGeneralName = GetBool("name.general", state.ShowGeneralName);
        state.ShowRegion = GetBool("region", state.ShowRegion);
        state.DisableGameTips = GetBool("gametips", state.DisableGameTips);
        state.GraphicCursor = GetBool("cursor", state.GraphicCursor);
        state.Show3DArrow = GetBool("arrow", state.Show3DArrow);
        state.EnterChat = GetBool("enterchat", state.EnterChat);
        state.AutoCode = GetBool("autocode", state.AutoCode);
        state.KeySecurity = GetBool("keysecurity", state.KeySecurity);
        state.GamePad = GetBool("gamepad", state.GamePad);
        state.CameraTracking = GetBool("camera", state.CameraTracking);
        state.HideDroppedItems = GetBool("hidedrop", state.HideDroppedItems);

        // Read by gameplay through AppliedGameOptions. See class comment.
        state.DeclineDuels = GetBool("declineduels", state.DeclineDuels);
        state.PartyLootIndex = GetInt("partyloot", state.PartyLootIndex);
        return state;
    }

    public void Save(OptionWndState state)
    {
        if (state == null)
            throw new System.ArgumentNullException(nameof(state));

        List<Vector2Int> choices = OptionWndResolutionCatalog.BuildChoices();
        Vector2Int resolution = OptionWndResolutionCatalog.At(state.ResolutionIndex, choices);
        state.ResolutionWidth = resolution.x;
        state.ResolutionHeight = resolution.y;
        int savedIndex = OptionWndResolutionCatalog.IndexFor(
            GameSettings.SavedResolutionWidth, GameSettings.SavedResolutionHeight, choices);
        bool resolutionChanged = state.ResolutionIndex != savedIndex
            || state.Fullscreen != GameSettings.Fullscreen;
        if (resolutionChanged && resolution.x > 0 && resolution.y > 0)
            GameSettings.ApplyResolution(resolution.x, resolution.y, state.Fullscreen);

        GameSettings.TextureDetail = state.TextureDetailIndex;
        InterludeVisibilityOptions.ModelDetail = state.ModelDetailIndex;
        InterludeVisibilityOptions.TerrainClippingPresetIndex = state.TerrainRangeIndex;
        InterludeVisibilityOptions.PawnClippingPresetIndex = state.PcNpcRangeIndex;
        InterludeVisibilityOptions.RenderCharacterCountPresetIndex = state.PcNpcLimitIndex;
        GameSettings.LowerDetail = state.LowerDetail;
        GameSettings.AntiAliasing = IndexToAntiAliasing(state.AntiAliasingIndex);
        GameSettings.ShadowsEnabled = state.Shadows;
        GameSettings.TextureFilterEnabled = state.TextureFilter;
        GameSettings.FpsLimit = IndexToFpsLimit(state.RefreshRateIndex);
        GameSettings.ApplyVideoOptions();

        GameSettings.Sfx = GameSettings.AudioStepToVolume(state.SfxVolumeTick);
        GameSettings.Ambient = GameSettings.Sfx;
        GameSettings.Music = GameSettings.AudioStepToVolume(state.MusicVolumeTick);
        GameSettings.SystemVoice = GameSettings.AudioStepToVolume(state.SystemVoiceTick);
        GameSettings.TutorialVoice = GameSettings.AudioStepToVolume(state.TutorialVoiceTick);
        GameSettings.Mute = state.MuteAll;
        GameSettings.ApplyAudio();

        string[] tags = LanguageTags();
        if (state.LanguageIndex >= 0 && state.LanguageIndex < tags.Length)
            PlayerLanguage.SetTag(tags[state.LanguageIndex]);

        SetInt("gamma", state.GammaIndex);
        SetInt("motion", state.MotionDetailIndex);
        SetInt("reflections", state.ReflectionsIndex);
        SetBool("gpuanimation", state.GpuAnimation);
        SetBool("grounddetail", state.GroundDetail);
        SetInt("screenshot", state.ScreenshotFormatIndex);
        SetInt("shader", state.ShaderIndex);
        SetInt("weather", state.WeatherEffectIndex);

        SetBool("transparent", state.TransparentUi);
        SetBool("name.player", state.ShowPlayerName);
        SetBool("name.monster", state.ShowMonsterName);
        SetBool("name.otherpc", state.ShowOtherPcName);
        SetBool("name.clan", state.ShowClanName);
        SetBool("name.party", state.ShowPartyName);
        SetBool("name.general", state.ShowGeneralName);
        SetBool("region", state.ShowRegion);
        SetBool("gametips", state.DisableGameTips);
        SetBool("cursor", state.GraphicCursor);
        SetBool("arrow", state.Show3DArrow);
        SetBool("enterchat", state.EnterChat);
        SetBool("autocode", state.AutoCode);
        SetBool("keysecurity", state.KeySecurity);
        SetBool("gamepad", state.GamePad);
        SetBool("camera", state.CameraTracking);
        SetBool("hidedrop", state.HideDroppedItems);
        SetBool("declineduels", state.DeclineDuels);
        SetInt("partyloot", state.PartyLootIndex);
        _prefs.Save();
    }

    public static string[] LanguageTags()
    {
        string[] tags = PlayerLanguage.AvailableTags;
        if (tags == null || tags.Length == 0)
            return new[] { "en" };
        return tags;
    }

    public static string[] LanguageLabels()
    {
        string[] tags = LanguageTags();
        var labels = new string[tags.Length];
        for (int i = 0; i < tags.Length; i++)
            labels[i] = DisplayLanguage(tags[i]);
        return labels;
    }

    static string DisplayLanguage(string tag)
    {
        if (tag == "en")
            return "English";
        if (tag == "ru")
            return "Russian";
        return tag;
    }

    static int LanguageIndex(string tag)
    {
        string[] tags = LanguageTags();
        for (int i = 0; i < tags.Length; i++)
        {
            if (tags[i] == tag)
                return i;
        }
        return 0;
    }

    static int AntiAliasingToIndex(int samples)
    {
        if (samples >= 8) return 3;
        if (samples >= 4) return 2;
        if (samples >= 2) return 1;
        return 0;
    }

    static int IndexToAntiAliasing(int index)
    {
        if (index >= 3) return 8;
        if (index == 2) return 4;
        if (index == 1) return 2;
        return 0;
    }

    static int FpsLimitToIndex(int fps)
    {
        int[] values = GameSettings.FpsLimitValues;
        for (int i = 0; i < values.Length; i++)
        {
            if (values[i] == fps)
                return i;
        }
        return 0;
    }

    static int IndexToFpsLimit(int index)
    {
        int[] values = GameSettings.FpsLimitValues;
        if (values.Length == 0)
            return -1;
        int clamped = UnityEngine.Mathf.Clamp(index, 0, values.Length - 1);
        return values[clamped];
    }

    int GetInt(string key, int fallback) =>  _prefs.GetInt(Prefix + key, fallback);
    void SetInt(string key, int value) => _prefs.SetInt(Prefix + key, value);
    bool GetBool(string key, bool fallback) =>  _prefs.GetInt(Prefix + key, fallback ? 1 : 0) == 1;
    void SetBool(string key, bool value) => _prefs.SetInt(Prefix + key, value ? 1 : 0);
}
