using System;
using System.Collections;
using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine.TestTools;

/// <summary>#2762: login-entry framing, presentation gate, and world-readiness waits.</summary>
public sealed class LoginStartupOrchestrationEditModeTests
{
    [SetUp]
    public void SetUp() => LoginPresentationGate.Reset();

    [Test]
    public void Reset_clears_presentation_and_world_ready_gates()
    {
        LoginPresentationGate.AllowPresentationAudio();
        LoginPresentationGate.MarkAccountLobbyReady();
        LoginPresentationGate.MarkWorldReady();

        LoginPresentationGate.Reset();

        Assert.IsFalse(LoginPresentationGate.IsPresentationAudioAllowed);
        Assert.IsFalse(LoginPresentationGate.IsAccountLobbyReady);
        Assert.IsFalse(LoginPresentationGate.IsWorldReady);
    }

    [Test]
    public void Account_lobby_plan_excludes_world_deferred_npc_and_item_icon_caches()
    {
        foreach (string id in LoginStartupTablePlan.AccountLobbyStepIds)
            Assert.IsFalse(LoginStartupTablePlan.IsWorldDeferredStep(id), id);

        Assert.IsTrue(LoginStartupTablePlan.IsWorldDeferredStep("npcGrps.Initialize"));
        Assert.IsTrue(LoginStartupTablePlan.IsWorldDeferredStep("icons.CacheIcons"));
        Assert.IsTrue(LoginStartupTablePlan.IsAccountLobbyStep("models.InitializeCharacterSpawnTables"));
    }

    [Test]
    public void RunChunks_yields_when_frame_budget_exceeded()
    {
        LoginPresentationGate.Reset();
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

    [UnityTest]
    public IEnumerator WaitUntilWorldReady_completes_after_mark()
    {
        LoginPresentationGate.Reset();
        var wait = LoginStartupRunner.WaitUntilWorldReady();
        Assert.IsTrue(wait.MoveNext(), "should block before world phase completes");

        LoginPresentationGate.MarkWorldReady();
        Assert.IsFalse(wait.MoveNext(), "marking world ready should finish the wait");
    }

    [UnityTest]
    public IEnumerator Presentation_audio_blocks_until_account_lobby_framed_work_allows()
    {
        LoginPresentationGate.Reset();
        var waitAudio = LoginStartupRunner.WaitUntilPresentationAudioAllowed();
        Assert.IsTrue(waitAudio.MoveNext());

        LoginPresentationGate.MarkAccountLobbyReady();
        Assert.IsTrue(waitAudio.MoveNext(), "account lobby alone must not open presentation audio");

        LoginPresentationGate.AllowPresentationAudio();
        Assert.IsFalse(waitAudio.MoveNext());
    }

    static void BusySpin(int milliseconds)
    {
        var end = DateTime.UtcNow.AddMilliseconds(milliseconds);
        while (DateTime.UtcNow < end)
        {
        }
    }
}