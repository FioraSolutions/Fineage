using System.Collections;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.UIElements;

/// <summary>
/// #2272 PR A PlayMode integration via <see cref="ZoneTransitionService"/>.
/// Lives in Assembly-CSharp-Editor (zone types are Assembly-CSharp); uses <see cref="EnterPlayMode"/>.
/// </summary>
public sealed class ZoneTitlePrAPlayModeTests
{
    const string PanelSettingsPath = "Data/UI/_Elements/Lineage2";

    sealed class TestLocalPlayerSlot : ILocalPlayerSlot
    {
        public Vector3 Position;

        public void Attach(IWorldEntity player) { }

        public bool IsLocalId(int objectId) => false;

        public bool IsLocal(IWorldEntity entity) => false;

        public void SetRunning(bool running) { }

        public bool TryGetPosition(out Vector3 position)
        {
            position = Position;
            return true;
        }

        public bool TryGetName(out string name)
        {
            name = "PlayModeHero";
            return true;
        }
    }

    GameObject _hudGo;
    GameObject _worldGo;
    ZoneNameBannerOverlay _overlay;
    ZoneTransitionService _service;
    TestLocalPlayerSlot _slot;
    MemoryOptionPreferences _prefs;

    [UnitySetUp]
    public IEnumerator EnterPlayMode()
    {
        _prefs = new MemoryOptionPreferences();
        AppliedGameOptions.SetTestPreferences(_prefs);
        _prefs.SetInt(AppliedGameOptions.ShowRegionKey, 1);
        WorldTransitionOverlay.ResetForEditModeTests();
        yield return new EnterPlayMode();
    }

    [UnityTearDown]
    public IEnumerator ExitPlayMode()
    {
        if (_worldGo != null)
            Object.Destroy(_worldGo);
        if (_hudGo != null)
            Object.Destroy(_hudGo);
        WorldTransitionOverlay.ResetForEditModeTests();
        AppliedGameOptions.ClearTestPreferences();
        ZoneTransitionPacketServices.Bind(service: null, banner: null);
        yield return new ExitPlayMode();
    }

    [UnityTest]
    public IEnumerator Enter_world_walk_and_teleport_show_zone_titles_once()
    {
        BuildHarness();
        yield return null;

        Vector3 tiVillageUnity = VectorUtils.ConvertPosToUnity(new Vector3(-84000f, 243000f, -3400f));
        SampleAt(tiVillageUnity);
        yield return null;
        AssertVisibleOnce("Talking Island Village");

        SampleAt(tiVillageUnity);
        yield return null;
        Assert.IsFalse(_overlay.IsPresentationActive, "same zone must not re-trigger");

        Vector3 gludioUnity = VectorUtils.ConvertPosToUnity(new Vector3(-14200f, 123500f, -3100f));
        SampleAt(gludioUnity);
        yield return null;
        AssertVisibleOnce("Town of Gludio");

        WorldTransitionOverlay.Show();
        Vector3 dionUnity = VectorUtils.ConvertPosToUnity(new Vector3(15600f, 142900f, -2700f));
        SampleAt(dionUnity);
        yield return null;
        Assert.IsFalse(_overlay.IsPresentationActive, "title must not run behind loading overlay");

        WorldTransitionOverlay.Hide();
        SampleAt(dionUnity);
        yield return null;
        AssertVisibleOnce("Town of Dion");
    }

    void BuildHarness()
    {
        _hudGo = new GameObject("L2GameUI");
        _worldGo = new GameObject("World");
        var hudDoc = _hudGo.AddComponent<UIDocument>();
        PanelSettings settings = Resources.Load<PanelSettings>(PanelSettingsPath);
        Assert.IsNotNull(settings);
        hudDoc.panelSettings = settings;
        _overlay = _hudGo.AddComponent<ZoneNameBannerOverlay>();
        _overlay.BindHud(new HudUiStub(hudDoc));
        _slot = new TestLocalPlayerSlot();
        _service = _worldGo.AddComponent<ZoneTransitionService>();
        _service.Use(_slot, _overlay);
        ZoneTransitionPacketServices.Bind(service: _service, banner: _overlay);
    }

    void SampleAt(Vector3 unityPosition)
    {
        _slot.Position = unityPosition;
        _service.SampleAtUnityPositionForTest(unityPosition);
        _overlay.Pump(0f);
    }

    void AssertVisibleOnce(string expected)
    {
        Assert.IsTrue(_overlay.IsPresentationActive);
        Assert.IsNotNull(_overlay.ZoneTitleRootForTest.panel);
        Assert.AreEqual(expected, _overlay.TextZoneNameFrontForTest.text);
        Assert.Greater(
            _overlay.ZoneTitleRootForTest.layout.width + _overlay.ZoneTitleRootForTest.layout.height,
            0.5f);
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
}