using System.Collections.Generic;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.UIElements;

/// <summary>#2272 PR A: zone title HUD wiring, pending UI, loading overlay gate, ShowRegion option.</summary>
public sealed class ZoneTitlePrAEditModeTests
{
    const string PanelSettingsPath = "Data/UI/_Elements/Lineage2";

    sealed class TestLocalPlayerSlot : ILocalPlayerSlot
    {
        public Vector3 Position;
        public bool HasPosition = true;

        public void Attach(IWorldEntity player) { }

        public bool IsLocalId(int objectId) => false;

        public bool IsLocal(IWorldEntity entity) => false;

        public void SetRunning(bool running) { }

        public bool TryGetPosition(out Vector3 position)
        {
            if (!HasPosition)
            {
                position = default;
                return false;
            }

            position = Position;
            return true;
        }

        public bool TryGetName(out string name)
        {
            name = "TestHero";
            return true;
        }
    }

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

    /// <summary>
    /// Red-proof documentation: on dev, an extra <see cref="UIDocument"/> on <c>World</c> without
    /// <see cref="PanelSettings"/> never gets a <c>rootVisualElement</c> (panel stays uninitialized).
    /// </summary>
    [Test]
    public void Orphan_UiDocument_without_panel_settings_has_no_root_and_no_panel()
    {
        var world = new GameObject("World");
        try
        {
            var document = world.AddComponent<UIDocument>();
            Assert.IsNull(document.panelSettings);
            Assert.IsNull(document.rootVisualElement?.panel);
            Assert.IsFalse(document.rootVisualElement != null && document.rootVisualElement.panel != null);
        }
        finally
        {
            Object.DestroyImmediate(world);
        }
    }

    [Test]
    public void Hud_overlay_in_live_document_has_panel_nonzero_layout_and_exact_text_via_service()
    {
        ZoneTransitionHarness harness = CreateHarness();
        try
        {
            Vector3 tiVillageUnity = VectorUtils.ConvertPosToUnity(new Vector3(-84000f, 243000f, -3400f));
            harness.Service.SampleAtUnityPositionForTest(tiVillageUnity);
            AssertHudPresentation(harness.Overlay, "Talking Island Village");
        }
        finally
        {
            harness.Dispose();
        }
    }

    [Test]
    public void Zone_change_before_ui_ready_shows_once_after_bind()
    {
        var hudGo = new GameObject("L2GameUI");
        var overlayGo = new GameObject("overlay");
        GameObject worldGo = null;
        try
        {
            var hudDoc = hudGo.AddComponent<UIDocument>();
            AssignPanelSettings(hudDoc);
            var overlay = overlayGo.AddComponent<ZoneNameBannerOverlay>();

            var slot = new TestLocalPlayerSlot();
            worldGo = new GameObject("World");
            var service = worldGo.AddComponent<ZoneTransitionService>();
            service.Use(slot, overlay);

            Vector3 tiVillageUnity = VectorUtils.ConvertPosToUnity(new Vector3(-84000f, 243000f, -3400f));
            slot.Position = tiVillageUnity;
            service.SampleAtUnityPositionForTest(tiVillageUnity);
            Assert.IsFalse(overlay.IsPresentationActive);
            Assert.AreEqual("Talking Island Village", overlay.ActiveZoneNameForTest);

            overlay.BindHud(new HudUiStub(hudDoc));
            service.SampleAtUnityPositionForTest(tiVillageUnity);
            AssertHudPresentation(overlay, "Talking Island Village");
            Assert.AreEqual(35, service.TrackerForTest.LastPresentedZoneId);
        }
        finally
        {
            Object.DestroyImmediate(worldGo);
            Object.DestroyImmediate(overlayGo);
            Object.DestroyImmediate(hudGo);
        }
    }

    [Test]
    public void Loading_overlay_blocks_timer_until_hidden()
    {
        ZoneTransitionHarness harness = CreateHarness();
        try
        {
            WorldTransitionOverlay.Show();
            Vector3 tiVillageUnity = VectorUtils.ConvertPosToUnity(new Vector3(-84000f, 243000f, -3400f));
            harness.Service.SampleAtUnityPositionForTest(tiVillageUnity);
            Assert.IsFalse(harness.Overlay.IsPresentationActive);
            Assert.Less(harness.Overlay.Fade.Alpha, 0.01f);

            WorldTransitionOverlay.Hide();
            harness.Service.SampleAtUnityPositionForTest(tiVillageUnity);
            Assert.IsTrue(harness.Overlay.IsPresentationActive);
            Assert.AreEqual(1f, harness.Overlay.Fade.Alpha, 1e-4f);

            WorldTransitionOverlay.Show();
            harness.Overlay.Pump(2f);
            Assert.IsTrue(harness.Overlay.IsPresentationActive, "loading overlay pauses the 4000 ms timer");
        }
        finally
        {
            harness.Dispose();
        }
    }

    [Test]
    public void ShowRegion_off_then_on_does_not_flash_stale_title()
    {
        ZoneTransitionHarness harness = CreateHarness();
        try
        {
            _prefs.SetInt(AppliedGameOptions.ShowRegionKey, 0);
            Vector3 tiVillageUnity = VectorUtils.ConvertPosToUnity(new Vector3(-84000f, 243000f, -3400f));
            Vector3 giranUnity = VectorUtils.ConvertPosToUnity(new Vector3(83000f, 148000f, -3400f));
            harness.Service.SampleAtUnityPositionForTest(tiVillageUnity);
            Assert.IsFalse(harness.Overlay.IsPresentationActive);

            harness.Service.SampleAtUnityPositionForTest(giranUnity);
            Assert.IsFalse(harness.Overlay.IsPresentationActive);

            _prefs.SetInt(AppliedGameOptions.ShowRegionKey, 1);
            harness.Service.SampleAtUnityPositionForTest(giranUnity);
            Assert.IsFalse(harness.Overlay.IsPresentationActive);

            Vector3 dionUnity = VectorUtils.ConvertPosToUnity(new Vector3(15600f, 142900f, -2700f));
            harness.Service.SampleAtUnityPositionForTest(dionUnity);
            AssertHudPresentation(harness.Overlay, "Town of Dion");
        }
        finally
        {
            harness.Dispose();
        }
    }

    [Test]
    public void Same_zone_again_does_not_show_second_title()
    {
        ZoneTransitionHarness harness = CreateHarness();
        try
        {
            Vector3 tiVillageUnity = VectorUtils.ConvertPosToUnity(new Vector3(-84000f, 243000f, -3400f));
            harness.Service.SampleAtUnityPositionForTest(tiVillageUnity);
            AssertHudPresentation(harness.Overlay, "Talking Island Village");
            harness.Overlay.Pump(ZoneTitleFadeState.VisibleSeconds + 0.01f);
            Assert.IsFalse(harness.Overlay.IsPresentationActive);

            harness.Service.SampleAtUnityPositionForTest(tiVillageUnity);
            Assert.IsFalse(harness.Overlay.IsPresentationActive);
        }
        finally
        {
            harness.Dispose();
        }
    }

    [Test]
    public void Relog_ui_rebind_shows_first_title_again()
    {
        ZoneTransitionHarness harness = CreateHarness();
        try
        {
            Vector3 tiVillageUnity = VectorUtils.ConvertPosToUnity(new Vector3(-84000f, 243000f, -3400f));
            harness.Service.SampleAtUnityPositionForTest(tiVillageUnity);
            AssertHudPresentation(harness.Overlay, "Talking Island Village");

            harness.Overlay.BindHud(harness.Hud);
            harness.Service.Use(harness.Slot, harness.Overlay);
            harness.Service.SampleAtUnityPositionForTest(tiVillageUnity);
            AssertHudPresentation(harness.Overlay, "Talking Island Village");
        }
        finally
        {
            harness.Dispose();
        }
    }

    [Test]
    public void Banner_and_labels_ignore_mouse_picking()
    {
        ZoneTransitionHarness harness = CreateHarness();
        try
        {
            Vector3 tiVillageUnity = VectorUtils.ConvertPosToUnity(new Vector3(-84000f, 243000f, -3400f));
            harness.Service.SampleAtUnityPositionForTest(tiVillageUnity);
            Assert.AreEqual(PickingMode.Ignore, harness.Overlay.ZoneTitleRootForTest.pickingMode);
            Assert.AreEqual(PickingMode.Ignore, harness.Overlay.TextZoneNameFrontForTest.pickingMode);
            Assert.AreEqual(PickingMode.Ignore, harness.Overlay.TextZoneNameBackForTest.pickingMode);
            Assert.AreEqual(PickingMode.Ignore, harness.Overlay.TexZoneTitleFontDecoForTest.pickingMode);
        }
        finally
        {
            harness.Dispose();
        }
    }

    static void ForceLayoutPass(VisualElement element)
    {
        if (element?.panel == null)
            return;

        const BindingFlags flags = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
        object panel = element.panel;
        panel.GetType().GetMethod("ValidateLayout", flags)?.Invoke(panel, null);
    }

    static void AssertHudPresentation(ZoneNameBannerOverlay overlay, string expectedText)
    {
        Assert.IsTrue(overlay.IsPresentationActive, "presentation should be active");
        Assert.IsNotNull(overlay.ZoneTitleRootForTest);
        IPanel panel = overlay.ZoneTitleRootForTest.panel;
        Assert.IsNotNull(panel, "zone title must live under an active UI Toolkit panel");
        Assert.AreEqual(expectedText, overlay.TextZoneNameFrontForTest.text);
        Assert.AreEqual(expectedText, overlay.TextZoneNameBackForTest.text);
        ForceLayoutPass(overlay.ZoneTitleRootForTest);
        float w = overlay.ZoneTitleRootForTest.layout.width;
        float h = overlay.ZoneTitleRootForTest.layout.height;
        Assert.Greater(w + h, 0.5f, "zone title root should have non-zero layout (w=" + w + " h=" + h + ")");
    }

    static ZoneTransitionHarness CreateHarness()
    {
        var hudGo = new GameObject("L2GameUI");
        var worldGo = new GameObject("World");
        var hudDoc = hudGo.AddComponent<UIDocument>();
        AssignPanelSettings(hudDoc);
        VisualElement hudRoot = hudDoc.rootVisualElement;
        hudRoot.style.width = 1280;
        hudRoot.style.height = 720;
        ForceLayoutPass(hudRoot);
        var hud = new HudUiStub(hudDoc);
        var overlay = hudGo.AddComponent<ZoneNameBannerOverlay>();
        overlay.BindHud(hud);
        var slot = new TestLocalPlayerSlot();
        var service = worldGo.AddComponent<ZoneTransitionService>();
        service.Use(slot, overlay);
        ZoneTransitionPacketServices.Bind(service: service, banner: overlay);
        return new ZoneTransitionHarness(hudGo, worldGo, hud, overlay, slot, service);
    }

    static void AssignPanelSettings(UIDocument document)
    {
        PanelSettings settings = Resources.Load<PanelSettings>(PanelSettingsPath);
        Assert.IsNotNull(settings, "missing PanelSettings at Resources/" + PanelSettingsPath);
        document.panelSettings = settings;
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
        public GameObject HudGo { get; }
        public GameObject WorldGo { get; }
        public IGameHudUi Hud { get; }
        public ZoneNameBannerOverlay Overlay { get; }
        public TestLocalPlayerSlot Slot { get; }
        public ZoneTransitionService Service { get; }

        public ZoneTransitionHarness(
            GameObject hudGo,
            GameObject worldGo,
            IGameHudUi hud,
            ZoneNameBannerOverlay overlay,
            TestLocalPlayerSlot slot,
            ZoneTransitionService service)
        {
            HudGo = hudGo;
            WorldGo = worldGo;
            Hud = hud;
            Overlay = overlay;
            Slot = slot;
            Service = service;
        }

        public void Dispose()
        {
            Object.DestroyImmediate(WorldGo);
            Object.DestroyImmediate(HudGo);
        }
    }
}