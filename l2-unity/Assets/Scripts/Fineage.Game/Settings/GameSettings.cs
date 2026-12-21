using System;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

/// <summary>
/// Single source of truth for Interlude-like Video, Audio, Visibility, and Perf options.
/// Persisted in PlayerPrefs (analog of option.ini) and applied live without restart (#2270).
/// </summary>
public static class GameSettings
{
    const string KMaster = "opt.vol.master";
    const string KMusic = "opt.vol.music";
    const string KSfx = "opt.vol.sfx";
    const string KAmb = "opt.vol.ambient";
    const string KVoice = "opt.vol.voice";
    const string KSystemVoice = "opt.vol.system_voice";
    const string KTutorialVoice = "opt.vol.tutorial_voice";
    const string KMute = "opt.vol.mute";

    const string KResW = "opt.res.w";
    const string KResH = "opt.res.h";
    const string KFull = "opt.res.full";
    const string KGfxQuality = "opt.gfx.quality";
    const string KTextureDetail = "opt.video.texturedetail";
    const string KAntiAliasing = "opt.video.aa";
    const string KShadows = "opt.video.shadows";
    const string KTextureFilter = "opt.video.texturefilter";
    const string KLowerDetail = "opt.video.lowerdetail";
    const string KVSync = "opt.video.vsync";
    const string KFpsLimit = "opt.video.fpslimit";
    const string KRenderScale = "opt.video.renderscale";
    const string KPerfOverlay = "opt.video.perfoverlay";

    /// <summary>Interlude OptionWnd.uc discrete 6-step audio scale (0 = Off .. 5 = 100%).</summary>
    public static readonly float[] AudioStepVolumes = { 0f, 0.2f, 0.4f, 0.6f, 0.8f, 1.0f };
    public static readonly string[] AudioStepLabels = { "Off", "20%", "40%", "60%", "80%", "100%" };

    public static readonly string[] DetailLevelLabels = { "High", "Medium", "Low" };
    public static readonly int[] AntiAliasingValues = { 0, 2, 4, 8 };
    public static readonly string[] AntiAliasingLabels = { "Off", "2x MSAA", "4x MSAA", "8x MSAA" };
    public static readonly int[] FpsLimitValues = { -1, 30, 60, 90, 120, 144 };
    public static readonly string[] FpsLimitLabels = { "Unlimited", "30 FPS", "60 FPS", "90 FPS", "120 FPS", "144 FPS" };
    public static readonly float[] RenderScaleValues = { 0.75f, 0.85f, 1.0f, 1.15f, 1.25f };
    public static readonly string[] RenderScaleLabels = { "75%", "85%", "100%", "115%", "125%" };

    public static readonly Vector2Int[] Resolutions =
    {
        new Vector2Int(1024, 768),
        new Vector2Int(1280, 720),
        new Vector2Int(1280, 800),
        new Vector2Int(1280, 1024),
        new Vector2Int(1366, 768),
        new Vector2Int(1440, 900),
        new Vector2Int(1600, 900),
        new Vector2Int(1680, 1050),
        new Vector2Int(1920, 1080),
        new Vector2Int(2560, 1440),
    };

    public static event Action AudioChanged;
    public static event Action VideoChanged;

    public static int VolumeToAudioStep(float volume)
    {
        float clamped = Mathf.Clamp01(volume);
        if (clamped < 0.2f) return 0;
        if (clamped < 0.4f) return 1;
        if (clamped < 0.6f) return 2;
        if (clamped < 0.8f) return 3;
        if (clamped < 1.0f) return 4;
        return 5;
    }

    public static float AudioStepToVolume(int step)
    {
        int clamped = Mathf.Clamp(step, 0, AudioStepVolumes.Length - 1);
        return AudioStepVolumes[clamped];
    }

    public static float PawnClippingRange
    {
        get => InterludeVisibilityOptions.PawnClippingUnits;
        set => InterludeVisibilityOptions.PawnClippingUnits = value;
    }

    public static float TerrainClippingRange
    {
        get => InterludeVisibilityOptions.TerrainClippingUnits;
        set => InterludeVisibilityOptions.TerrainClippingUnits = value;
    }

    public static int RenderCharacterCount
    {
        get => InterludeVisibilityOptions.RenderCharacterCount;
        set => InterludeVisibilityOptions.RenderCharacterCount = value;
    }

    public static int ModelDetail
    {
        get => InterludeVisibilityOptions.ModelDetail;
        set => InterludeVisibilityOptions.ModelDetail = value;
    }

    public static bool HasSavedGraphicsQuality => PlayerPrefs.HasKey(KGfxQuality);

    public static int GraphicsQualityLevelIndex
    {
        get
        {
            int max = Mathf.Max(0, QualitySettings.names.Length - 1);
            return Mathf.Clamp(PlayerPrefs.GetInt(KGfxQuality, QualitySettings.GetQualityLevel()), 0, max);
        }
        set
        {
            int max = Mathf.Max(0, QualitySettings.names.Length - 1);
            int clamped = Mathf.Clamp(value, 0, max);
            PlayerPrefs.SetInt(KGfxQuality, clamped);
            PlayerPrefs.Save();
            GraphicsQualityApplier.ApplyQualityLevel(clamped);
        }
    }

    /// <summary>0 = High (mip 0), 1 = Medium (mip 1), 2 = Low (mip 2).</summary>
    public static int TextureDetail
    {
        get => Mathf.Clamp(PlayerPrefs.GetInt(KTextureDetail, 0), 0, 2);
        set { PlayerPrefs.SetInt(KTextureDetail, Mathf.Clamp(value, 0, 2)); PlayerPrefs.Save(); }
    }

    /// <summary>MSAA sample count: 0 (Off), 2, 4, or 8.</summary>
    public static int AntiAliasing
    {
        get => NormalizeAntiAliasing(PlayerPrefs.GetInt(KAntiAliasing, QualitySettings.antiAliasing));
        set { PlayerPrefs.SetInt(KAntiAliasing, NormalizeAntiAliasing(value)); PlayerPrefs.Save(); }
    }

    public static bool ShadowsEnabled
    {
        get => PlayerPrefs.GetInt(KShadows, 1) == 1;
        set { PlayerPrefs.SetInt(KShadows, value ? 1 : 0); PlayerPrefs.Save(); }
    }

    public static bool TextureFilterEnabled
    {
        get => PlayerPrefs.GetInt(KTextureFilter, 1) == 1;
        set { PlayerPrefs.SetInt(KTextureFilter, value ? 1 : 0); PlayerPrefs.Save(); }
    }

    public static bool LowerDetail
    {
        get => PlayerPrefs.GetInt(KLowerDetail, 0) == 1;
        set { PlayerPrefs.SetInt(KLowerDetail, value ? 1 : 0); PlayerPrefs.Save(); }
    }

    public static bool VSync
    {
        get => PlayerPrefs.GetInt(KVSync, QualitySettings.vSyncCount > 0 ? 1 : 0) == 1;
        set { PlayerPrefs.SetInt(KVSync, value ? 1 : 0); PlayerPrefs.Save(); }
    }

    public static int FpsLimit
    {
        get => PlayerPrefs.GetInt(KFpsLimit, -1);
        set { PlayerPrefs.SetInt(KFpsLimit, value); PlayerPrefs.Save(); }
    }

    public static float RenderScale
    {
        get => Mathf.Clamp(PlayerPrefs.GetFloat(KRenderScale, 1.0f), 0.5f, 1.5f);
        set { PlayerPrefs.SetFloat(KRenderScale, Mathf.Clamp(value, 0.5f, 1.5f)); PlayerPrefs.Save(); }
    }

    public static bool ShowPerfOverlay
    {
        get
        {
            FineageClientPerfService service = FineageClientPerfService.Shared;
            if (service != null)
                return service.OverlayToggle.Visible;
            return PlayerPrefs.GetInt(KPerfOverlay, 0) == 1;
        }
        set
        {
            PlayerPrefs.SetInt(KPerfOverlay, value ? 1 : 0);
            PlayerPrefs.Save();
            ApplyPerfOverlay(value);
        }
    }

    public static float Master
    {
        get => PlayerPrefs.GetFloat(KMaster, 0.5f);
        set { PlayerPrefs.SetFloat(KMaster, Mathf.Clamp01(value)); PlayerPrefs.Save(); ApplyAudio(); }
    }

    public static float Music
    {
        get => PlayerPrefs.GetFloat(KMusic, 0.6f);
        set { PlayerPrefs.SetFloat(KMusic, Mathf.Clamp01(value)); PlayerPrefs.Save(); ApplyAudio(); }
    }

    public static float Sfx
    {
        get => PlayerPrefs.GetFloat(KSfx, 0.8f);
        set { PlayerPrefs.SetFloat(KSfx, Mathf.Clamp01(value)); PlayerPrefs.Save(); ApplyAudio(); }
    }

    public static float Ambient
    {
        get => PlayerPrefs.GetFloat(KAmb, 0.6f);
        set { PlayerPrefs.SetFloat(KAmb, Mathf.Clamp01(value)); PlayerPrefs.Save(); ApplyAudio(); }
    }

    public static float SystemVoice
    {
        get
        {
            if (PlayerPrefs.HasKey(KSystemVoice))
                return Mathf.Clamp01(PlayerPrefs.GetFloat(KSystemVoice, 0.8f));
            return Mathf.Clamp01(PlayerPrefs.GetFloat(KVoice, 0.8f));
        }
        set
        {
            float clamped = Mathf.Clamp01(value);
            PlayerPrefs.SetFloat(KSystemVoice, clamped);
            PlayerPrefs.SetFloat(KVoice, clamped);
            PlayerPrefs.Save();
            ApplyAudio();
        }
    }

    public static float TutorialVoice
    {
        get => Mathf.Clamp01(PlayerPrefs.GetFloat(KTutorialVoice, 0.8f));
        set { PlayerPrefs.SetFloat(KTutorialVoice, Mathf.Clamp01(value)); PlayerPrefs.Save(); ApplyAudio(); }
    }

    /// <summary>Alias for SystemVoice for backward compatibility with existing AudioService callers.</summary>
    public static float Voice
    {
        get => SystemVoice;
        set => SystemVoice = value;
    }

    public static bool Mute
    {
        get => PlayerPrefs.GetInt(KMute, 0) == 1;
        set { PlayerPrefs.SetInt(KMute, value ? 1 : 0); PlayerPrefs.Save(); ApplyAudio(); }
    }

    public static int SavedResolutionWidth => PlayerPrefs.GetInt(KResW, Screen.width);
    public static int SavedResolutionHeight => PlayerPrefs.GetInt(KResH, Screen.height);
    public static bool Fullscreen => PlayerPrefs.GetInt(KFull, Screen.fullScreen ? 1 : 0) == 1;

    public static void ApplyResolution(int w, int h, bool fullscreen)
    {
        PlayerPrefs.SetInt(KResW, w);
        PlayerPrefs.SetInt(KResH, h);
        PlayerPrefs.SetInt(KFull, fullscreen ? 1 : 0);
        PlayerPrefs.Save();
        Screen.SetResolution(w, h, fullscreen ? FullScreenMode.FullScreenWindow : FullScreenMode.Windowed);
    }

    /// <summary>Applies all persisted Video overrides on top of the active Quality/URP tier without restart.</summary>
    public static void ApplyVideoOptions()
    {
        bool lower = LowerDetail;
        int mip = lower ? Mathf.Max(1, TextureDetail) : TextureDetail;
        QualitySettings.globalTextureMipmapLimit = Mathf.Clamp(mip, 0, 2);

        float lodBias = ModelDetail switch
        {
            0 => 1.5f,
            1 => 1.0f,
            _ => 0.65f,
        };
        if (lower)
            lodBias = Mathf.Min(lodBias, 0.6f);
        QualitySettings.lodBias = lodBias;

        QualitySettings.shadows = (!lower && ShadowsEnabled)
            ? UnityEngine.ShadowQuality.All
            : UnityEngine.ShadowQuality.Disable;
        QualitySettings.anisotropicFiltering = (!lower && TextureFilterEnabled)
            ? AnisotropicFiltering.Enable
            : AnisotropicFiltering.Disable;

        int aa = lower ? 0 : AntiAliasing;
        QualitySettings.antiAliasing = aa;

        QualitySettings.vSyncCount = VSync ? 1 : 0;
        Application.targetFrameRate = FpsLimit;

        ApplyUrpOverrides(aa, RenderScale);
        ApplyPerfOverlay(PlayerPrefs.GetInt(KPerfOverlay, 0) == 1);
        VideoChanged?.Invoke();
    }

    static void ApplyUrpOverrides(int aaSamples, float renderScale)
    {
        RenderPipelineAsset active = QualitySettings.renderPipeline ?? GraphicsSettings.currentRenderPipeline;
        if (active is UniversalRenderPipelineAsset urp)
        {
            urp.msaaSampleCount = aaSamples <= 0 ? 1 : aaSamples;
            urp.renderScale = Mathf.Clamp(renderScale, 0.5f, 1.5f);
        }
    }

    public static void ApplyPerfOverlay(bool visible)
    {
        FineageClientPerfService service = FineageClientPerfService.Shared;
        if (service != null)
        {
            service.OverlayToggle.Visible = visible;
            FineageClientPerfOverlayHostRegistry.NotifyRefresh(service.Latest);
        }
    }

    /// <summary>Unified AudioService: FMOD buses + clip channels; master/mute also drives AudioListener.</summary>
    public static void ApplyAudio()
    {
        AudioListener.volume = Mute ? 0f : Master;
        AudioChanged?.Invoke();
    }

    static int NormalizeAntiAliasing(int aa)
    {
        if (aa >= 8) return 8;
        if (aa >= 4) return 4;
        if (aa >= 2) return 2;
        return 0;
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    static void ApplySavedAudio() => ApplyAudio();

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    static void ApplySavedGraphicsQuality()
    {
        GraphicsQualityApplier.ApplyBootGraphicsQuality();
        if (HasAnySavedVideoOverride())
            ApplyVideoOptions();
    }

    static bool HasAnySavedVideoOverride()
    {
        return PlayerPrefs.HasKey(KTextureDetail)
            || PlayerPrefs.HasKey(KAntiAliasing)
            || PlayerPrefs.HasKey(KShadows)
            || PlayerPrefs.HasKey(KTextureFilter)
            || PlayerPrefs.HasKey(KLowerDetail)
            || PlayerPrefs.HasKey(KVSync)
            || PlayerPrefs.HasKey(KFpsLimit)
            || PlayerPrefs.HasKey(KRenderScale)
            || PlayerPrefs.HasKey(KPerfOverlay);
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void ApplySavedResolution()
    {
#if !UNITY_EDITOR
        if (PlayerPrefs.HasKey(KResW))
            Screen.SetResolution(PlayerPrefs.GetInt(KResW), PlayerPrefs.GetInt(KResH),
                PlayerPrefs.GetInt(KFull, 0) == 1 ? FullScreenMode.FullScreenWindow : FullScreenMode.Windowed);
#endif
        if (PlayerPrefs.HasKey(KPerfOverlay))
            ApplyPerfOverlay(PlayerPrefs.GetInt(KPerfOverlay, 0) == 1);
    }
}
