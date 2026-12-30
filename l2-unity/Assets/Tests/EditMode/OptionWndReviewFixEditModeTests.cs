using System;
using System.Collections.Generic;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.UIElements;

public class OptionWndReviewFixEditModeTests
{
    OptionsSnapshot _before;
    int _resW;
    int _resH;
    bool _full;
    bool _hadW;
    bool _hadH;
    bool _hadFull;
    int _fps;
    float _scale;
    bool _vsync;
    int _quality;

    [SetUp]
    public void SetUp()
    {
        _before = OptionsSnapshot.CaptureCurrent();
        _hadW = PlayerPrefs.HasKey("opt.res.w");
        _hadH = PlayerPrefs.HasKey("opt.res.h");
        _hadFull = PlayerPrefs.HasKey("opt.res.full");
        _resW = PlayerPrefs.GetInt("opt.res.w", Screen.width);
        _resH = PlayerPrefs.GetInt("opt.res.h", Screen.height);
        _full = PlayerPrefs.GetInt("opt.res.full", 0) == 1;
        _fps = GameSettings.FpsLimit;
        _scale = GameSettings.RenderScale;
        _vsync = GameSettings.VSync;
        _quality = GameSettings.GraphicsQualityLevelIndex;
    }

    [TearDown]
    public void TearDown()
    {
        if (_before != null)
            _before.ApplyAllToSettings(applyScreenResolution: false);
        RestoreInt("opt.res.w", _hadW, _resW);
        RestoreInt("opt.res.h", _hadH, _resH);
        RestoreInt("opt.res.full", _hadFull, _full ? 1 : 0);
        GameSettings.FpsLimit = _fps;
        GameSettings.RenderScale = _scale;
        GameSettings.VSync = _vsync;
        GameSettings.GraphicsQualityLevelIndex = _quality;
        PlayerPrefs.Save();
    }

    static void RestoreInt(string key, bool had, int value)
    {
        if (had)
            PlayerPrefs.SetInt(key, value);
        else
            PlayerPrefs.DeleteKey(key);
    }

    [Test]
    public void Detail_level_index_zero_is_high_not_low()
    {
        Assert.AreEqual("High", GameSettings.DetailLevelLabels[0]);
        Assert.AreEqual("Low", GameSettings.DetailLevelLabels[GameSettings.DetailLevelLabels.Length - 1]);
    }

    [Test]
    public void Volume_only_save_keeps_unlisted_custom_resolution()
    {
        PlayerPrefs.SetInt("opt.res.w", 1234);
        PlayerPrefs.SetInt("opt.res.h", 777);
        PlayerPrefs.Save();

        var prefs = new MemoryOptionPreferences();
        var store = new LiveOptionWndStore(prefs);
        OptionWndState state = store.Load();
        state.SfxVolumeTick = state.SfxVolumeTick == 0 ? 1 : 0;
        store.Save(state);

        Assert.AreEqual(1234, PlayerPrefs.GetInt("opt.res.w"));
        Assert.AreEqual(777, PlayerPrefs.GetInt("opt.res.h"));
        Assert.AreEqual(1234, GameSettings.SavedResolutionWidth);
        Assert.AreEqual(777, GameSettings.SavedResolutionHeight);
    }

    [Test]
    public void Escape_key_and_escape_handler_in_same_frame_close_only_options()
    {
        var hostGo = new GameObject("OptionWndEscapeHost");
        var settings = ScriptableObject.CreateInstance<PanelSettings>();
        UIDocument doc = hostGo.AddComponent<UIDocument>();
        doc.panelSettings = settings;
        OptionWndController window = null;
        var state = new OptionsPanelOpenState();
        OptionWndToggle.Toggle(doc.rootVisualElement, ref window, state);
        Assert.IsNotNull(OptionWndToggle.OpenWindow);

        using (KeyDownEvent evt = KeyDownEvent.GetPooled(default(char), KeyCode.Escape, EventModifiers.None))
        {
            evt.target = window;
            window.SendEvent(evt);
        }

        Assert.IsNull(OptionWndToggle.OpenWindow, "Escape key should close Options");
        Assert.IsTrue(OptionWndToggle.EscapeClosedThisFrame, "Escape close must mark this frame");

        bool continuedPastOptions = !OptionWndToggle.EscapeClosedThisFrame && !OptionWndToggle.TryCancelOpen();
        Assert.IsFalse(continuedPastOptions);

        UnityEngine.Object.DestroyImmediate(hostGo);
        UnityEngine.Object.DestroyImmediate(settings);
    }

    [Test]
    public void External_detach_clears_open_state_so_next_click_opens_again()
    {
        var hostGo = new GameObject("OptionWndDetachHost");
        var settings = ScriptableObject.CreateInstance<PanelSettings>();
        UIDocument doc = hostGo.AddComponent<UIDocument>();
        doc.panelSettings = settings;
        VisualElement host = doc.rootVisualElement;
        OptionWndController window = null;
        var state = new OptionsPanelOpenState();
        Assert.IsTrue(OptionWndToggle.Toggle(host, ref window, state));
        Assert.AreEqual(1, host.childCount);

        window.RemoveFromHierarchy();
        Assert.IsFalse(state.IsOpen);
        Assert.IsNull(OptionWndToggle.OpenWindow);

        Assert.IsTrue(OptionWndToggle.Toggle(host, ref window, state));
        Assert.AreEqual(1, host.childCount);
        Assert.IsNotNull(OptionWndToggle.OpenWindow);
        window.Cancel();
        UnityEngine.Object.DestroyImmediate(hostGo);
        UnityEngine.Object.DestroyImmediate(settings);
    }

    [Test]
    public void Locale_change_reapplies_option_labels()
    {
        var wnd = new OptionWndController(new InMemoryOptionWndStore());
        Label title = wnd.Q<Label>("TitleLabel");
        Assert.IsNotNull(title);
        string localized = title.text;
        title.text = "changed";

        FieldInfo field = typeof(L10n).GetField("LocaleChanged", BindingFlags.Static | BindingFlags.NonPublic);
        Assert.IsNotNull(field, "LocaleChanged backing field");
        Action changed = field.GetValue(null) as Action;
        Assert.IsNotNull(changed, "OptionWnd should subscribe to LocaleChanged");
        changed.Invoke();

        Assert.AreEqual(localized, title.text);
    }

    [Test]
    public void Live_volume_preview_applies_immediately_and_cancel_reverts()
    {
        var prefs = new MemoryOptionPreferences();
        var store = new LiveOptionWndStore(prefs);
        var hostGo = new GameObject("OptionWndAudioHost");
        var settings = ScriptableObject.CreateInstance<PanelSettings>();
        UIDocument doc = hostGo.AddComponent<UIDocument>();
        doc.panelSettings = settings;
        var wnd = new OptionWndController(store);
        doc.rootVisualElement.Add(wnd);

        int committed = GameSettings.VolumeToAudioStep(GameSettings.Sfx);
        int preview = committed == 0 ? 2 : 0;
        wnd.Q<OptionWndTickSlider>("EffectVolumeSliderCtrl").SetTick(preview);
        Assert.AreEqual(preview, GameSettings.VolumeToAudioStep(GameSettings.Sfx), "Volume should preview immediately");

        wnd.Cancel();
        Assert.AreEqual(committed, GameSettings.VolumeToAudioStep(GameSettings.Sfx), "Cancel should restore last applied volume");

        UnityEngine.Object.DestroyImmediate(hostGo);
        UnityEngine.Object.DestroyImmediate(settings);
    }

    [Test]
    public void Initialize_resets_legacy_custom_settings()
    {
        GameSettings.FpsLimit = 30;
        GameSettings.RenderScale = 0.75f;
        GameSettings.VSync = true;
        OptionWndController.ResetLegacyCustomSettings();
        Assert.AreEqual(30, GameSettings.FpsLimit, "Initialize must not reset the FPS limit");
        Assert.AreEqual(1f, GameSettings.RenderScale, 0.001f);
        Assert.IsFalse(GameSettings.VSync);
    }

    [Test]
    public void Resolution_choices_do_not_exceed_display()
    {
        List<Vector2Int> choices = OptionWndResolutionCatalog.BuildChoices();
        int maxW = Screen.currentResolution.width;
        int maxH = Screen.currentResolution.height;
        Resolution[] screen = Screen.resolutions;
        if (screen != null)
        {
            for (int i = 0; i < screen.Length; i++)
            {
                if (screen[i].width > maxW) maxW = screen[i].width;
                if (screen[i].height > maxH) maxH = screen[i].height;
            }
        }
        if (maxW <= 0 || maxH <= 0)
            Assert.Ignore("Display size unavailable");
        for (int i = 0; i < choices.Count; i++)
        {
            Assert.LessOrEqual(choices[i].x, maxW);
            Assert.LessOrEqual(choices[i].y, maxH);
        }
    }

    [Test]
    public void Initialize_click_leaves_fps_limit_alone()
    {
        var hostGo = new GameObject("OptionWndInitHost");
        var settings = ScriptableObject.CreateInstance<PanelSettings>();
        UIDocument doc = hostGo.AddComponent<UIDocument>();
        doc.panelSettings = settings;
        var wnd = new OptionWndController(new LiveOptionWndStore(new MemoryOptionPreferences()));
        doc.rootVisualElement.Add(wnd);
        wnd.SelectTab(OptionWndTab.Game);

        GameSettings.FpsLimit = 30;
        Button init = wnd.Q<Button>("WindowInitBtn");
        Assert.IsNotNull(init);
        using (ClickEvent evt = ClickEvent.GetPooled())
        {
            evt.target = init;
            init.SendEvent(evt);
        }
        Assert.AreEqual(30, GameSettings.FpsLimit);

        UnityEngine.Object.DestroyImmediate(hostGo);
        UnityEngine.Object.DestroyImmediate(settings);
    }

    [Test]
    public void Fps_limit_survives_apply_and_reopening_option_wnd()
    {
        var prefs = new MemoryOptionPreferences();
        var store = new LiveOptionWndStore(prefs);
        var wnd = new OptionWndController(store);
        OptionWndComboBox refresh = wnd.GetComboBox("RefreshRateBox");
        Assert.IsNotNull(refresh);
        Assert.AreEqual(GameSettings.FpsLimitLabels.Length, refresh.Choices.Count);
        Assert.AreEqual("30 FPS", refresh.Choices[1]);

        refresh.SelectIndex(1);
        wnd.Apply();
        Assert.AreEqual(30, GameSettings.FpsLimit);

        var reopened = new OptionWndController(new LiveOptionWndStore(prefs));
        Assert.AreEqual(1, reopened.DraftState.RefreshRateIndex);
        Assert.AreEqual(30, GameSettings.FpsLimit);
    }
}
