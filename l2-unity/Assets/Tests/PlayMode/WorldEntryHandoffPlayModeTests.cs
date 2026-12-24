using System.Collections;
using NUnit.Framework;
using UnityEngine.TestTools;

/// <summary>PlayMode probes on asmdef-visible seams only (#2779).</summary>
public sealed class WorldEntryHandoffPlayModeTests
{
    [SetUp]
    public void SetUp()
    {
        WorldEntryHandoffDiagnostics.Reset();
        CharSelectNetworkPhase.Reset();
        CharSelectNetworkPhase.TestTimeoutSeconds = null;
    }

    [TearDown]
    public void TearDown()
    {
        CharSelectNetworkPhase.TestTimeoutSeconds = null;
        WorldEntryHandoffDiagnostics.Reset();
        CharSelectNetworkPhase.Reset();
    }

    [UnityTest]
    public IEnumerator Handoff_diagnostics_record_menu_state_at_SelectCharacter_send()
    {
        WorldEntryHandoffDiagnostics.NotifySelectCharacterSent(menuSceneLoaded: true);
        yield return null;
        Assert.AreEqual(1, WorldEntryHandoffDiagnostics.SelectCharacterSendCount);
        Assert.IsTrue(WorldEntryHandoffDiagnostics.MenuSceneLoadedAtLastSelectCharacterSend);
    }

    [UnityTest]
    [Timeout(5000)]
    public IEnumerator Network_phase_timeout_uses_injectable_deadline_in_player_loop()
    {
        CharSelectNetworkPhase.TestTimeoutSeconds = 0.15f;
        CharSelectNetworkPhase.Begin();
        float start = UnityEngine.Time.realtimeSinceStartup;
        while (CharSelectNetworkPhase.Result == CharSelectNetworkPhaseResult.InProgress
               && !CharSelectNetworkPhase.HasTimedOut(UnityEngine.Time.realtimeSinceStartup - start, true))
            yield return null;

        Assert.IsTrue(
            CharSelectNetworkPhase.HasTimedOut(UnityEngine.Time.realtimeSinceStartup - start, true));
        Assert.Less(UnityEngine.Time.realtimeSinceStartup - start, CharSelectEnterGuard.TimeoutSeconds);
    }
}