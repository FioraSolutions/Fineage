using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using Fineage.Net.Contract;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.UIElements;

/// <summary>
/// #2934 Summon Interface layout.
/// A: PetWnd / SummonedWnd bar textures are authored at width 0 (the uc script sets the width at runtime).
///    The layout used to resolve that 0 to the parent width (256) and, on the GeometryChanged pass after
///    ShowWindow, overwrote the width PetWindow.SetBar had painted. ApplyRect must leave their width alone.
/// B: the "Spiritshot Used" caption is authored 60 px wide without autosize and was clipped by overflow Hidden.
/// Part C (shot consumption values on the wire) is out of scope here.
/// </summary>
public sealed class SummonInterface2934EditModeTests
{
    private const int WolfNpcId = 12077;
    private const int SilhouetteNpcId = 14528;

    private IPanel _panel;
    private PanelSettings _panelSettings;
    private GameObject _hostGo;
    private PetWindow _window;
    private InterludeActionAvailabilityService _availability;
    private Action<string> _prevUiAudio;
    private SysStringTable _prevSysStrings;

    [SetUp]
    public void SetUp()
    {
        InterludeWindowLayout.ResetForEditModeTests();
        _availability = new InterludeActionAvailabilityService();
        ActionAvailabilityPacketServices.Bind(_availability);
        InterludeRequestActionUse.SendTransport = (id, ctrl, shift) => true;
        System.Runtime.CompilerServices.RuntimeHelpers.RunClassConstructor(typeof(AudioPacketServices).TypeHandle);
        _prevUiAudio = UiAudio.PlayUISound;
        UiAudio.PlayUISound = _ => { };
    }

    [TearDown]
    public void TearDown()
    {
        InterludeRequestActionUse.SendTransport = null;
        if (_window != null)
            _window.Reset();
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
        UiAudio.PlayUISound = _prevUiAudio;
        SetSysStringsBinding(_prevSysStrings);
    }

    private static void SetSysStringsBinding(SysStringTable value)
    {
        FieldInfo f = typeof(TablePacketServices).GetField("_sysStrings", BindingFlags.Static | BindingFlags.NonPublic);
        Assert.IsNotNull(f, "TablePacketServices._sysStrings not found");
        f.SetValue(null, value);
    }

    [Test]
    public void Servitor_bars_keep_painted_width_after_show_and_layout_pass_without_second_ApplyInfo()
    {
        BuildLivePetWindow();

        SummonInfoNetMsg silhouette = MakeSummon(3001, SummonKindNet.Servitor, SilhouetteNpcId, "Silhouette", 50);
        _availability.NoteSummon((byte)silhouette.Kind, silhouette.NpcId, silhouette.Dead);
        _window.ApplyInfo(silhouette);
        _window.ShowForTalk();
        ForceLayout();

        VisualElement plate = _panel.visualTree.Q<VisualElement>("SummonedWnd");
        Assert.IsNotNull(plate, "SummonedWnd plate missing");

        // The layout pass that ShowWindow triggers (GeometryChanged -> ApplyRect), replayed explicitly.
        Assert.IsTrue(InterludeWindowLayout.ApplyAtOrigin(plate, "SummonedWnd"));
        ForceLayout();

        // On dev ApplyRect wrote the parent width 256 here (authored width 0 -> parent width).
        AssertBarWidth(plate, "texHP", 125f, "SummonedWnd.texHP after show + layout pass (dev: 256)");
        AssertBarWidth(plate, "texMP", 125f, "SummonedWnd.texMP after show + layout pass (dev: 256)");

        Assert.IsTrue(InterludeWindowLayout.ApplyAtOrigin(plate, "SummonedWnd"));
        ForceLayout();
        AssertBarWidth(plate, "texHP", 125f, "SummonedWnd.texHP after a second layout pass");
        AssertBarWidth(plate, "texMP", 125f, "SummonedWnd.texMP after a second layout pass");
    }

    [Test]
    public void Servitor_half_hp_bar_keeps_proportional_width_after_layout_pass()
    {
        BuildLivePetWindow();

        SummonInfoNetMsg silhouette = MakeSummon(3002, SummonKindNet.Servitor, SilhouetteNpcId, "Silhouette", 50);
        silhouette.Hp = 500;
        _availability.NoteSummon((byte)silhouette.Kind, silhouette.NpcId, silhouette.Dead);
        _window.ApplyInfo(silhouette);
        _window.ShowForTalk();
        ForceLayout();

        VisualElement plate = _panel.visualTree.Q<VisualElement>("SummonedWnd");
        Assert.IsTrue(InterludeWindowLayout.ApplyAtOrigin(plate, "SummonedWnd"));
        ForceLayout();

        AssertBarWidth(plate, "texHP", 62f, "SummonedWnd.texHP at 50% (Mathf.Round(62.5) = 62)");
        AssertBarWidth(plate, "texMP", 125f, "SummonedWnd.texMP at full MP");
    }

    [Test]
    public void Pet_bars_keep_painted_width_after_show_and_layout_pass_without_second_ApplyInfo()
    {
        BuildLivePetWindow();

        SummonInfoNetMsg wolf = MakeSummon(1001, SummonKindNet.Pet, WolfNpcId, "Wolf", 25);
        wolf.ExpLevelStart = 0;
        wolf.ExpLevelEnd = 1000;
        wolf.Exp = 1000;
        wolf.Feed = 100;
        wolf.MaxFeed = 100;
        wolf.Load = 100;
        wolf.MaxLoad = 100;
        _availability.NoteSummon((byte)wolf.Kind, wolf.NpcId, wolf.Dead, mountable: false);
        _window.ApplyInfo(wolf);
        _window.ShowForTalk();
        ForceLayout();

        VisualElement plate = _panel.visualTree.Q<VisualElement>("PetWnd");
        Assert.IsNotNull(plate, "PetWnd plate missing");

        Assert.IsTrue(InterludeWindowLayout.ApplyAtOrigin(plate, "PetWnd"));
        ForceLayout();

        AssertBarWidth(plate, "texHP", 85f, "PetWnd.texHP (NPET_SMALLBARSIZE)");
        AssertBarWidth(plate, "texMP", 85f, "PetWnd.texMP (NPET_SMALLBARSIZE)");
        AssertBarWidth(plate, "texExp", 206f, "PetWnd.texExp (NPET_LARGEBARSIZE)");
        AssertBarWidth(plate, "texFatigue", 206f, "PetWnd.texFatigue (NPET_LARGEBARSIZE)");
        AssertBarWidth(plate, "texWeight", 85f, "PetWnd.texWeight (NPET_SMALLBARSIZE)");
    }

    [Test]
    public void Shot_captions_stay_unclipped_after_repeated_layout_passes()
    {
        BuildLivePetWindow();

        SummonInfoNetMsg silhouette = MakeSummon(3003, SummonKindNet.Servitor, SilhouetteNpcId, "Silhouette", 50);
        _availability.NoteSummon((byte)silhouette.Kind, silhouette.NpcId, silhouette.Dead);
        _window.ApplyInfo(silhouette);
        _window.ShowForTalk();
        ForceLayout();

        VisualElement servitor = _panel.visualTree.Q<VisualElement>("SummonedWnd");
        VisualElement pet = _panel.visualTree.Q<VisualElement>("PetWnd");
        Assert.IsNotNull(servitor, "SummonedWnd plate missing");
        Assert.IsNotNull(pet, "PetWnd plate missing");

        foreach (var (plate, layout) in new[] { (servitor, "SummonedWnd"), (pet, "PetWnd") })
        {
            Assert.IsTrue(InterludeWindowLayout.ApplyAtOrigin(plate, layout));
            ForceLayout();
            AssertCaptionUnclipped(plate, layout, "txtHeadSoulShotCosume");
            AssertCaptionUnclipped(plate, layout, "txtHeadSpiritShotConsume");

            // A second layout pass runs ApplyRect again, which sets overflow Hidden on non-autosize controls.
            Assert.IsTrue(InterludeWindowLayout.ApplyAtOrigin(plate, layout));
            ForceLayout();
            AssertCaptionUnclipped(plate, layout, "txtHeadSoulShotCosume");
            AssertCaptionUnclipped(plate, layout, "txtHeadSpiritShotConsume");
        }
    }

    private static void AssertCaptionUnclipped(VisualElement plate, string layout, string name)
    {
        VisualElement caption = plate.Q<VisualElement>(name);
        Assert.IsNotNull(caption, layout + "." + name + " missing");
        Assert.AreEqual(Overflow.Visible, caption.style.overflow.value,
            layout + "." + name + " must draw past its authored 60 px box (overflow Visible)");
        Assert.AreEqual(WhiteSpace.NoWrap, caption.style.whiteSpace.value,
            layout + "." + name + " must stay on one line");
        // The inactive plate is display:none (resolved width 0), so check the inline width the layout wrote.
        Assert.AreEqual(60f, caption.style.width.value.value, 0.01f,
            layout + "." + name + " keeps its authored xdat width 60");
    }

    private static void AssertBarWidth(VisualElement plate, string name, float expected, string context)
    {
        VisualElement bar = plate.Q<VisualElement>(name);
        Assert.IsNotNull(bar, name + " missing");
        Assert.AreEqual(expected, bar.style.width.value.value, 0.01f, context + ": inline style width");
        Assert.AreEqual(expected, bar.resolvedStyle.width, 0.5f, context + ": resolved width");
    }

    private void BuildLivePetWindow()
    {
        Type panelType = typeof(IPanel).Assembly.GetType("UnityEngine.UIElements.Panel");
        Assert.IsNotNull(panelType, "UI Toolkit Panel type not found");
        MethodInfo createEditorPanel = panelType.GetMethod("CreateEditorPanel",
            BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic);
        Assert.IsNotNull(createEditorPanel, "Panel.CreateEditorPanel not found");

        _panelSettings = ScriptableObject.CreateInstance<PanelSettings>();
        ThemeStyleSheet theme = AssetDatabase.LoadAssetAtPath<ThemeStyleSheet>(
            "Assets/Resources/Unity/UI Toolkit/UnityDefaultRuntimeTheme.tss");
        Assert.IsNotNull(theme, "UnityDefaultRuntimeTheme.tss missing");
        _panelSettings.themeStyleSheet = theme;
        _panel = (IPanel)createEditorPanel.Invoke(null, new object[] { _panelSettings });
        _panel.visualTree.style.width = 1024f;
        _panel.visualTree.style.height = 768f;

        StyleSheet sheet = AssetDatabase.LoadAssetAtPath<StyleSheet>("Assets/Resources/Data/UI/_Elements/L2StyleSheet.uss");
        if (sheet != null && !_panel.visualTree.styleSheets.Contains(sheet))
            _panel.visualTree.styleSheets.Add(sheet);

        _hostGo = new GameObject("TestPetWindow2934");
        _window = _hostGo.AddComponent<PetWindow>();

        _prevSysStrings = TablePacketServices.SysStrings;
        var sysStrings = new SysStringTable();
        sysStrings.Initialize();
        TablePacketServices.Bind(sysStrings: sysStrings);
        MethodInfo loadAssets = typeof(PetWindow).GetMethod("LoadAssets", BindingFlags.Instance | BindingFlags.NonPublic);
        MethodInfo buildWindow = typeof(PetWindow).GetMethod("BuildWindow", BindingFlags.Instance | BindingFlags.NonPublic);
        Assert.IsNotNull(loadAssets, "PetWindow.LoadAssets not found");
        Assert.IsNotNull(buildWindow, "PetWindow.BuildWindow not found");
        loadAssets.Invoke(_window, null);
        var routine = (IEnumerator)buildWindow.Invoke(_window, new object[] { _panel.visualTree });
        while (routine != null && routine.MoveNext()) { }

        FieldInfo moField = typeof(L2Window).GetField("_mouseOverDetection", BindingFlags.Instance | BindingFlags.NonPublic);
        FieldInfo winEleField = typeof(L2Window).GetField("_windowEle", BindingFlags.Instance | BindingFlags.NonPublic);
        if (moField != null && moField.GetValue(_window) is MouseOverDetectionManipulator mo)
        {
            (winEleField?.GetValue(_window) as VisualElement)?.RemoveManipulator(mo);
            moField.SetValue(_window, null);
        }
        ForceLayout();
    }

    private void ForceLayout()
    {
        const BindingFlags flags = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
        _panel.GetType().GetMethod("ApplyStyles", flags)?.Invoke(_panel, null);
        _panel.GetType().GetMethod("ValidateLayout", flags)?.Invoke(_panel, null);
    }

    private static SummonInfoNetMsg MakeSummon(
        int objectId,
        SummonKindNet kind,
        int npcId,
        string name,
        int level) =>
        new SummonInfoNetMsg
        {
            ObjectId = objectId,
            Kind = kind,
            NpcId = npcId,
            Name = name,
            Level = level,
            Hp = 1000,
            MaxHp = 1000,
            Mp = 500,
            MaxMp = 500,
        };
}
