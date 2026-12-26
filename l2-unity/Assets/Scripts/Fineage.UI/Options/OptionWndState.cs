using System;

public enum OptionWndTab
{
    Video = 0,
    Audio = 1,
    Game = 2,
}

/// <summary>
/// Full Interlude OptionWnd state model across Video, Audio, and Game tabs (Refs #2911).
/// Controls without live engine/backend effect yet are still stored cleanly here so PR 2 can
/// persist them alongside live settings without losing user choices.
/// </summary>
public sealed class OptionWndState : IEquatable<OptionWndState>
{
    /// <summary>
    /// Interlude OptionWnd controls that have no live engine/backend wiring yet in Fineage
    /// (persisted in state/config; wired incrementally in PR 2 and follow-ups).
    /// </summary>
    public static readonly string[] PendingEngineBindingControls =
    {
        "RefreshRateBox",
        "GammaBox",
        "AnimBox",
        "ReflectBox",
        "DecoBox",
        "GPUAnimationCheckBox",
        "CaptureBox",
        "HDRBox",
        "WeatherEffectComboBox",
        "OpacityBox",
        "NameBox0",
        "NameBox1",
        "NameBox2",
        "NameBox3",
        "NameBox4",
        "NameBox5",
        "ZoneNameBox",
        "GametipBox",
        "CursorBox",
        "ArrowBox",
        "EnterChatBox",
        "OldChatBox",
        "KeyboardBox",
        "JoypadBox",
        "CameraBox",
        "DuelBox",
        "DropItemBox",
        "LootingBox",
    };

    // Video tab (14 combos + 5 checkboxes)
    public int ResolutionIndex;
    public int ResolutionWidth;
    public int ResolutionHeight;
    public bool Fullscreen;
    public int RefreshRateIndex;
    public int GammaIndex;
    public int TextureDetailIndex;
    public int ModelDetailIndex;
    public int MotionDetailIndex;
    public int TerrainRangeIndex;
    public int PcNpcRangeIndex;
    public int PcNpcLimitIndex;
    public bool LowerDetail;
    public int ReflectionsIndex;
    public int AntiAliasingIndex;
    public bool Shadows;
    public bool GroundDetail;
    public bool GpuAnimation;
    public bool TextureFilter;
    public int ScreenshotFormatIndex;
    public int ShaderIndex;
    public int WeatherEffectIndex;

    // Audio tab (4 6-tick sliders 0..5 + Mute)
    public int SfxVolumeTick;
    public int MusicVolumeTick;
    public int SystemVoiceTick;
    public int TutorialVoiceTick;
    public bool MuteAll;

    // Game tab (Transparent + Language + 6 Name boxes + 11 Game boxes + Party Loot)
    public bool TransparentUi;
    public int LanguageIndex;
    public bool ShowPlayerName;
    public bool ShowMonsterName;
    public bool ShowOtherPcName;
    public bool ShowClanName;
    public bool ShowPartyName;
    public bool ShowGeneralName;
    public bool ShowRegion;
    public bool DisableGameTips;
    public bool GraphicCursor;
    public bool Show3DArrow;
    public bool EnterChat;
    public bool AutoCode;
    public bool KeySecurity;
    public bool GamePad;
    public bool CameraTracking;
    public bool DeclineDuels;
    public bool HideDroppedItems;
    public int PartyLootIndex;

    public static OptionWndState CreateDefault()
    {
        return new OptionWndState
        {
            ResolutionIndex = 0,
            ResolutionWidth = 0,
            ResolutionHeight = 0,
            Fullscreen = false,
            RefreshRateIndex = 0,
            GammaIndex = 2,
            TextureDetailIndex = 0,
            ModelDetailIndex = 0,
            MotionDetailIndex = 0,
            TerrainRangeIndex = 2,
            PcNpcRangeIndex = 2,
            PcNpcLimitIndex = 2,
            LowerDetail = false,
            ReflectionsIndex = 1,
            AntiAliasingIndex = 0,
            Shadows = true,
            GroundDetail = true,
            GpuAnimation = true,
            TextureFilter = true,
            ScreenshotFormatIndex = 0,
            ShaderIndex = 0,
            WeatherEffectIndex = 1,

            SfxVolumeTick = 4,
            MusicVolumeTick = 3,
            SystemVoiceTick = 4,
            TutorialVoiceTick = 4,
            MuteAll = false,

            TransparentUi = false,
            LanguageIndex = 0,
            ShowPlayerName = true,
            ShowMonsterName = true,
            ShowOtherPcName = true,
            ShowClanName = true,
            ShowPartyName = true,
            ShowGeneralName = true,
            ShowRegion = true,
            DisableGameTips = false,
            GraphicCursor = true,
            Show3DArrow = true,
            EnterChat = false,
            AutoCode = false,
            KeySecurity = false,
            GamePad = false,
            CameraTracking = false,
            DeclineDuels = false,
            HideDroppedItems = false,
            PartyLootIndex = 0,
        };
    }

    public OptionWndState Clone()
    {
        return (OptionWndState)MemberwiseClone();
    }

    public bool Equals(OptionWndState other)
    {
        if (ReferenceEquals(null, other)) return false;
        if (ReferenceEquals(this, other)) return true;
        return ResolutionIndex == other.ResolutionIndex
            && ResolutionWidth == other.ResolutionWidth
            && ResolutionHeight == other.ResolutionHeight
            && Fullscreen == other.Fullscreen
            && RefreshRateIndex == other.RefreshRateIndex
            && GammaIndex == other.GammaIndex
            && TextureDetailIndex == other.TextureDetailIndex
            && ModelDetailIndex == other.ModelDetailIndex
            && MotionDetailIndex == other.MotionDetailIndex
            && TerrainRangeIndex == other.TerrainRangeIndex
            && PcNpcRangeIndex == other.PcNpcRangeIndex
            && PcNpcLimitIndex == other.PcNpcLimitIndex
            && LowerDetail == other.LowerDetail
            && ReflectionsIndex == other.ReflectionsIndex
            && AntiAliasingIndex == other.AntiAliasingIndex
            && Shadows == other.Shadows
            && GroundDetail == other.GroundDetail
            && GpuAnimation == other.GpuAnimation
            && TextureFilter == other.TextureFilter
            && ScreenshotFormatIndex == other.ScreenshotFormatIndex
            && ShaderIndex == other.ShaderIndex
            && WeatherEffectIndex == other.WeatherEffectIndex
            && SfxVolumeTick == other.SfxVolumeTick
            && MusicVolumeTick == other.MusicVolumeTick
            && SystemVoiceTick == other.SystemVoiceTick
            && TutorialVoiceTick == other.TutorialVoiceTick
            && MuteAll == other.MuteAll
            && TransparentUi == other.TransparentUi
            && LanguageIndex == other.LanguageIndex
            && ShowPlayerName == other.ShowPlayerName
            && ShowMonsterName == other.ShowMonsterName
            && ShowOtherPcName == other.ShowOtherPcName
            && ShowClanName == other.ShowClanName
            && ShowPartyName == other.ShowPartyName
            && ShowGeneralName == other.ShowGeneralName
            && ShowRegion == other.ShowRegion
            && DisableGameTips == other.DisableGameTips
            && GraphicCursor == other.GraphicCursor
            && Show3DArrow == other.Show3DArrow
            && EnterChat == other.EnterChat
            && AutoCode == other.AutoCode
            && KeySecurity == other.KeySecurity
            && GamePad == other.GamePad
            && CameraTracking == other.CameraTracking
            && DeclineDuels == other.DeclineDuels
            && HideDroppedItems == other.HideDroppedItems
            && PartyLootIndex == other.PartyLootIndex;
    }

    public override bool Equals(object obj) => Equals(obj as OptionWndState);

    public override int GetHashCode()
    {
        return HashCode.Combine(
            ResolutionIndex, TextureDetailIndex, TerrainRangeIndex, LowerDetail,
            SfxVolumeTick, MusicVolumeTick, MuteAll, LanguageIndex);
    }
}
