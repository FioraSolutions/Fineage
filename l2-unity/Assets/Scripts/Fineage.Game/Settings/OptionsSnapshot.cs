using System;
using UnityEngine;

/// <summary>
/// Immutable-style capture of Video + Audio + Visibility + Perf settings for transactional
/// Apply / OK / Cancel rollback in OptionsPanel (#2270).
/// </summary>
public sealed class OptionsSnapshot
{
    // Video — Group 1 (Display & Detail)
    public int ResolutionWidth;
    public int ResolutionHeight;
    public bool Fullscreen;
    public int GraphicsQualityLevelIndex;
    public int TextureDetail;
    public int ModelDetail;
    public int FpsLimit;
    public bool VSync;

    // Video — Group 2 (Visibility / Clipping, shared with #2264)
    public int TerrainRangePresetIndex;
    public int PawnRangePresetIndex;
    public int RenderCharacterCount;
    public bool LowerDetail;

    // Video — Group 3 (Effects & Perf)
    public int AntiAliasing;
    public float RenderScale;
    public bool ShadowsEnabled;
    public bool TextureFilterEnabled;
    public bool ShowPerfOverlay;

    // Audio — 4 Interlude channels (6 steps: Off..100%) + Mute
    public int SfxStep;
    public int MusicStep;
    public int SystemVoiceStep;
    public int TutorialVoiceStep;
    public bool Mute;

    public static OptionsSnapshot CaptureCurrent()
    {
        return new OptionsSnapshot
        {
            ResolutionWidth = GameSettings.SavedResolutionWidth,
            ResolutionHeight = GameSettings.SavedResolutionHeight,
            Fullscreen = GameSettings.Fullscreen,
            GraphicsQualityLevelIndex = GameSettings.GraphicsQualityLevelIndex,
            TextureDetail = GameSettings.TextureDetail,
            ModelDetail = GameSettings.ModelDetail,
            FpsLimit = GameSettings.FpsLimit,
            VSync = GameSettings.VSync,

            TerrainRangePresetIndex = InterludeVisibilityOptions.TerrainClippingPresetIndex,
            PawnRangePresetIndex = InterludeVisibilityOptions.PawnClippingPresetIndex,
            RenderCharacterCount = InterludeVisibilityOptions.RenderCharacterCount,
            LowerDetail = GameSettings.LowerDetail,

            AntiAliasing = GameSettings.AntiAliasing,
            RenderScale = GameSettings.RenderScale,
            ShadowsEnabled = GameSettings.ShadowsEnabled,
            TextureFilterEnabled = GameSettings.TextureFilterEnabled,
            ShowPerfOverlay = GameSettings.ShowPerfOverlay,

            SfxStep = GameSettings.VolumeToAudioStep(GameSettings.Sfx),
            MusicStep = GameSettings.VolumeToAudioStep(GameSettings.Music),
            SystemVoiceStep = GameSettings.VolumeToAudioStep(GameSettings.SystemVoice),
            TutorialVoiceStep = GameSettings.VolumeToAudioStep(GameSettings.TutorialVoice),
            Mute = GameSettings.Mute,
        };
    }

    public OptionsSnapshot Clone()
    {
        return (OptionsSnapshot)MemberwiseClone();
    }

    /// <summary>Applies audio values live (for preview or commit/rollback) and persists to GameSettings.</summary>
    public void ApplyAudioToSettings()
    {
        float sfxVol = GameSettings.AudioStepToVolume(SfxStep);
        GameSettings.Sfx = sfxVol;
        GameSettings.Ambient = sfxVol;
        GameSettings.Music = GameSettings.AudioStepToVolume(MusicStep);
        GameSettings.SystemVoice = GameSettings.AudioStepToVolume(SystemVoiceStep);
        GameSettings.TutorialVoice = GameSettings.AudioStepToVolume(TutorialVoiceStep);
        GameSettings.Mute = Mute;
        GameSettings.ApplyAudio();
    }

    /// <summary>Commits all Video, Visibility, Perf, and Audio settings without requiring restart.</summary>
    public void ApplyAllToSettings(bool applyScreenResolution = true)
    {
        if (GraphicsQualityLevelIndex != GameSettings.GraphicsQualityLevelIndex)
            GameSettings.GraphicsQualityLevelIndex = GraphicsQualityLevelIndex;

        GameSettings.TextureDetail = TextureDetail;
        InterludeVisibilityOptions.ModelDetail = ModelDetail;
        InterludeVisibilityOptions.TerrainClippingPresetIndex = TerrainRangePresetIndex;
        InterludeVisibilityOptions.PawnClippingPresetIndex = PawnRangePresetIndex;
        InterludeVisibilityOptions.RenderCharacterCount = RenderCharacterCount;

        GameSettings.LowerDetail = LowerDetail;
        GameSettings.AntiAliasing = AntiAliasing;
        GameSettings.RenderScale = RenderScale;
        GameSettings.ShadowsEnabled = ShadowsEnabled;
        GameSettings.TextureFilterEnabled = TextureFilterEnabled;
        GameSettings.VSync = VSync;
        GameSettings.FpsLimit = FpsLimit;
        GameSettings.ShowPerfOverlay = ShowPerfOverlay;

        if (applyScreenResolution && ResolutionWidth > 0 && ResolutionHeight > 0)
            GameSettings.ApplyResolution(ResolutionWidth, ResolutionHeight, Fullscreen);

        GameSettings.ApplyVideoOptions();
        ApplyAudioToSettings();
    }
}
