using System.Collections.Generic;
using System.Reflection;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.TestTools;

public sealed class ParticleRespawnPhaseEditModeTests
{
    const string QuestArrowPath = "Data/Effects/e_u088_a/e_u088_a";
    const string WarmupPath = "Data/Effects/world/we_e171203399e4cb0c/we_e171203399e4cb0c";

    [Test]
    public void Waiting_slot_that_stayed_empty_for_several_ticks_starts_new_particle_at_now()
    {
        GameObject prefab = Resources.Load<GameObject>(QuestArrowPath);
        Assert.IsNotNull(prefab, QuestArrowPath);
        GameObject instance = Object.Instantiate(prefab);
        try
        {
            LogAssert.ignoreFailingMessages = true;
            ParticleGroupV2 group = FindNamed(instance, "MeshEmitter12");
            AddSecondSlot(group);
            SetFloat(group, "_startDelay", 0f);
            SetFloat(group, "_countPerSecond", 1f);
            SetInt(group, "_maxCount", 2);
            SetBool(group, "_isBurstSpawning", false);
            SetBool(group, "_respawnDeadParticles", true);
            SetFloat(group, "_relativeWarmupTime", 0f);

            L2Particle particle = instance.GetComponent<L2Particle>();
            particle.BindLifetimeToHost();
            float playAt = Time.realtimeSinceStartup;
            particle.Play();

            const float lifetime = 2f;
            float now = playAt;
            float dt = 0.05f;
            var births = new List<float>();
            float reusedAt = float.NaN;
            float reusedBirth = float.NaN;
            int emptyTicksAfterDeath = 0;
            bool sawDeath = false;
            float firstDeathAt = float.NaN;

            for (int i = 0; i < 400; i++)
            {
                now += dt;
                group.TickAt(now);
                float[] times = ReadSpawnTimes(group);
                bool[] active = ReadActive(group);
                if (times == null || active == null || times.Length < 2)
                    continue;

                if (!sawDeath)
                {
                    for (int s = 0; s < times.Length; s++)
                    {
                        if (!active[s] && times[s] > 0f && now - times[s] >= lifetime - 1e-3f)
                        {
                            sawDeath = true;
                            firstDeathAt = times[s] + lifetime;
                        }
                    }
                }
                else if (float.IsNaN(reusedAt))
                {
                    int activeCount = 0;
                    for (int s = 0; s < active.Length; s++) if (active[s]) activeCount++;
                    bool reused = false;
                    for (int s = 0; s < times.Length; s++)
                    {
                        if (active[s] && times[s] > firstDeathAt + 0.2f)
                        {
                            reused = true;
                            reusedAt = now;
                            reusedBirth = times[s];
                        }
                    }
                    if (!reused)
                        emptyTicksAfterDeath++;
                }
            }

            Assert.IsTrue(sawDeath, "Expected a slot to die");
            Assert.IsFalse(float.IsNaN(reusedAt), "Expected the waiting slot to be reused");
            Assert.GreaterOrEqual(emptyTicksAfterDeath, 3, "Slot should stay empty for several ticks before reuse");
            Assert.AreEqual(reusedAt, reusedBirth, 1e-3f,
                $"Waiting slot reused at t={reusedAt:F4} but birth={reusedBirth:F4} (phase snap)");
            Debug.Log($"[RespawnWait] deathAt={firstDeathAt:F4} reusedAt={reusedAt:F4} birth={reusedBirth:F4} emptyTicks={emptyTicksAfterDeath}");
        }
        finally
        {
            LogAssert.ignoreFailingMessages = false;
            Object.DestroyImmediate(instance);
        }
    }

    [Test]
    public void Replay_after_stop_starts_first_particles_at_age_zero()
    {
        GameObject prefab = Resources.Load<GameObject>(QuestArrowPath);
        Assert.IsNotNull(prefab, QuestArrowPath);
        GameObject instance = Object.Instantiate(prefab);
        try
        {
            LogAssert.ignoreFailingMessages = true;
            L2Particle particle = instance.GetComponent<L2Particle>();
            particle.BindLifetimeToHost();
            float playAt = Time.realtimeSinceStartup;
            particle.Play();
            ParticleGroupV2 ar00 = FindNamed(instance, "MeshEmitter12");

            float now = playAt;
            for (int i = 0; i < 40; i++)
            {
                now += 0.05f;
                ar00.TickAt(now);
            }
            float midBirth = ReadStoredBirth(ar00);
            Assert.Greater(midBirth, 0f, "First play should have spawned Ar00");

            ar00.StopPart();
            now += 10f;
            particle.Play();
            float replayTick = now;
            float spawnedBirth = float.NaN;
            float spawnedAt = float.NaN;
            for (int i = 0; i < 40; i++)
            {
                now += 0.05f;
                ar00.TickAt(now);
                float birth = ReadStoredBirth(ar00);
                bool[] active = ReadActive(ar00);
                bool any = false;
                if (active != null)
                    for (int s = 0; s < active.Length; s++) if (active[s]) any = true;
                if (any && birth > midBirth + 0.5f)
                {
                    spawnedBirth = ReadShaderStart(ar00);
                    spawnedAt = now;
                    break;
                }
            }

            Assert.IsFalse(float.IsNaN(spawnedBirth), "Replay did not spawn Ar00");
            float age = spawnedAt - spawnedBirth;
            Assert.LessOrEqual(age, 0.05f + 1e-3f,
                $"Replay particle age {age:F4}s at tick {spawnedAt:F4}, shaderStart={spawnedBirth:F4}, replay began near {replayTick:F4}");
            Assert.AreEqual(spawnedAt, spawnedBirth, 0.05f + 1e-3f);
            Debug.Log($"[RespawnReplay] midBirth={midBirth:F4} replayTick={replayTick:F4} spawnedAt={spawnedAt:F4} shaderStart={spawnedBirth:F4} age={age:F4}");
        }
        finally
        {
            LogAssert.ignoreFailingMessages = false;
            Object.DestroyImmediate(instance);
        }
    }

    [Test]
    public void Warmup_respawns_stay_spaced_by_one_lifetime()
    {
        GameObject prefab = Resources.Load<GameObject>(WarmupPath);
        Assert.IsNotNull(prefab, WarmupPath);
        GameObject instance = Object.Instantiate(prefab);
        try
        {
            LogAssert.ignoreFailingMessages = true;
            L2Particle particle = instance.GetComponent<L2Particle>();
            Assert.IsNotNull(particle);
            particle.BindLifetimeToHost();
            float playAt = Time.realtimeSinceStartup;
            particle.Play();

            ParticleGroupV2 group = instance.GetComponentInChildren<ParticleGroupV2>(true);
            Assert.IsNotNull(group);
            float lifetime = ReadLifetime(group);
            Assert.Greater(lifetime, 0.1f);

            float now = playAt;
            float dt = 0.016f;
            var births = new List<float>();
            float prev = float.NaN;
            for (int i = 0; i < 4000 && births.Count < 12; i++)
            {
                now += dt;
                group.TickAt(now);
                float birth = ReadStoredBirth(group);
                if (float.IsNaN(birth) || birth <= 0f)
                    continue;
                if (float.IsNaN(prev) || Mathf.Abs(birth - prev) > 1e-4f)
                {
                    births.Add(birth);
                    prev = birth;
                }
            }

            Assert.GreaterOrEqual(births.Count, 11, "Need the initial birth plus 10 respawns");
            for (int i = 1; i < births.Count; i++)
            {
                float spacing = births[i] - births[i - 1];
                Assert.AreEqual(lifetime, spacing, 1e-3f,
                    $"Respawn {i} spacing {spacing:F4}s != lifetime {lifetime:F4}s. births=" + string.Join(",", births));
            }
            Debug.Log($"[RespawnWarmup] lifetime={lifetime:F4} births=" + string.Join(",", births));
        }
        finally
        {
            LogAssert.ignoreFailingMessages = false;
            Object.DestroyImmediate(instance);
        }
    }

    static ParticleGroupV2 FindNamed(GameObject root, string name)
    {
        foreach (ParticleGroupV2 g in root.GetComponentsInChildren<ParticleGroupV2>(true))
            if (g.name == name) return g;
        Assert.Fail("Missing " + name);
        return null;
    }

    static void AddSecondSlot(ParticleGroupV2 group)
    {
        Renderer source = group.GetComponentInChildren<Renderer>(true);
        Assert.IsNotNull(source);
        GameObject clone = Object.Instantiate(source.gameObject, source.transform.parent);
        clone.name = source.gameObject.name + "_TestSlot";
        clone.SetActive(false);
        var so = new SerializedObject(group);
        SerializedProperty particles = so.FindProperty("_particles");
        particles.arraySize = 2;
        particles.GetArrayElementAtIndex(0).objectReferenceValue = source;
        particles.GetArrayElementAtIndex(1).objectReferenceValue = clone.GetComponent<Renderer>();
        so.ApplyModifiedPropertiesWithoutUndo();
    }

    static void SetFloat(Object target, string field, float value)
    {
        var so = new SerializedObject(target);
        so.FindProperty(field).floatValue = value;
        so.ApplyModifiedPropertiesWithoutUndo();
    }

    static void SetInt(Object target, string field, int value)
    {
        var so = new SerializedObject(target);
        so.FindProperty(field).intValue = value;
        so.ApplyModifiedPropertiesWithoutUndo();
    }

    static void SetBool(Object target, string field, bool value)
    {
        var so = new SerializedObject(target);
        so.FindProperty(field).boolValue = value;
        so.ApplyModifiedPropertiesWithoutUndo();
    }

    static object Runtime(ParticleGroupV2 group)
    {
        FieldInfo field = typeof(ParticleGroupV2).GetField("_runtime", BindingFlags.Instance | BindingFlags.NonPublic);
        return field.GetValue(group);
    }

    static float[] ReadSpawnTimes(ParticleGroupV2 group)
    {
        object runtime = Runtime(group);
        if (runtime == null) return null;
        FieldInfo field = runtime.GetType().GetField("_spawnTimes", BindingFlags.Instance | BindingFlags.NonPublic);
        return (float[])field.GetValue(runtime);
    }

    static bool[] ReadActive(ParticleGroupV2 group)
    {
        object runtime = Runtime(group);
        if (runtime == null) return null;
        FieldInfo field = runtime.GetType().GetField("_active", BindingFlags.Instance | BindingFlags.NonPublic);
        return (bool[])field.GetValue(runtime);
    }

    static float ReadStoredBirth(ParticleGroupV2 group)
    {
        float[] times = ReadSpawnTimes(group);
        bool[] active = ReadActive(group);
        if (times == null) return float.NaN;
        for (int i = 0; i < times.Length; i++)
        {
            if (active != null && i < active.Length && active[i] && times[i] > 0f)
                return times[i];
        }
        return float.NaN;
    }

    static float ReadShaderStart(ParticleGroupV2 group)
    {
        int startId = Shader.PropertyToID("_StartTime");
        foreach (Renderer r in group.GetComponentsInChildren<Renderer>(true))
        {
            if (!r.gameObject.activeInHierarchy) continue;
            var block = new MaterialPropertyBlock();
            r.GetPropertyBlock(block);
            if (block.HasFloat(startId)) return block.GetFloat(startId);
        }
        return float.NaN;
    }

    static float ReadLifetime(ParticleGroupV2 group)
    {
        object runtime = Runtime(group);
        FieldInfo field = runtime.GetType().GetField("_particleLifetime", BindingFlags.Instance | BindingFlags.NonPublic);
        return (float)field.GetValue(runtime);
    }
}
