using System.Reflection;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.UIElements;

/// <summary>#2272 PR B: Interlude ZoneTitleWnd layout (fontdeco, measured text width, 4000 ms timer).</summary>
public sealed class ZoneTitlePrBEditModeTests
{
    const string PanelSettingsPath = "Data/UI/_Elements/Lineage2";
    const int StartZoneNameX = 100;
    const int StartZoneNameY = 80;

    MemoryOptionPreferences _prefs;

    [SetUp]
    public void SetUp()
    {
        _prefs = new MemoryOptionPreferences();
        AppliedGameOptions.SetTestPreferences(_prefs);
        _prefs.SetInt(AppliedGameOptions.ShowRegionKey, 1);
        WorldTransitionOverlay.ResetForEditModeTests();
    }

    [TearDown]
    public void TearDown()
    {
        WorldTransitionOverlay.ResetForEditModeTests();
        AppliedGameOptions.ClearTestPreferences();
    }

    [Test]
    public void Short_zone_name_layout_matches_interlude_formula()
    {
        RunLayoutCase("Gludin", 1024f, 768f, 1f);
    }

    [Test]
    public void Long_zone_name_layout_matches_interlude_formula()
    {
        RunLayoutCase("Town of Schuttgart", 1920f, 1080f, 1f);
    }

    [Test]
    public void Layout_respects_ui_panel_scale_not_equal_to_one()
    {
        RunLayoutCase("Talking Island Village", 1280f, 720f, 1.25f);
    }

    [Test]
    public void Second_zone_during_first_four_seconds_restarts_title()
    {
        ZoneTransitionHarness harness = CreateHarness(1280f, 720f, 1f);
        try
        {
            Vector3 tiVillageUnity = VectorUtils.ConvertPosToUnity(new Vector3(-84000f, 243000f, -3400f));
            Vector3 giranUnity = VectorUtils.ConvertPosToUnity(new Vector3(83000f, 148000f, -3400f));
            harness.Service.SampleAtUnityPositionForTest(tiVillageUnity);
            Assert.AreEqual("Talking Island Village", harness.Overlay.TextZoneNameFrontForTest.text);
            harness.Overlay.Pump(1f);
            Assert.IsTrue(harness.Overlay.IsPresentationActive);

            harness.Service.SampleAtUnityPositionForTest(giranUnity);
            Assert.AreEqual("Giran Castle Town", harness.Overlay.TextZoneNameFrontForTest.text);
            Assert.IsTrue(harness.Overlay.IsPresentationActive);
            harness.Overlay.Pump(3.9f);
            Assert.IsTrue(harness.Overlay.IsPresentationActive, "timer restarts on zone change");
            harness.Overlay.Pump(0.2f);
            Assert.IsFalse(harness.Overlay.IsPresentationActive);
        }
        finally
        {
            harness.Dispose();
        }
    }

    static void RunLayoutPass(VisualElement element)
    {
        Assert.IsNotNull(element.panel);
        const BindingFlags flags = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
        object panel = element.panel;
        MethodInfo method = panel.GetType().GetMethod("ValidateLayout", flags);
        Assert.IsNotNull(method, "Panel.ValidateLayout");
        method.Invoke(panel, null);
    }

    void RunLayoutCase(string zoneName, float screenW, float screenH, float panelScale)
    {
        ZoneTransitionHarness harness = CreateHarness(screenW, screenH, panelScale);
        try
        {
            harness.Overlay.QueuePresentation(zoneName);
            harness.Overlay.Pump(0f);
            Assert.IsTrue(harness.Overlay.IsPresentationActive);

            VisualElement root = harness.Overlay.ZoneTitleRootForTest;
            RunLayoutPass(root);
            Label front = harness.Overlay.TextZoneNameFrontForTest;
            Label back = harness.Overlay.TextZoneNameBackForTest;
            VisualElement deco = harness.Overlay.TexZoneTitleFontDecoForTest;

            Assert.AreEqual(zoneName, front.text);
            Assert.AreEqual(zoneName, back.text);
            Assert.AreEqual(new Color32(0xF0, 0xF0, 0xDC, 0xFF), (Color32)front.resolvedStyle.color);
            Assert.AreEqual(new Color32(0x00, 0x00, 0x00, 0xFF), (Color32)back.resolvedStyle.color);

            float textWidth = front.MeasureTextSize(
                zoneName,
                0f,
                VisualElement.MeasureMode.Undefined,
                0f,
                VisualElement.MeasureMode.Undefined).x;

            float expectedLeft = screenW * 0.5f - textWidth * 0.5f - StartZoneNameX;
            float expectedTop = screenH * 0.2f - StartZoneNameY;
            float expectedWidth = Mathf.Ceil(textWidth) + StartZoneNameX;

            Assert.AreEqual(200f, root.layout.height, 0.5f);
            Assert.AreEqual(expectedWidth, root.layout.width, 1.5f);
            Assert.AreEqual(expectedLeft, root.layout.x, 1.5f);
            Assert.AreEqual(expectedTop, root.layout.y, 1.5f);

            Assert.AreEqual(256f, deco.layout.width, 0.5f);
            Assert.AreEqual(256f, deco.layout.height, 0.5f);
            Assert.AreEqual(100f, front.layout.x, 0.5f);
            Assert.AreEqual(80f + 4f, front.layout.y, 0.5f);
            Assert.AreEqual(103f, back.layout.x, 0.5f);
            Assert.AreEqual(83f + 4f, back.layout.y, 0.5f);
        }
        finally
        {
            harness.Dispose();
        }
    }

    static ZoneTransitionHarness CreateHarness(float screenWidth, float screenHeight, float panelScale)
    {
        var hudGo = new GameObject("L2GameUI");
        var worldGo = new GameObject("World");
        var hudDoc = hudGo.AddComponent<UIDocument>();
        PanelSettings settings = Object.Instantiate(Resources.Load<PanelSettings>(PanelSettingsPath));
        settings.scaleMode = PanelScaleMode.ConstantPixelSize;
        settings.scale = panelScale;
        hudDoc.panelSettings = settings;
        var hudRoot = hudDoc.rootVisualElement;
        hudRoot.style.width = screenWidth;
        hudRoot.style.height = screenHeight;
        hudRoot.style.position = Position.Absolute;
        RunLayoutPass(hudRoot);

        var hud = new HudUiStub(hudDoc);
        var overlay = hudGo.AddComponent<ZoneNameBannerOverlay>();
        overlay.BindHud(hud);
        var slot = new TestLocalPlayerSlot();
        var service = worldGo.AddComponent<ZoneTransitionService>();
        service.Use(slot, overlay);
        return new ZoneTransitionHarness(hudGo, worldGo, hud, overlay, slot, service, settings);
    }

    sealed class TestLocalPlayerSlot : ILocalPlayerSlot
    {
        public bool TryGetPosition(out Vector3 position)
        {
            position = default;
            return false;
        }

        public bool TryGetName(out string name)
        {
            name = null;
            return false;
        }

        public void Attach(IWorldEntity player) { }

        public bool IsLocalId(int objectId) => false;

        public bool IsLocal(IWorldEntity entity) => false;

        public void SetRunning(bool running) { }
    }

    sealed class HudUiStub : IGameHudUi
    {
        readonly UIDocument _document;

        public HudUiStub(UIDocument document) => _document = document;

        public bool TryGetHudDocument(out UIDocument document)
        {
            document = _document;
            return document != null;
        }
    }

    sealed class ZoneTransitionHarness
    {
        readonly PanelSettings _settings;

        public ZoneTransitionHarness(
            GameObject hudGo,
            GameObject worldGo,
            IGameHudUi hud,
            ZoneNameBannerOverlay overlay,
            TestLocalPlayerSlot slot,
            ZoneTransitionService service,
            PanelSettings settings)
        {
            HudGo = hudGo;
            WorldGo = worldGo;
            Hud = hud;
            Overlay = overlay;
            Slot = slot;
            Service = service;
            _settings = settings;
        }

        public GameObject HudGo { get; }
        public GameObject WorldGo { get; }
        public IGameHudUi Hud { get; }
        public ZoneNameBannerOverlay Overlay { get; }
        public TestLocalPlayerSlot Slot { get; }
        public ZoneTransitionService Service { get; }

        public void Dispose()
        {
            Object.DestroyImmediate(WorldGo);
            Object.DestroyImmediate(HudGo);
            if (_settings != null)
                Object.DestroyImmediate(_settings);
        }
    }
}