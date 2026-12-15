using System.Collections;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

/// <summary>
/// Harness proof for the <c>unity-playmode</c> CI job: this only passes when the
/// real player loop ticks (a frame boundary crossed, a live object updated).
/// Behavioural regressions that need runtime frames belong in this assembly;
/// compile-time/data guards belong in <c>Fineage.EditModeTests</c>.
/// </summary>
public sealed class PlayModeHarnessSmokeTests
{
    [UnityTest]
    public IEnumerator Player_loop_ticks()
    {
        var probe = new GameObject("PlayModeHarnessProbe");
        try
        {
            int frame = Time.frameCount;
            yield return null;
            Assert.Greater(Time.frameCount, frame, "player loop did not advance a frame");
            Assert.IsTrue(probe.activeInHierarchy, "runtime object is not live in the player loop");
        }
        finally
        {
            Object.Destroy(probe);
        }
    }
}
