using System.IO;
using System.Text.RegularExpressions;
using NUnit.Framework;
using UnityEngine;

/// <summary>EditMode coverage for Interlude Options window Video/Audio UXML, USS textures, and unified settings (#2270).</summary>
public sealed class OptionsWindowEditModeTests
{
    OptionsSnapshot _beforeTest;

    [SetUp]
    public void SetUp()
    {
        _beforeTest = OptionsSnapshot.CaptureCurrent();
    }

    [TearDown]
    public void TearDown()
    {
        if (_beforeTest != null)
            _beforeTest.ApplyAllToSettings(applyScreenResolution: false);
    }

    [Test]
    public void Options_window_uxml_declares_tabs_video_audio_and_action_controls()
    {
        string uxmlPath = Path.Combine(
            Application.dataPath,
            "Resources/Data/UI/_Elements/Game/OptionsWindow.uxml");
        Assert.IsTrue(File.Exists(uxmlPath), "Missing OptionsWindow.uxml at " + uxmlPath);
        string uxml = File.ReadAllText(uxmlPath);

        string[] requiredNames =
        {
            "OptionsWindow",
            "Header",
            "TitleLabel",
            "CloseButton",
            "VideoTabButton",
            "AudioTabButton",
            "GameTabButton",
            "VideoTabPage",
            "AudioTabPage",
            "GameTabPage",
            "ResolutionDropdown",
            "QualityPresetDropdown",
            "TextureDetailDropdown",
            "ModelDetailDropdown",
            "FpsLimitDropdown",
            "FullscreenToggle",
            "VSyncToggle",
            "TerrainRangeDropdown",
            "PawnRangeDropdown",
            "PawnLimitDropdown",
            "LowerDetailToggle",
            "AntiAliasingDropdown",
            "RenderScaleDropdown",
            "ShadowsToggle",
            "TextureFilterToggle",
            "PerfOverlayToggle",
            "SfxVolumeDropdown",
            "MusicVolumeDropdown",
            "SystemVoiceVolumeDropdown",
            "TutorialVoiceVolumeDropdown",
            "MuteAudioToggle",
            "LanguageDropdown",
            "OkButton",
            "CancelButton",
            "ApplyButton",
        };

        foreach (string controlName in requiredNames)
        {
            Assert.That(
                uxml,
                Does.Contain("name=\"" + controlName + "\""),
                () => "OptionsWindow.uxml missing required control: " + controlName);
        }
    }

    [Test]
    public void Options_window_uss_references_only_existing_interlude_textures()
    {
        string ussPath = Path.Combine(
            Application.dataPath,
            "Resources/Data/UI/_Elements/Game/OptionsWindow.uss");
        Assert.IsTrue(File.Exists(ussPath), "Missing OptionsWindow.uss at " + ussPath);
        string uss = File.ReadAllText(ussPath);

        MatchCollection matches = Regex.Matches(uss, @"resource\('([^']+)'\)");
        Assert.GreaterOrEqual(matches.Count, 10, "OptionsWindow.uss should style controls with real Interlude UI textures");

        foreach (Match m in matches)
        {
            string resPath = m.Groups[1].Value;
            StringAssert.StartsWith("Data/UI/", resPath);
            string fullPng = Path.Combine(Application.dataPath, "Resources", resPath + ".png");
            Assert.IsTrue(File.Exists(fullPng), "Missing Interlude UI texture referenced by OptionsWindow.uss: " + fullPng);
        }
    }

    [Test]
    public void Required_interlude_texture_catalog_files_exist()
    {
        Assert.GreaterOrEqual(OptionsInterludeAssets.RequiredTexturePaths.Length, 15);
        foreach (string resPath in OptionsInterludeAssets.RequiredTexturePaths)
        {
            string fullPng = Path.Combine(Application.dataPath, "Resources", resPath + ".png");
            Assert.IsTrue(File.Exists(fullPng), "Missing Interlude UI texture: " + fullPng);
        }
    }

    [Test]
    public void Audio_steps_match_interlude_option_wnd_six_step_scale()
    {
        Assert.AreEqual(6, GameSettings.AudioStepVolumes.Length);
        Assert.AreEqual(6, GameSettings.AudioStepLabels.Length);
        Assert.AreEqual("Off", GameSettings.AudioStepLabels[0]);
        Assert.AreEqual("100%", GameSettings.AudioStepLabels[5]);

        for (int step = 0; step < 6; step++)
        {
            float vol = GameSettings.AudioStepToVolume(step);
            Assert.AreEqual(step * 0.2f, vol, 0.0001f);
            Assert.AreEqual(step, GameSettings.VolumeToAudioStep(vol));
        }

        Assert.AreEqual(0, GameSettings.VolumeToAudioStep(0.0f));
        Assert.AreEqual(0, GameSettings.VolumeToAudioStep(0.19f));
        Assert.AreEqual(1, GameSettings.VolumeToAudioStep(0.2f));
        Assert.AreEqual(4, GameSettings.VolumeToAudioStep(0.8f));
        Assert.AreEqual(5, GameSettings.VolumeToAudioStep(1.0f));
    }

    [Test]
    public void Options_snapshot_apply_persists_unified_video_audio_and_visibility_and_rollback_restores()
    {
        OptionsSnapshot baseline = OptionsSnapshot.CaptureCurrent();

        OptionsSnapshot edited = baseline.Clone();
        edited.TextureDetail = 2;
        edited.ModelDetail = 1;
        edited.TerrainRangePresetIndex = 5;
        edited.PawnRangePresetIndex = 4;
        edited.RenderCharacterCount = 120;
        edited.LowerDetail = false;
        edited.AntiAliasing = 4;
        edited.RenderScale = 0.85f;
        edited.ShadowsEnabled = false;
        edited.TextureFilterEnabled = false;
        edited.VSync = false;
        edited.FpsLimit = 60;
        edited.SfxStep = 2;
        edited.MusicStep = 1;
        edited.SystemVoiceStep = 3;
        edited.TutorialVoiceStep = 5;
        edited.Mute = true;

        edited.ApplyAllToSettings(applyScreenResolution: false);

        Assert.AreEqual(2, GameSettings.TextureDetail);
        Assert.AreEqual(1, InterludeVisibilityOptions.ModelDetail);
        Assert.AreEqual(5, InterludeVisibilityOptions.TerrainClippingPresetIndex);
        Assert.AreEqual(4, InterludeVisibilityOptions.PawnClippingPresetIndex);
        Assert.AreEqual(120, InterludeVisibilityOptions.RenderCharacterCount);
        Assert.AreEqual(4, GameSettings.AntiAliasing);
        Assert.AreEqual(0.85f, GameSettings.RenderScale, 0.001f);
        Assert.IsFalse(GameSettings.ShadowsEnabled);
        Assert.IsFalse(GameSettings.TextureFilterEnabled);
        Assert.IsFalse(GameSettings.VSync);
        Assert.AreEqual(60, GameSettings.FpsLimit);

        Assert.AreEqual(0.4f, GameSettings.Sfx, 0.001f);
        Assert.AreEqual(0.2f, GameSettings.Music, 0.001f);
        Assert.AreEqual(0.6f, GameSettings.SystemVoice, 0.001f);
        Assert.AreEqual(1.0f, GameSettings.TutorialVoice, 0.001f);
        Assert.IsTrue(GameSettings.Mute);

        // Rollback to baseline
        baseline.ApplyAllToSettings(applyScreenResolution: false);

        Assert.AreEqual(baseline.TextureDetail, GameSettings.TextureDetail);
        Assert.AreEqual(baseline.TerrainRangePresetIndex, InterludeVisibilityOptions.TerrainClippingPresetIndex);
        Assert.AreEqual(baseline.PawnRangePresetIndex, InterludeVisibilityOptions.PawnClippingPresetIndex);
        Assert.AreEqual(baseline.RenderCharacterCount, InterludeVisibilityOptions.RenderCharacterCount);
        Assert.AreEqual(baseline.SfxStep, GameSettings.VolumeToAudioStep(GameSettings.Sfx));
        Assert.AreEqual(baseline.MusicStep, GameSettings.VolumeToAudioStep(GameSettings.Music));
        Assert.AreEqual(baseline.SystemVoiceStep, GameSettings.VolumeToAudioStep(GameSettings.SystemVoice));
        Assert.AreEqual(baseline.TutorialVoiceStep, GameSettings.VolumeToAudioStep(GameSettings.TutorialVoice));
        Assert.AreEqual(baseline.Mute, GameSettings.Mute);
    }

    [Test]
    public void Lower_detail_forces_cheaper_quality_settings_without_overwriting_saved_preferences()
    {
        OptionsSnapshot snap = OptionsSnapshot.CaptureCurrent();
        snap.TextureDetail = 0;
        snap.ShadowsEnabled = true;
        snap.TextureFilterEnabled = true;
        snap.AntiAliasing = 4;
        snap.LowerDetail = true;

        snap.ApplyAllToSettings(applyScreenResolution: false);

        Assert.IsTrue(GameSettings.LowerDetail);
        Assert.IsTrue(GameSettings.ShadowsEnabled);
        Assert.AreEqual(UnityEngine.ShadowQuality.Disable, QualitySettings.shadows);
        Assert.AreEqual(AnisotropicFiltering.Disable, QualitySettings.anisotropicFiltering);
        Assert.GreaterOrEqual(QualitySettings.globalTextureMipmapLimit, 1);
        Assert.AreEqual(0, QualitySettings.antiAliasing);
    }
}
