using System;
using System.Collections;
using System.Collections.Generic;
using System.Text.RegularExpressions;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

/// <summary>#2762: login-entry framing, presentation gate, and world-readiness waits.</summary>
public sealed class LoginStartupOrchestrationEditModeTests
{
    [SetUp]
    public void SetUp()
    {
        LoginPresentationGate.Reset();
        AppFlow.Reset();
        LoginOpeningPresentation.Reset();
#if UNITY_EDITOR
        InterludeSplashPlayer.ResetPlayedForEditModeTests();
#endif
    }

    [TearDown]
    public void TearDown()
    {
        LoginPresentationGate.Reset();
        AppFlow.Reset();
        LoginOpeningPresentation.Reset();
#if UNITY_EDITOR
        InterludeSplashPlayer.ResetPlayedForEditModeTests();
#endif
    }

    [Test]
    public void Reset_clears_presentation_world_and_failure_gates()
    {
        LoginPresentationGate.AllowPresentationAudio();
        LoginPresentationGate.MarkAccountLobbyReady();
        LoginPresentationGate.MarkWorldReady();
        LoginPresentationGate.MarkStartupFailed("probe");

        LoginPresentationGate.Reset();

        Assert.IsFalse(LoginPresentationGate.IsPresentationAudioAllowed);
        Assert.IsFalse(LoginPresentationGate.IsAccountLobbyReady);
        Assert.IsFalse(LoginPresentationGate.IsWorldReady);
        Assert.IsFalse(LoginPresentationGate.HasStartupFailed);
    }

    [Test]
    public void Skill_animation_initialize_failure_is_non_fatal()
    {
        var chunks = new List<LoginStartupRunner.WorkChunk>
        {
            new LoginStartupRunner.WorkChunk(
                LoginStartupChunkIds.SkillAnimInitialize,
                (Action)(() => throw new InvalidOperationException("probe"))),
            new LoginStartupRunner.WorkChunk("tail", () => { }),
        };

        LoginStartupRunner.ExecuteChunksSynchronously(chunks);
        Assert.IsFalse(LoginPresentationGate.HasStartupFailed);
    }

    [Test]
    public void Fatal_chunk_failure_marks_startup_failed()
    {
        var chunks = new List<LoginStartupRunner.WorkChunk>
        {
            new LoginStartupRunner.WorkChunk(
                LoginStartupChunkIds.NpcGrpsInitialize,
                () => throw new InvalidOperationException("probe")),
        };

        LogAssert.Expect(LogType.Error, new Regex("\\[LoginStartup\\] chunk failed:"));
        LoginStartupRunner.ExecuteChunksSynchronously(chunks);
        Assert.IsTrue(LoginPresentationGate.HasStartupFailed);
    }

    [Test]
    public void RunChunks_yields_when_frame_budget_exceeded()
    {
        var chunks = new List<LoginStartupRunner.WorkChunk>
        {
            new LoginStartupRunner.WorkChunk("heavy", () => BusySpin(8)),
            new LoginStartupRunner.WorkChunk("tail", () => { }),
        };

        var runner = LoginStartupRunner.RunChunks(chunks, maxMillisecondsPerFrame: 1f);
        Assert.IsTrue(runner.MoveNext(), "first chunk over budget should yield");
        Assert.IsNull(runner.Current);
        Assert.IsFalse(runner.MoveNext(), "second chunk should finish without another yield");
    }

    [Test]
    public void WaitUntilWorldReady_settles_on_failure_without_hanging()
    {
        LoginPresentationGate.MarkStartupFailed("probe");
        var wait = LoginStartupRunner.WaitUntilWorldReady();
        Assert.IsFalse(wait.MoveNext(), "failure should settle world wait immediately");
    }

#if UNITY_EDITOR
    [Test]
    public void Second_present_when_played_already_waits_for_forest_intro()
    {
        InterludeSplashPlayer.MarkPlayedForEditModeSecondBoot();
        InterludeSplashPlayer.Present(documentRoot: null);
        Assert.IsFalse(LoginOpeningPresentation.IsOpeningPresentationComplete);

        LoginPresentationGate.AllowPresentationAudio();
        var wait = LoginOpeningPresentation.WaitUntilOpeningPresentationComplete();
        Assert.IsTrue(wait.MoveNext(), "past nested WaitUntilPresentationAudioAllowed");
        Assert.IsFalse(LoginOpeningPresentation.IsOpeningPresentationComplete);

        LoginOpeningPresentation.NotifyForestIntroStarted();
        while (wait.MoveNext())
        {
        }

        Assert.IsTrue(LoginOpeningPresentation.IsOpeningPresentationComplete);
    }
#endif

    [Test]
    public void No_splash_session_waits_for_forest_intro_before_opening_complete()
    {
        Assert.IsFalse(LoginOpeningPresentation.IsOpeningPresentationComplete);
        LoginPresentationGate.AllowPresentationAudio();

        var wait = LoginOpeningPresentation.WaitUntilOpeningPresentationComplete();
        Assert.IsTrue(wait.MoveNext(), "past nested WaitUntilPresentationAudioAllowed");
        Assert.IsFalse(
            LoginOpeningPresentation.IsOpeningPresentationComplete,
            "opening must stay incomplete until forest intro starts");

        LoginOpeningPresentation.NotifyForestIntroStarted();
        while (wait.MoveNext())
        {
        }

        Assert.IsTrue(LoginOpeningPresentation.IsOpeningPresentationComplete);
    }

    [Test]
    public void Splash_must_finish_before_opening_presentation_complete_when_scheduled()
    {
        LoginOpeningPresentation.NotifySplashScheduled();
        Assert.IsFalse(LoginOpeningPresentation.IsOpeningPresentationComplete);
        LoginOpeningPresentation.NotifySplashFinished();
        Assert.IsTrue(LoginOpeningPresentation.IsOpeningPresentationComplete);
    }

    [Test]
    public void Presentation_audio_wait_unblocks_on_startup_failure()
    {
        LoginPresentationGate.MarkStartupFailed("probe");
        var waitAudio = LoginStartupRunner.WaitUntilPresentationAudioAllowed();
        Assert.IsFalse(waitAudio.MoveNext(), "failure forces presentation gate open for waiters");
        Assert.IsTrue(LoginPresentationGate.IsPresentationAudioAllowed);
    }

    static void BusySpin(int milliseconds)
    {
        var end = DateTime.UtcNow.AddMilliseconds(milliseconds);
        while (DateTime.UtcNow < end)
        {
        }
    }
}