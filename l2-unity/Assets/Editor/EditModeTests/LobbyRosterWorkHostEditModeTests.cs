using System.Collections;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

public sealed class LobbyRosterWorkHostEditModeTests
{
    [UnityTest]
    public IEnumerator Stop_targets_the_coroutine_handle_host_not_a_later_coroutine()
    {
        var go = new GameObject("shared-host");
        var probeA = go.AddComponent<HostProbe>();
        var probeB = go.AddComponent<HostProbe>();
        try
        {
            LobbyRosterWorkHost.EnsureHost(probeA);
            Assert.IsTrue(LobbyRosterWorkHost.TryStartOnBoundHost(probeA.Run(), out LobbyRosterWorkHost.Handle handleA));
            Assert.IsTrue(LobbyRosterWorkHost.TryStartOnBoundHost(probeB.Run(), out LobbyRosterWorkHost.Handle handleB));

            yield return null;
            Assert.Greater(probeA.Ticks, 0);
            Assert.Greater(probeB.Ticks, 0);

            LobbyRosterWorkHost.Stop(handleA);
            yield return null;
            int aTicks = probeA.Ticks;
            yield return null;
            Assert.AreEqual(aTicks, probeA.Ticks, "stopped coroutine must not advance");
            Assert.Greater(probeB.Ticks, aTicks, "sibling coroutine keeps running on the same host");
        }
        finally
        {
            Object.DestroyImmediate(go);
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