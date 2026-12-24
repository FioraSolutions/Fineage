using NUnit.Framework;

/// <summary>World entry must prepare Game.unity before the 12s network handoff (#2779).</summary>
public sealed class WorldEntryOrderEditModeTests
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
    public void Ready_for_network_is_after_world_presentation_not_front_end()
    {
        AppFlow.EnterFrontEndLoading();
        AppFlow.SyncCharSelectPhase();
        int attempt = AppFlow.BeginWorldEntryAttempt();
        Assert.IsTrue(AppFlow.IsFrontEndPresentationActive);

        AppFlow.BeginWorldSceneLoad();
        AppFlow.MarkWorldClientReadyForNetwork();

        Assert.IsFalse(AppFlow.IsFrontEndPresentationActive);
        Assert.IsTrue(AppFlow.IsWorldPresentationActive);
        Assert.IsTrue(AppFlow.IsWorldEntryAttemptCurrent(attempt));
    }

    [Test]
    public void Cancelled_attempt_clears_in_progress_without_sticking_world_phase()
    {
        int attempt = AppFlow.BeginWorldEntryAttempt();
        AppFlow.CancelWorldEntryAttempt(attempt);
        Assert.IsFalse(AppFlow.IsWorldEntryInProgress);
        Assert.AreEqual(AppFlow.Phase.CharSelect, AppFlow.CurrentPhase);
    }

    [Test]
    public void Relogin_resets_world_entry_and_restores_front_end()
    {
        AppFlow.BeginWorldEntryAttempt();
        AppFlow.SyncFrontEndFromRelogin();
        Assert.IsFalse(AppFlow.IsWorldEntryInProgress);
        Assert.IsTrue(AppFlow.IsFrontEndPresentationActive);
        Assert.AreEqual(AppFlow.Phase.FrontEnd, AppFlow.CurrentPhase);
    }
}