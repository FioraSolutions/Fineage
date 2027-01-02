using System;
using System.Collections;
using System.Reflection;
using Fineage.Net.Contract;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.UIElements;

/// <summary>
/// #3005: PetWnd / SummonedWnd close and minimize buttons are wired per layout plate (not PetWndHost.Q).
/// Closing or minimizing only hides the control window; SummonInfo updates must not reopen it until ShowForTalk.
/// </summary>
public sealed class SummonPetWndChrome3005EditModeTests
{
    const int WolfNpcId = 12077;
    const int SilhouetteNpcId = 14528;

    IPanel _panel;
    PanelSettings _panelSettings;
    GameObject _hostGo;
    PetWindow _window;
    InterludeActionAvailabilityService _availability;
    SysStringTable _prevSysStrings;

    [SetUp]
    public void SetUp()
    {
        InterludeWindowLayout.ResetForEditModeTests();
        _availability = new InterludeActionAvailabilityService();
        ActionAvailabilityPacketServices.Bind(_availability);
        System.Runtime.CompilerServices.RuntimeHelpers.RunClassConstructor(typeof(AudioPacketServices).TypeHandle);
    }

    [TearDown]
    public void TearDown()
    {
        _window?.Reset();
        if (_hostGo != null)
            UnityEngine.Object.DestroyImmediate(_hostGo);
        _hostGo = null;
        _window = null;
        if (_panel != null)
        {
            _panel.visualTree.Clear();
            (_panel as IDisposable)?.Dispose();
            _panel = null;
        }
        if (_panelSettings != null)
        {
            UnityEngine.Object.DestroyImmediate(_panelSettings);
            _panelSettings = null;
        }
        _availability?.Reset();
        ActionAvailabilityPacketServices.Unbind();
        PetWindowPacketServices.Bind(null);
        TablePacketServices.Bind(sysStrings: _prevSysStrings);
    }

    [Test]
    public void Layout_plates_title_chrome_uses_il_native_classes_and_picks_close_button()
    {
        BuildLivePetWindow();
        foreach (string plateName in new[] { "PetWnd", "SummonedWnd" })
        {
            VisualElement plate = _panel.visualTree.Q<VisualElement>(plateName);
            Assert.IsNotNull(plate, plateName);
            VisualElement titleBar = plate.Q(InterludeWindowTitleChrome.TitleBarName);
            Assert.IsNotNull(titleBar, plateName + " title bar");
            Assert.IsTrue(titleBar.ClassListContains(InterludeWindowTitleChrome.TitleBarNativeClass),
                plateName + " title bar must use il-native-interlude-title-bar");

            Button close = plate.Q<Button>(InterludeWindowTitleChrome.CloseButtonName);
            Button mini = plate.Q<Button>(InterludeWindowTitleChrome.MinimizeButtonName);
            Assert.IsTrue(close.ClassListContains(InterludeWindowTitleChrome.CloseButtonNativeClass));
            Assert.IsTrue(mini.ClassListContains(InterludeWindowTitleChrome.MinimizeButtonNativeClass));
            Assert.AreEqual(DisplayStyle.Flex, close.resolvedStyle.display,
                plateName + " close button must be visible for hits");
            Assert.AreEqual(DisplayStyle.Flex, mini.resolvedStyle.display,
                plateName + " minimize button must be visible for hits");
        }
    }

    [Test]
    public void SummonedWnd_close_hides_window_and_summon_info_does_not_reopen()
    {
        BuildLivePetWindow();
        SummonInfoNetMsg servitor = MakeSummon(9001, SummonKindNet.Servitor, SilhouetteNpcId, "Silhouette", 40);
        _availability.NoteSummon((byte)servitor.Kind, servitor.NpcId, servitor.Dead);
        _window.ApplyInfo(servitor);
        _window.ShowForTalk();
        ForceLayout();

        VisualElement plate = _panel.visualTree.Q<VisualElement>("SummonedWnd");
        Button close = plate.Q<Button>(InterludeWindowTitleChrome.CloseButtonName);
        Assert.IsNotNull(close, "SummonedWnd close button must exist on the servitor plate");
        ClickButton(close);

        Assert.IsFalse(_window.IsWindowVisible, "SummonedWnd close must hide the control window");
        AssertDismissedFlag();

        SummonInfoNetMsg hurt = MakeSummon(9001, SummonKindNet.Servitor, SilhouetteNpcId, "Silhouette", 40);
        hurt.Hp = 200;
        _window.ApplyInfo(hurt);
        ForceLayout();
        Assert.IsFalse(_window.IsWindowVisible, "SummonInfo HP update must not reopen a user-closed control window");
    }

    [Test]
    public void PetWnd_close_hides_window_and_summon_info_does_not_reopen()
    {
        BuildLivePetWindow();
        SummonInfoNetMsg pet = MakeSummon(9002, SummonKindNet.Pet, WolfNpcId, "Wolf", 30);
        _availability.NoteSummon((byte)pet.Kind, pet.NpcId, pet.Dead);
        _window.ApplyInfo(pet);
        _window.ShowForTalk();
        ForceLayout();

        VisualElement plate = _panel.visualTree.Q<VisualElement>("PetWnd");
        Button close = plate.Q<Button>(InterludeWindowTitleChrome.CloseButtonName);
        Assert.IsNotNull(close, "PetWnd close button must exist on the pet plate");
        ClickButton(close);

        Assert.IsFalse(_window.IsWindowVisible);
        AssertDismissedFlag();

        pet.Mp = 10;
        _window.ApplyInfo(pet);
        Assert.IsFalse(_window.IsWindowVisible, "SummonInfo MP update must not reopen a user-closed PetWnd");
    }

    [Test]
    public void SummonedWnd_minimize_hides_until_ShowForTalk_after_resummon()
    {
        BuildLivePetWindow();
        SummonInfoNetMsg servitor = MakeSummon(9003, SummonKindNet.Servitor, SilhouetteNpcId, "Silhouette", 50);
        _availability.NoteSummon((byte)servitor.Kind, servitor.NpcId, servitor.Dead);
        _window.ApplyInfo(servitor);
        _window.ShowForTalk();
        ForceLayout();

        VisualElement plate = _panel.visualTree.Q<VisualElement>("SummonedWnd");
        Button mini = plate.Q<Button>(InterludeWindowTitleChrome.MinimizeButtonName);
        Assert.IsNotNull(mini);
        ClickButton(mini);
        Assert.IsFalse(_window.IsWindowVisible);
        AssertDismissedFlag();
        Assert.IsTrue(_window.IsMinimized, "SummonedWnd minimize must show the tray icon");
        Assert.IsNotNull(_window.MinimizedIconElement);
        Assert.AreEqual(DisplayStyle.Flex, _window.MinimizedIconElement.style.display.value);

        _window.ApplyInfo(servitor);
        Assert.IsFalse(_window.IsWindowVisible, "SummonInfo must not restore a minimized control window");

        _window.ApplyGone(new SummonGoneNetMsg { ObjectId = servitor.ObjectId, Kind = servitor.Kind });
        SummonInfoNetMsg again = MakeSummon(9004, SummonKindNet.Servitor, SilhouetteNpcId, "Silhouette", 50);
        _availability.NoteSummon((byte)again.Kind, again.NpcId, again.Dead);
        _window.ApplyInfo(again);
        Assert.IsFalse(_window.IsWindowVisible, "New summon info alone must not open the control window");

        _window.ShowForTalk();
        Assert.IsTrue(_window.IsWindowVisible, "Talk to own summon must reopen the control window");
        Assert.IsFalse(ReadDismissedFlag(), "ShowForTalk clears the dismissed flag");
    }

    [Test]
    public void PetWnd_close_on_pet_plate_works_while_servitor_plate_is_hidden()
    {
        BuildLivePetWindow();
        SummonInfoNetMsg pet = MakeSummon(9005, SummonKindNet.Pet, WolfNpcId, "Wolf", 25);
        _availability.NoteSummon((byte)pet.Kind, pet.NpcId, pet.Dead);
        _window.ApplyInfo(pet);
        _window.ShowForTalk();

        VisualElement servitorPlate = _panel.visualTree.Q<VisualElement>("SummonedWnd");
        Assert.AreEqual(DisplayStyle.None, servitorPlate.style.display.value);

        Button close = _panel.visualTree.Q<VisualElement>("PetWnd")
            .Q<Button>(InterludeWindowTitleChrome.CloseButtonName);
        ClickButton(close);
        Assert.IsFalse(_window.IsWindowVisible);
    }

    void AssertDismissedFlag()
    {
        Assert.IsTrue(ReadDismissedFlag(), "close/minimize must set the user-dismissed flag");
    }

    bool ReadDismissedFlag()
    {
        FieldInfo f = typeof(PetWindow).GetField("_controlWindowDismissedByUser",
            BindingFlags.Instance | BindingFlags.NonPublic);
        Assert.IsNotNull(f, "PetWindow._controlWindowDismissedByUser missing");
        return (bool)f.GetValue(_window);
    }

    static SummonInfoNetMsg MakeSummon(int id, SummonKindNet kind, int npcId, string name, int level, bool dead = false)
    {
        return new SummonInfoNetMsg
        {
            ObjectId = id,
            Kind = kind,
            NpcId = npcId,
            Name = name,
            Level = level,
            Dead = dead,
            Hp = 500,
            MaxHp = 500,
            Mp = 200,
            MaxMp = 200,
        };
    }

    void BuildLivePetWindow()
    {
        Type panelType = typeof(IPanel).Assembly.GetType("UnityEngine.UIElements.Panel");
        MethodInfo createEditorPanel = panelType.GetMethod("CreateEditorPanel",
            BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic);
        _panelSettings = ScriptableObject.CreateInstance<PanelSettings>();
        ThemeStyleSheet theme = AssetDatabase.LoadAssetAtPath<ThemeStyleSheet>(
            "Assets/Resources/Unity/UI Toolkit/UnityDefaultRuntimeTheme.tss");
        _panelSettings.themeStyleSheet = theme;
        _panel = (IPanel)createEditorPanel.Invoke(null, new object[] { _panelSettings });
        _panel.visualTree.style.width = 1024f;
        _panel.visualTree.style.height = 768f;

        StyleSheet sheet = AssetDatabase.LoadAssetAtPath<StyleSheet>("Assets/Resources/Data/UI/_Elements/L2StyleSheet.uss");
        if (sheet != null && !_panel.visualTree.styleSheets.Contains(sheet))
            _panel.visualTree.styleSheets.Add(sheet);

        _hostGo = new GameObject("TestPetWindow3005");
        _window = _hostGo.AddComponent<PetWindow>();

        _prevSysStrings = TablePacketServices.SysStrings;
        var sysStrings = new SysStringTable();
        sysStrings.Initialize();
        TablePacketServices.Bind(sysStrings: sysStrings);

        MethodInfo loadAssets = typeof(PetWindow).GetMethod("LoadAssets", BindingFlags.Instance | BindingFlags.NonPublic);
        MethodInfo buildWindow = typeof(PetWindow).GetMethod("BuildWindow", BindingFlags.Instance | BindingFlags.NonPublic);
        loadAssets.Invoke(_window, null);
        var routine = (IEnumerator)buildWindow.Invoke(_window, new object[] { _panel.visualTree });
        while (routine != null && routine.MoveNext()) { }

        PetWindowPacketServices.Bind(_window);
        ForceLayout();
    }

    void ClickButton(Button button)
    {
        Assert.IsNotNull(button);
        ForceLayout();
        Vector2 center = button.worldBound.center;
        VisualElement picked = _panel.Pick(center);
        Assert.IsNotNull(picked, "panel.Pick must hit the title chrome button");
        using (var down = PointerDownEvent.GetPooled(new UnityEngine.Event { type = EventType.MouseDown, button = 0, mousePosition = center }))
        {
            down.target = picked;
            picked.SendEvent(down);
        }
        using (var up = PointerUpEvent.GetPooled(new UnityEngine.Event { type = EventType.MouseUp, button = 0, mousePosition = center }))
        {
            up.target = picked;
            picked.SendEvent(up);
        }
        using (var click = ClickEvent.GetPooled(new UnityEngine.Event { type = EventType.MouseDown, button = 0, mousePosition = center }))
        {
            click.target = picked;
            picked.SendEvent(click);
        }
    }

    void ForceLayout()
    {
        const BindingFlags flags = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
        _panel.GetType().GetMethod("ApplyStyles", flags)?.Invoke(_panel, null);
        _panel.GetType().GetMethod("ValidateLayout", flags)?.Invoke(_panel, null);
    }
}