using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

/// <summary>
/// #3561: Re-placing the move-click mark must not call PlayPart on completed host-lived particle streams.
/// </summary>
public sealed class ClickMoveLocator3561EditModeTests
{
    const string MarkPrefabPath = "Data/Effects/locator/e_u093_a/e_u093_a";

    [Test]
    public void Repeated_PlaceAt_after_streams_complete_does_not_log_refusing_play_part()
    {
        GameObject prefab = Resources.Load<GameObject>(MarkPrefabPath);
        Assert.IsNotNull(prefab, "Resources/" + MarkPrefabPath);

        GameObject host = new GameObject("ClickMoveLocatorHost");
        ClickMoveLocator locator = host.AddComponent<ClickMoveLocator>();
        try
        {
            locator.PlaceAt(Vector3.zero);
            AdvanceUntilSpriteEmitter21Complete(host);

            locator.PlaceAt(new Vector3(2f, 0f, 1f));
            LogAssert.NoUnexpectedReceived();
        }
        finally
        {
            Object.DestroyImmediate(host);
        }
    }

    [Test]
    public void Repeated_PlaceAt_without_waiting_replaces_visual_without_refusing_play_part()
    {
        GameObject prefab = Resources.Load<GameObject>(MarkPrefabPath);
        Assert.IsNotNull(prefab);

        GameObject host = new GameObject("ClickMoveLocatorHost");
        ClickMoveLocator locator = host.AddComponent<ClickMoveLocator>();
        try
        {
            for (int i = 0; i < 4; i++)
                locator.PlaceAt(new Vector3(i, 0f, 0f));

            LogAssert.NoUnexpectedReceived();
            Assert.AreEqual(1, host.transform.childCount,
                "Each placement should leave a single move-mark visual child.");
            Assert.IsNotNull(host.transform.Find("e_u093_a"));
        }
        finally
        {
            Object.DestroyImmediate(host);
        }
    }

    static void AdvanceUntilSpriteEmitter21Complete(GameObject host)
    {
        ParticleGroupV2 sprite21 = FindNamedGroup(host, "SpriteEmitter21");
        Assert.IsNotNull(sprite21, "e_u093_a should contain SpriteEmitter21");

        float now = Time.realtimeSinceStartup;
        const float step = 0.05f;
        for (int i = 0; i < 400 && !sprite21.IsComplete; i++)
        {
            now += step;
            ParticleGroupV2[] groups = host.GetComponentsInChildren<ParticleGroupV2>(true);
            for (int g = 0; g < groups.Length; g++)
            {
                if (groups[g] != null)
                    groups[g].TickAt(now);
            }
        }

        Assert.IsTrue(sprite21.IsComplete, "Precondition: SpriteEmitter21 must finish before the replay placement.");
    }

    static ParticleGroupV2 FindNamedGroup(GameObject root, string emitterName)
    {
        ParticleGroupV2[] groups = root.GetComponentsInChildren<ParticleGroupV2>(true);
        for (int i = 0; i < groups.Length; i++)
        {
            if (groups[i] != null && groups[i].name == emitterName)
                return groups[i];
        }

        return null;
    }

}