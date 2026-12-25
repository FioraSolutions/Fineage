using System.Collections;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

/// <summary>AppFlow phase ownership and deferred Game.unity load (#2762 / #2779).</summary>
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
    public void World_entry_attempt_supersedes_stale_id()
    {
        int first = AppFlow.BeginWorldEntryAttempt();
        Assert.IsTrue(AppFlow.IsWorldEntryAttemptCurrent(first));

        AppFlow.CancelActiveWorldEntry();
        Assert.IsFalse(AppFlow.IsWorldEntryAttemptCurrent(first));

        int second = AppFlow.BeginWorldEntryAttempt();
        Assert.AreNotEqual(first, second);
        Assert.IsTrue(AppFlow.IsWorldEntryAttemptCurrent(second));
    }

    [Test]
    public void BeginWorldSceneLoad_requires_active_attempt()
    {
        AppFlow.EnterFrontEndLoading();
        LogAssert.Expect(LogType.Error, "[AppFlow] BeginWorldSceneLoad without an active world entry attempt.");
        Assert.IsFalse(AppFlow.BeginWorldSceneLoad());

        int attempt = AppFlow.BeginWorldEntryAttempt();
        Assert.IsTrue(AppFlow.BeginWorldSceneLoad());
        Assert.IsTrue(AppFlow.IsWorldEntryAttemptCurrent(attempt));
    }

    [Test]
    public void Active_presentation_flags_block_overlap_during_world_entry()
    {
        AppFlow.EnterFrontEndLoading();
        Assert.IsTrue(AppFlow.IsFrontEndPresentationActive);
        Assert.IsFalse(AppFlow.IsWorldPresentationActive);
        Assert.IsFalse(AppFlow.FrontEndAndWorldActiveTogether);

        AppFlow.BeginWorldEntryAttempt();
        AppFlow.MarkWorldClientReadyForNetwork();
        Assert.IsFalse(AppFlow.IsFrontEndPresentationActive);
        Assert.IsTrue(AppFlow.IsWorldPresentationActive);
        Assert.IsFalse(AppFlow.FrontEndAndWorldActiveTogether);
    }

    [Test]
    public void TryRevealFrontEnd_on_startup_failure_forces_login_reveal()
    {
        AppFlow.EnterFrontEndLoading();
        LoginPresentationGate.MarkStartupFailed("tables failed");
        Assert.IsTrue(AppFlow.TryRevealFrontEnd(force: true));
        Assert.IsTrue(AppFlow.IsFrontEndRevealed);
    }

    [Test]
    public void EnsureFrontEndRevealedForAuth_covers_auto_login_before_environment()
    {
        AppFlow.EnterFrontEndLoading();
        AppFlow.EnsureFrontEndRevealedForAuth();
        Assert.IsTrue(AppFlow.IsFrontEndRevealed);
        Assert.AreEqual(AppFlow.Phase.CharSelect, AppFlow.CurrentPhase);
    }

    [Test]
    public void WaitUntilFrontEndRevealed_unblocks_on_startup_failure()
    {
        AppFlow.EnterFrontEndLoading();
        LoginPresentationGate.MarkStartupFailed("probe");
        IEnumerator wait = AppFlow.WaitUntilFrontEndRevealed();
        Assert.IsFalse(wait.MoveNext(), "startup failure should force front-end reveal");
        Assert.IsTrue(AppFlow.IsFrontEndRevealed);
    }
}