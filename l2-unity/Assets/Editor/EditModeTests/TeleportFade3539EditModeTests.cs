using System.IO;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.UIElements;

/// <summary>#3539: in-world teleports fade black only; EnterWorld keeps fullscreen LoadingWnd artwork.</summary>
public sealed class TeleportFade3539EditModeTests
{
    const string TeleportControllerPath =
        "Assets/Scripts/Game/World/TeleportTransitionController.cs";
    const string WorldEntryPath =
        "Assets/Scripts/Game/Manager/SceneLoader.WorldEntry.cs";

    [SetUp]
    public void SetUp()
    {
        TeleportFadeOverlay.ResetForEditModeTests();
        WorldTransitionOverlay.ResetForEditModeTests();
    }

    [TearDown]
    public void TearDown()
    {
        TeleportFadeOverlay.ResetForEditModeTests();
        WorldTransitionOverlay.ResetForEditModeTests();
    }

    [Test]
    public void Teleport_transition_uses_teleport_fade_overlay_not_game_loading_artwork()
    {
        string controller = File.ReadAllText(TeleportControllerPath);
        StringAssert.Contains("TeleportFadeOverlay.SetOpacity", controller);
        StringAssert.Contains("TeleportFadeOverlay.Hide", controller);
        StringAssert.DoesNotContain("SetTeleportOverlayVisible", controller);
        StringAssert.DoesNotContain("WorldTransitionOverlay.Show", controller);
        StringAssert.DoesNotContain("StartLoading()", controller);
    }

    [Test]
    public void Enter_world_still_shows_world_transition_overlay()
    {
        string worldEntry = File.ReadAllText(WorldEntryPath);
        StringAssert.Contains("WorldTransitionOverlay.Show()", worldEntry);
    }

    [Test]
    public void Teleport_fade_overlay_is_solid_black_without_backtex()
    {
        try
        {
            TeleportFadeOverlay.SetOpacity(0.5f);
            Assert.IsTrue(TeleportFadeOverlay.IsVisible);

            GameObject host = GameObject.Find("FineageTeleportFadeOverlay");
            Assert.IsNotNull(host);
            UIDocument doc = host.GetComponent<UIDocument>();
            Assert.IsNotNull(doc);
            Assert.AreEqual(PickingMode.Ignore, doc.rootVisualElement.pickingMode);

            VisualElement curtain = doc.rootVisualElement.Q("TeleportFadeCurtain");
            Assert.IsNotNull(curtain);
            Assert.AreEqual(PickingMode.Ignore, curtain.pickingMode);
            Assert.IsNull(curtain.Q("BackTex"));
            Assert.IsNull(curtain.Q<Label>("LoadingLabel"));
            Assert.AreEqual(Color.black, curtain.style.backgroundColor.value);

            TeleportFadeOverlay.Hide();
            Assert.IsFalse(TeleportFadeOverlay.IsVisible);
            Assert.AreEqual(DisplayStyle.None, curtain.style.display);
            Assert.AreEqual(PickingMode.Ignore, doc.rootVisualElement.pickingMode);
        }
        finally
        {
            TeleportFadeOverlay.ResetForEditModeTests();
        }
    }

    [Test]
    public void Teleport_fade_opacity_tracks_session_alpha_during_fade_cycle()
    {
        var session = new TeleportTransitionSession();
        session.Begin(new Vector3(1f, 2f, 3f), destinationTilesReady: false, planarDistanceL2Uu: 10_000f);

        TeleportFadeOverlay.SetOpacity(session.OverlayAlpha);
        Assert.IsTrue(TeleportFadeOverlay.IsVisible);

        session.Advance(TeleportTransitionSession.FadeOutSeconds, destinationReady: false);
        TeleportFadeOverlay.SetOpacity(session.OverlayAlpha);
        Assert.AreEqual(1f, session.OverlayAlpha, 0.001f);

        session.MarkSnapped();
        session.Advance(TeleportTransitionSession.FadeInSeconds * 0.25f, destinationReady: true);
        TeleportFadeOverlay.SetOpacity(session.OverlayAlpha);
        Assert.Less(session.OverlayAlpha, 1f);

        session.Advance(TeleportTransitionSession.FadeInSeconds, destinationReady: true);
        TeleportFadeOverlay.SetOpacity(session.OverlayAlpha);
        Assert.AreEqual(TeleportTransitionPhase.Idle, session.Phase);
        Assert.AreEqual(0f, session.OverlayAlpha, 0.001f);
    }
}