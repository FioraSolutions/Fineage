using System.Collections;
using NUnit.Framework;

/// <summary>AppFlow phase ownership and deferred Game.unity load (#2762).</summary>
public sealed class AppFlowEditModeTests
{
    [SetUp]
    public void SetUp()
    {
        LoginPresentationGate.Reset();
        AppFlow.Reset();
    }

    [TearDown]
    public void TearDown()
    {
        LoginPresentationGate.Reset();
        AppFlow.Reset();
    }

    [Test]
    public void Front_end_loading_does_not_request_game_scene()
    {
        AppFlow.EnterFrontEndLoading();
        Assert.AreEqual(AppFlow.Phase.FrontEndLoading, AppFlow.CurrentPhase);
        Assert.IsFalse(AppFlow.IsGameSceneLoadRequestedDuringFrontEnd);
        Assert.IsFalse(AppFlow.FrontEndAndWorldCoexist);
    }

    [Test]
    public void TryRevealFrontEnd_requires_scene_vista_login_and_presentation_audio()
    {
        AppFlow.EnterFrontEndLoading();
        Assert.IsFalse(AppFlow.TryRevealFrontEnd());

        AppFlow.MarkFrontEndSceneReady();
        AppFlow.MarkFrontEndVistaFrameReady();
        AppFlow.MarkFrontEndLoginUiReady();
        Assert.IsFalse(AppFlow.TryRevealFrontEnd(), "presentation audio gate still closed");

        LoginPresentationGate.AllowPresentationAudio();
        Assert.IsTrue(AppFlow.TryRevealFrontEnd());
        Assert.IsTrue(AppFlow.IsFrontEndRevealed);
        Assert.AreEqual(AppFlow.Phase.FrontEnd, AppFlow.CurrentPhase);
        Assert.IsFalse(AppFlow.IsWorldSceneActive);
        Assert.IsFalse(AppFlow.FrontEndAndWorldCoexist);
    }

    [Test]
    public void BeginWorldSceneLoad_only_from_char_select_handoff()
    {
        AppFlow.EnterFrontEndLoading();
        AppFlow.MarkFrontEndSceneReady();
        AppFlow.MarkFrontEndVistaFrameReady();
        AppFlow.MarkFrontEndLoginUiReady();
        LoginPresentationGate.AllowPresentationAudio();
        AppFlow.TryRevealFrontEnd();
        AppFlow.SyncCharSelectPhase();

        AppFlow.BeginWorldSceneLoad();
        Assert.AreEqual(AppFlow.Phase.WorldLoading, AppFlow.CurrentPhase);
        Assert.IsTrue(AppFlow.IsGameSceneLoadAllowed);
        Assert.IsFalse(AppFlow.IsFrontEndSceneActive);
        Assert.IsFalse(AppFlow.FrontEndAndWorldCoexist);
    }

    [Test]
    public void Front_end_and_world_never_marked_active_together()
    {
        AppFlow.EnterFrontEndLoading();
        Assert.IsTrue(AppFlow.IsFrontEndSceneActive);
        Assert.IsFalse(AppFlow.IsWorldSceneActive);

        AppFlow.SyncCharSelectPhase();
        AppFlow.BeginWorldSceneLoad();
        Assert.IsFalse(AppFlow.IsFrontEndSceneActive);
        Assert.IsTrue(AppFlow.IsWorldSceneActive);
        Assert.IsFalse(AppFlow.FrontEndAndWorldCoexist);
    }

    [Test]
    public void WaitUntilFrontEndRevealed_unblocks_on_startup_failure()
    {
        AppFlow.EnterFrontEndLoading();
        LoginPresentationGate.MarkStartupFailed("probe");
        IEnumerator wait = AppFlow.WaitUntilFrontEndRevealed();
        Assert.IsFalse(wait.MoveNext(), "startup failure should not hang front-end gate");
    }
}