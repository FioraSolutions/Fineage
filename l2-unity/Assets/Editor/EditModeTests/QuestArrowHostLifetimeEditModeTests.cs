using System.Collections;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

/// <summary>
/// #2078: e_u088_a must not fade after authored emitter Duration while the quest target is still active.
/// Host binding keeps emission window infinite; cast-window drain fades the arrow after ~2.3s.
/// </summary>
public sealed class QuestArrowHostLifetimeEditModeTests
{
    const string ArrowPrefabPath = "Data/Effects/e_u088_a/e_u088_a";

    [UnityTest]
    public IEnumerator Host_bound_arrow_still_emitting_after_max_authored_duration()
    {
        GameObject prefab = Resources.Load<GameObject>(ArrowPrefabPath);
        Assert.IsNotNull(prefab, "Resources/" + ArrowPrefabPath);

        GameObject instance = Object.Instantiate(prefab);
        L2Particle particle = instance.GetComponent<L2Particle>();
        Assert.IsNotNull(particle);

        particle.BindLifetimeToHost();
        particle.Play();

        float deadline = Time.realtimeSinceStartup + 3.5f;
        while (Time.realtimeSinceStartup < deadline)
            yield return null;

        Assert.IsFalse(particle.IsInvoking("BeginFadeOut"));
        Assert.IsFalse(
            ParticleEmitterV2.TryAllComplete(particle, out _),
            "At least one quest-arrow stream should still be emitting after authored Duration.");

        Object.DestroyImmediate(instance);
    }

    [Test]
    public void Host_bound_play_does_not_schedule_fade_invoke()
    {
        GameObject prefab = Resources.Load<GameObject>(ArrowPrefabPath);
        Assert.IsNotNull(prefab);

        GameObject instance = Object.Instantiate(prefab);
        L2Particle particle = instance.GetComponent<L2Particle>();
        particle.BindLifetimeToHost();
        particle.Play();

        Assert.IsTrue(particle.SkipsScheduledLifetimeDestroy);
        Assert.IsFalse(particle.IsInvoking("BeginFadeOut"));

        Object.DestroyImmediate(instance);
    }
}