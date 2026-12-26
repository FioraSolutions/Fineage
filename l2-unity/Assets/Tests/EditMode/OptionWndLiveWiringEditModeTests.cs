using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.UIElements;

public class OptionWndLiveWiringEditModeTests
{
    OptionsSnapshot _before;
    bool _hadW;
    bool _hadH;
    bool _hadFull;
    int _resW;
    int _resH;
    bool _full;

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
    }

    [TearDown]
    public void TearDown()
    {
        if (_before != null)
            _before.ApplyAllToSettings(applyScreenResolution: false);
        RestoreInt("opt.res.w", _hadW, _resW);
        RestoreInt("opt.res.h", _hadH, _resH);
        RestoreInt("opt.res.full", _hadFull, _full ? 1 : 0);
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
    public void Live_store_apply_persists_resolution_as_width_and_height()
    {
        var store = new LiveOptionWndStore(new MemoryOptionPreferences());
        OptionWndState state = store.Load();
        List<Vector2Int> choices = OptionWndResolutionCatalog.BuildChoices();
        Assert.Greater(choices.Count, 1);
        int index = state.ResolutionIndex == 0 ? 1 : 0;
        state.ResolutionIndex = index;
        store.Save(state);

        Vector2Int expected = choices[index];
        Assert.AreEqual(expected.x, GameSettings.SavedResolutionWidth);
        Assert.AreEqual(expected.y, GameSettings.SavedResolutionHeight);
        Assert.AreEqual(expected.x, PlayerPrefs.GetInt("opt.res.w"));
        Assert.AreEqual(expected.y, PlayerPrefs.GetInt("opt.res.h"));

        OptionWndState loaded = store.Load();
        Assert.AreEqual(index, loaded.ResolutionIndex);
        Assert.AreEqual(expected.x, loaded.ResolutionWidth);
        Assert.AreEqual(expected.y, loaded.ResolutionHeight);
    }

    [Test]
    public void Saved_resolution_missing_from_choice_list_falls_back_to_closest_mode()
    {
        List<Vector2Int> choices = OptionWndResolutionCatalog.BuildChoices();
        Assert.Greater(choices.Count, 0);
        int index = OptionWndResolutionCatalog.IndexFor(1234, 777, choices);
        Assert.GreaterOrEqual(index, 0);
        Assert.Less(index, choices.Count);
        Vector2Int chosen = choices[index];
        Assert.Greater(chosen.x, 0);
        Assert.Greater(chosen.y, 0);

        int exact = OptionWndResolutionCatalog.IndexFor(choices[0].x, choices[0].y, choices);
        Assert.AreEqual(0, exact);
    }

    [Test]
    public void Live_store_roundtrip_apply_and_cancel_keeps_committed_settings()
    {
        var store = new LiveOptionWndStore(new MemoryOptionPreferences());
        var wnd = new OptionWndController(store);
        OptionWndState opened = wnd.CommittedState.Clone();

        wnd.GetComboBox("TextureBox").SelectIndex(2);
        wnd.Q<OptionWndTickSlider>("EffectVolumeSliderCtrl").SetTick(1);
        wnd.Apply();

        Assert.AreEqual(2, GameSettings.TextureDetail);
        Assert.AreEqual(1, GameSettings.VolumeToAudioStep(GameSettings.Sfx));

        wnd.GetComboBox("TextureBox").SelectIndex(1);
        wnd.Q<OptionWndTickSlider>("EffectVolumeSliderCtrl").SetTick(5);
        wnd.Cancel();

        Assert.AreEqual(2, GameSettings.TextureDetail, "Cancel must not write the unapplied draft");
        Assert.AreEqual(1, GameSettings.VolumeToAudioStep(GameSettings.Sfx));
        Assert.AreEqual(2, store.Load().TextureDetailIndex);

        OptionWndState defaults = OptionWndState.CreateDefault();
        wnd = new OptionWndController(store);
        wnd.ResetToDefaults();
        Assert.AreEqual(defaults.MusicVolumeTick, wnd.DraftState.MusicVolumeTick);
        Assert.AreEqual(1, GameSettings.VolumeToAudioStep(GameSettings.Sfx), "ResetToDefaults stays in the draft until Apply");
        wnd.Cancel();
        Assert.AreNotEqual(-1, opened.TextureDetailIndex);
    }

    [Test]
    public void Fullscreen_toggle_is_present_and_persists_on_macos_capable_path()
    {
        var store = new LiveOptionWndStore(new MemoryOptionPreferences());
        var hostGo = new GameObject("OptionWndLiveHost");
        var settings = ScriptableObject.CreateInstance<PanelSettings>();
        UIDocument doc = hostGo.AddComponent<UIDocument>();
        doc.panelSettings = settings;
        var wnd = new OptionWndController(store);
        doc.rootVisualElement.Add(wnd);
        Toggle fullscreen = wnd.Q<Toggle>("FullscreenBox");
        Assert.IsNotNull(fullscreen, "Fullscreen / Windowed toggle must stay reachable");
        Assert.IsTrue(fullscreen.enabledSelf);

        bool next = !wnd.DraftState.Fullscreen;
        fullscreen.value = next;
        Assert.AreEqual(next, wnd.DraftState.Fullscreen);
        wnd.Apply();
        Assert.AreEqual(next, GameSettings.Fullscreen);
        Assert.AreEqual(next, store.Load().Fullscreen);
        Object.DestroyImmediate(hostGo);
        Object.DestroyImmediate(settings);
    }

    [Test]
    public void Party_loot_and_decline_duels_persist_locally_without_a_server_packet()
    {
        var prefs = new MemoryOptionPreferences();
        var store = new LiveOptionWndStore(prefs);
        OptionWndState state = store.Load();
        state.PartyLootIndex = 3;
        state.DeclineDuels = true;
        store.Save(state);

        OptionWndState loaded = store.Load();
        Assert.AreEqual(3, loaded.PartyLootIndex);
        Assert.IsTrue(loaded.DeclineDuels);
        Assert.AreEqual(3, prefs.GetInt("opt.optionwnd.partyloot", -1));
        Assert.AreEqual(1, prefs.GetInt("opt.optionwnd.declineduels", -1));
    }

    [Test]
    public void Entrypoint_toggle_opens_and_closes_a_single_native_window()
    {
        var host = new VisualElement();
        OptionWndController window = null;
        var state = new OptionsPanelOpenState();

        Assert.IsTrue(OptionWndToggle.Toggle(host, ref window, state));
        Assert.IsNotNull(window);
        Assert.AreEqual(1, host.childCount);
        Assert.IsTrue(window.IsInitialized);
        Assert.AreSame(window, OptionWndToggle.OpenWindow);

        Assert.IsFalse(OptionWndToggle.Toggle(host, ref window, state));
        Assert.AreEqual(0, host.childCount);
        Assert.IsNull(OptionWndToggle.OpenWindow);
    }

    [Test]
    public void Escape_cancels_the_open_native_options_window()
    {
        var host = new VisualElement();
        OptionWndController window = null;
        var state = new OptionsPanelOpenState();
        OptionWndToggle.Toggle(host, ref window, state);
        Assert.IsNotNull(OptionWndToggle.OpenWindow);

        Assert.IsTrue(OptionWndToggle.TryCancelOpen());
        Assert.IsNull(OptionWndToggle.OpenWindow);
        Assert.AreEqual(0, host.childCount);
        Assert.IsFalse(state.IsOpen);
    }

    [Test]
    public void System_menu_and_login_open_native_option_wnd_not_legacy_panel()
    {
        string menu = System.IO.File.ReadAllText(System.IO.Path.Combine(Application.dataPath, "Scripts/UI/Game/SystemMenuWindow.Helpers.cs"));
        string login = System.IO.File.ReadAllText(System.IO.Path.Combine(Application.dataPath, "Scripts/UI/Login/LoginWindow.Menu.cs"));
        StringAssert.Contains("OptionWndToggle.Toggle", menu);
        StringAssert.Contains("OptionWndToggle.Toggle", login);
        StringAssert.DoesNotContain("OptionsPanelToggle", menu);
        StringAssert.DoesNotContain("OptionsPanelToggle", login);
        Assert.IsFalse(System.IO.File.Exists(System.IO.Path.Combine(Application.dataPath, "Scripts/Settings/OptionsPanel.cs")));
    }

    [Test]
    public void Party_loot_labels_match_interlude_sysstrings()
    {
        var wnd = new OptionWndController(new InMemoryOptionWndStore());
        OptionWndComboBox loot = wnd.GetComboBox("LootingBox");
        Assert.AreEqual("Finders Keepers", loot.Choices[0]);
        Assert.AreEqual("Random", loot.Choices[1]);
        Assert.AreEqual("Random including spoil", loot.Choices[2]);
        Assert.AreEqual("By turn", loot.Choices[3]);
        Assert.AreEqual("By turn including spoil", loot.Choices[4]);
    }
}
