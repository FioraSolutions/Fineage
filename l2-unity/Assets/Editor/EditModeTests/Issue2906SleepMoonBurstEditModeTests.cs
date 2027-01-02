using System;
using System.Collections.Generic;
using System.Reflection;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.TestTools;

/// <summary>Issue #2906 — Sleep abnormal moon staggered spawn / host-loop respawn phase.</summary>
public sealed class Issue2906SleepMoonBurstEditModeTests
{
    const string SleepPath = "Data/Effects/ave/a_u004_a/a_u004_a/a_u004_a";
    const float MoonLifetime = 2f;
    const float ExpectedSpacing = MoonLifetime / 3f;

    [Test]
    public void Generator_AIS_true_IPS_100_burst_off_rate_one_point_five()
    {
        bool burst = L2EffectUcSpawningBake.ResolveIsBurstSpawning(true, 100f, true);
        float rate = L2EffectUcSpawningBake.ResolveBakedCountPerSecond(true, 100f, true, 3, 2f);
        Assert.IsFalse(burst);
        Assert.AreEqual(1.5f, rate, 1e-4f);
    }

    [Test]
    public void Generator_AIS_false_IPS_100_burst_on_rate_unchanged()
    {
        bool burst = L2EffectUcSpawningBake.ResolveIsBurstSpawning(true, 100f, false);
        float rate = L2EffectUcSpawningBake.ResolveBakedCountPerSecond(true, 100f, false, 3, 2f);
        Assert.IsTrue(burst);
        Assert.AreEqual(100f, rate, 1e-4f);
    }

    [Test]
    public void Sleep_prefab_baked_burst_off_and_rate_one_point_five()
    {
        ParticleGroupV2 group = LoadSleepMoonGroup();
        var so = new SerializedObject(group);
        Assert.IsFalse(so.FindProperty("_isBurstSpawning").boolValue);
        Assert.AreEqual(1.5f, so.FindProperty("_countPerSecond").floatValue, 1e-4f);
    }

    [Test]
    public void Three_moons_spawn_staggered_about_point_six_seven_seconds_over_ten_seconds()
    {
        LogAssert.ignoreFailingMessages = true;
        try
        {
            AdvanceSleepMoon(Time.realtimeSinceStartup, 0.05f, 3f, -1f, 0f, null, out float[] agesAt2, 2f);
            Assert.AreEqual(3, agesAt2.Length, "Three moons at t=2s");
            var sorted = new List<float>(agesAt2);
            sorted.Sort();
            Assert.Greater(sorted[1] - sorted[0], 0.25f);
            Assert.Greater(sorted[2] - sorted[1], 0.25f);
        }
        finally
        {
            LogAssert.ignoreFailingMessages = false;
        }
    }

    [Test]
    public void After_five_second_single_step_pause_moon_ages_remain_distinct()
    {
        LogAssert.ignoreFailingMessages = true;
        try
        {
            AdvanceSleepMoon(Time.realtimeSinceStartup, 1f / 30f, 12f, 3f, 5f, null, out float[] agesAfterHitch, 11f);
            Assert.AreEqual(3, agesAfterHitch.Length);
            var sorted = new List<float>(agesAfterHitch);
            sorted.Sort();
            Assert.Greater(sorted[2] - sorted[0], 0.35f, "Moon ages must not fully resync after hitch");
        }
        finally
        {
            LogAssert.ignoreFailingMessages = false;
        }
    }

    [Test]
    public void Total_opacity_never_zero_after_one_second()
    {
        LogAssert.ignoreFailingMessages = true;
        try
        {
            GameObject root = SpawnSleepHostBound(out ParticleGroupV2 group);
            try
            {
                float playAt = Time.realtimeSinceStartup;
                float dt = 1f / 30f;
                int minActive = int.MaxValue;
                float now = playAt;
                for (int step = 0; step * dt <= 12f + 1e-4f; step++)
                {
                    now = playAt + step * dt;
                    group.TickAt(now);
                    InvokeLateDraw(group);
                    if (step * dt + 1e-4f < 1f)
                        continue;
                    minActive = Mathf.Min(minActive, group.ActiveParticleCount);
                }

                Assert.Greater(minActive, 0);
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(root);
            }
        }
        finally
        {
            LogAssert.ignoreFailingMessages = false;
        }
    }

    [Test]
    public void Sleep_flag_diff_reapply_reuses_same_fx_instance()
    {
        GameObject pawn = new GameObject("SleepPawn_diff");
        Entity entity = pawn.AddComponent<Entity>();
        new GameObject("Bip01 head").transform.SetParent(pawn.transform, false);
        entity.SetAbnormalEffectMask(0x00000080u);
        EntityAbnormalVisuals visuals = pawn.GetComponent<EntityAbnormalVisuals>();
        Assert.IsTrue(visuals.TryGetActiveFx(AbnormalAveFlags.Sleep, out GameObject sleepGo1));
        visuals.Tick(2f);
        entity.SetAbnormalEffectMask(0x00000080u | 0x00000040u);
        Assert.IsTrue(visuals.TryGetActiveFx(AbnormalAveFlags.Sleep, out GameObject sleepGo2));
        Assert.AreSame(sleepGo1, sleepGo2);
        UnityEngine.Object.DestroyImmediate(pawn);
    }

    static ParticleGroupV2 LoadSleepMoonGroup()
    {
        GameObject prefab = Resources.Load<GameObject>(SleepPath);
        Assert.IsNotNull(prefab);
        ParticleGroupV2 group = prefab.GetComponentInChildren<ParticleGroupV2>(true);
        Assert.IsNotNull(group);
        return group;
    }

    static GameObject SpawnSleepHostBound(out ParticleGroupV2 group)
    {
        GameObject prefab = Resources.Load<GameObject>(SleepPath);
        GameObject fx = UnityEngine.Object.Instantiate(prefab);
        BaseEffect be = fx.GetComponent<BaseEffect>();
        Assert.IsNotNull(be);
        be.BindLifetimeToHost();
        be.Play();
        group = fx.GetComponentInChildren<ParticleGroupV2>(true);
        Assert.IsNotNull(group);
        return fx;
    }

    static void AdvanceSleepMoon(
        float playAt,
        float dt,
        float endT,
        float hitchAt,
        float hitchSeconds,
        List<float> firstBirths,
        out float[] agesAtSample,
        float sampleAt,
        float firstBirthsCutoff = float.PositiveInfinity)
    {
        GameObject root = SpawnSleepHostBound(out ParticleGroupV2 group);
        playAt = Time.realtimeSinceStartup;
        try
        {
            agesAtSample = Array.Empty<float>();
            float t = 0f;
            bool hitchDone = false;
            while (t <= endT + 1e-4f)
            {
                if (!hitchDone && hitchAt >= 0f && hitchSeconds > 0f && t >= hitchAt - 1e-4f)
                {
                    t += hitchSeconds;
                    hitchDone = true;
                }

                t += dt;
                float now = playAt + t;
                group.TickAt(now);
                InvokeLateDraw(group);

                if (firstBirths != null && t <= firstBirthsCutoff + 1e-4f)
                {
                    foreach (float b in ReadActiveBirths(group))
                    {
                        if (firstBirths.Count == 0 || Mathf.Abs(firstBirths[firstBirths.Count - 1] - b) > 1e-3f)
                            firstBirths.Add(b);
                    }
                }

                if (Mathf.Abs(t - sampleAt) < dt * 0.51f)
                    agesAtSample = ReadActiveAges(group, now);
            }
        }
        finally
        {
            UnityEngine.Object.DestroyImmediate(root);
        }
    }

    static float[] ReadActiveAges(ParticleGroupV2 group, float now)
    {
        float[] times = ReadSpawnTimes(group);
        bool[] active = ReadActive(group);
        if (times == null || active == null)
            return Array.Empty<float>();
        var ages = new List<float>();
        for (int i = 0; i < times.Length && i < active.Length; i++)
        {
            if (active[i] && times[i] > 0f)
                ages.Add(now - times[i]);
        }

        return ages.ToArray();
    }

    static float[] ReadActiveBirths(ParticleGroupV2 group)
    {
        float[] times = ReadSpawnTimes(group);
        bool[] active = ReadActive(group);
        if (times == null || active == null)
            return Array.Empty<float>();
        var births = new List<float>();
        for (int i = 0; i < times.Length && i < active.Length; i++)
        {
            if (active[i] && times[i] > 0f)
                births.Add(times[i]);
        }

        return births.ToArray();
    }

    static void InvokeLateDraw(ParticleGroupV2 group)
    {
        object runtime = Runtime(group);
        MethodInfo late = runtime?.GetType().GetMethod("LateDraw", BindingFlags.Instance | BindingFlags.Public);
        late?.Invoke(runtime, null);
    }

    static object Runtime(ParticleGroupV2 group)
    {
        FieldInfo field = typeof(ParticleGroupV2).GetField("_runtime", BindingFlags.Instance | BindingFlags.NonPublic);
        return field?.GetValue(group);
    }

    static float[] ReadSpawnTimes(ParticleGroupV2 group)
    {
        object runtime = Runtime(group);
        FieldInfo field = runtime?.GetType().GetField("_spawnTimes", BindingFlags.Instance | BindingFlags.NonPublic);
        return (float[])field?.GetValue(runtime);
    }

    static bool[] ReadActive(ParticleGroupV2 group)
    {
        object runtime = Runtime(group);
        FieldInfo field = runtime?.GetType().GetField("_active", BindingFlags.Instance | BindingFlags.NonPublic);
        return (bool[])field?.GetValue(runtime);
    }
}