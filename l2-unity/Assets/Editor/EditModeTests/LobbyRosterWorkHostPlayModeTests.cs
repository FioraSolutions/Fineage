using System.Collections;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

public sealed class LobbyRosterWorkHostPlayModeTests
{
    [UnitySetUp]
    public IEnumerator EnterPlayMode() => new EnterPlayMode();

    [UnityTearDown]
    public IEnumerator ExitPlayMode() => new ExitPlayMode();

    [UnityTest]
    public IEnumerator Stop_on_first_host_leaves_second_host_coroutine_running()
    {
        var goA = new GameObject("host-a");
        var goB = new GameObject("host-b");
        var probeA = goA.AddComponent<HostProbe>();
        var probeB = goB.AddComponent<HostProbe>();
        try
        {
            LobbyRosterWorkHost.EnsureHost(probeA);
            Assert.IsTrue(
                LobbyRosterWorkHost.TryStartOnBoundHost(probeA.Run(), out LobbyRosterWorkHost.Handle handleA));
            Assert.IsTrue(
                LobbyRosterWorkHost.TryStartOnExplicitHost(probeB, probeB.Run(), out LobbyRosterWorkHost.Handle handleB));

            yield return null;
            Assert.Greater(probeA.Ticks, 0);
            Assert.Greater(probeB.Ticks, 0);

            LobbyRosterWorkHost.Stop(handleA);
            yield return null;
            int aTicks = probeA.Ticks;
            yield return null;
            Assert.AreEqual(aTicks, probeA.Ticks, "first host coroutine must stop via its handle");
            Assert.Greater(probeB.Ticks, aTicks, "second host keeps its own coroutine");
        }
        finally
        {
            Object.Destroy(goA);
            Object.Destroy(goB);
            LobbyRosterWorkHost.ClearHostIf(probeA);
        }
    }

    sealed class HostProbe : MonoBehaviour
    {
        public int Ticks;

        public IEnumerator Run()
        {
            while (true)
            {
                Ticks++;
                yield return null;
            }
        }
    }
}