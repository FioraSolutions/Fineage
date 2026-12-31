using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Reflection;
using Fineage.Net.Contract;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.TestTools;

/// <summary>
/// #2906: Sleep and other host-lived looping abnormal VFX must emit until the debuff flag clears.
/// </summary>
public sealed class SleepAve2906EditModeTests
{
    const BindingFlags Priv = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Static;

    readonly List<Object> _cleanup = new List<Object>();

    [TearDown]
    public void TearDown()
    {
        EffectBoneAliasTable.ClearTestOverride();
        for (int i = _cleanup.Count - 1; i >= 0; i--)
        {
            if (_cleanup[i] != null)
                Object.DestroyImmediate(_cleanup[i]);
        }

        _cleanup.Clear();
    }

    GameObject Track(GameObject go)
    {
        _cleanup.Add(go);
        return go;
    }

    [UnityTest]
    public IEnumerator Sleep_1069_wire_on_gremlin_skeleton_stays_live_for_ten_seconds_without_manual_tick()
    {
        GoldenDebuffRow sleepRow = DebuffAbnormalWire2223EditModeTests.GoldenDebuffRow.BySkillId(1069);
        GameObject pawn = Track(BuildGremlinPawn());
        Entity entity = pawn.GetComponent<Entity>();

        ApplyWireRow(entity, sleepRow);
        EntityAbnormalVisuals visuals = pawn.GetComponent<EntityAbnormalVisuals>();
        Assert.IsTrue(visuals.TryGetActiveFx(AbnormalAveFlags.Sleep, out GameObject sleepFx));

        float deadline = Time.realtimeSinceStartup + 10f;
        while (Time.realtimeSinceStartup < deadline)
        {
            yield return new WaitForSeconds(2f);
            Assert.IsTrue(sleepFx != null && sleepFx.activeInHierarchy, "Sleep AVE root must stay active");
            ParticleGroupV2[] groups = sleepFx.GetComponentsInChildren<ParticleGroupV2>(true);
            Assert.Greater(groups.Length, 0);
            for (int g = 0; g < groups.Length; g++)
            {
                Assert.IsTrue(groups[g].IsHostOwnedEmission, groups[g].name);
                Assert.IsTrue(groups[g].HasUnboundedEmissionWindow, groups[g].name + " emission window");
                Assert.Greater(groups[g].ActiveParticleCount, 0, groups[g].name + " live particles");
            }
        }
    }

    [Test]
    public void Sleep_ave_spawn_sets_unbounded_emission_on_particle_group()
    {
        GameObject pawn = Track(BuildGremlinPawn());
        Entity entity = pawn.GetComponent<Entity>();
        ApplyWireRow(entity, DebuffAbnormalWire2223EditModeTests.GoldenDebuffRow.BySkillId(1069));
        EntityAbnormalVisuals visuals = pawn.GetComponent<EntityAbnormalVisuals>();
        Assert.IsTrue(visuals.TryGetActiveFx(AbnormalAveFlags.Sleep, out GameObject sleepFx));

        ParticleGroupV2 group = sleepFx.GetComponentInChildren<ParticleGroupV2>(true);
        Assert.IsNotNull(group);
        Assert.IsTrue(group.IsHostOwnedEmission);
        Assert.IsTrue(group.HasUnboundedEmissionWindow);
        Assert.IsFalse(group.IsComplete);
    }

    [Test]
    public void Sleep_a_u004_without_host_bind_drains_after_about_two_seconds()
    {
        GameObject prefab = Resources.Load<GameObject>(AbnormalVisualCatalog.SleepPrefabPath);
        Assert.IsNotNull(prefab);
        GameObject instance = Track(Object.Instantiate(prefab));
        instance.SetActive(true);
        L2Particle particle = instance.GetComponent<L2Particle>();
        Assert.IsNotNull(particle);
        particle.Play();

        ParticleGroupV2 group = instance.GetComponentInChildren<ParticleGroupV2>(true);
        Assert.IsNotNull(group);
        Assert.IsFalse(group.IsHostOwnedEmission);

        float baseNow = Time.realtimeSinceStartup;
        float t = 0f;
        while (t < 3f)
        {
            t += 0.25f;
            group.TickAt(baseNow + t);
        }

        Assert.IsTrue(group.IsComplete, "cast-window Sleep must drain by ~2s without host bind");
        Assert.AreEqual(0, group.ActiveParticleCount);
    }

    [Test]
    public void Sleep_ave_clears_when_entity_clears_abnormal_state()
    {
        GameObject pawn = Track(BuildGremlinPawn());
        Entity entity = pawn.GetComponent<Entity>();
        ApplyWireRow(entity, DebuffAbnormalWire2223EditModeTests.GoldenDebuffRow.BySkillId(1069));
        EntityAbnormalVisuals visuals = pawn.GetComponent<EntityAbnormalVisuals>();
        Assert.IsTrue(visuals.TryGetActiveFx(AbnormalAveFlags.Sleep, out _));

        entity.ClearAbnormalState();
        Assert.IsFalse(visuals.TryGetActiveFx(AbnormalAveFlags.Sleep, out _));
        Assert.AreEqual(0, visuals.ActiveFxCount);
    }

    [Test]
    public void Sleep_ave_clears_when_debuff_row_removed()
    {
        GameObject pawn = Track(BuildGremlinPawn());
        Entity entity = pawn.GetComponent<Entity>();
        ApplyWireRow(entity, DebuffAbnormalWire2223EditModeTests.GoldenDebuffRow.BySkillId(1069));
        EntityAbnormalVisuals visuals = pawn.GetComponent<EntityAbnormalVisuals>();
        Assert.IsTrue(visuals.TryGetActiveFx(AbnormalAveFlags.Sleep, out GameObject sleepFx));

        entity.ReplaceTargetEffects(System.Array.Empty<EffectHolder>());
        visuals.SyncNow();

        Assert.IsFalse(visuals.TryGetActiveFx(AbnormalAveFlags.Sleep, out _));
        Assert.IsTrue(sleepFx == null || !sleepFx.activeInHierarchy);
    }

    [Test]
    public void Renewed_sleep_keeps_same_effect_instance()
    {
        GameObject pawn = Track(BuildGremlinPawn());
        Entity entity = pawn.GetComponent<Entity>();
        GoldenDebuffRow row = DebuffAbnormalWire2223EditModeTests.GoldenDebuffRow.BySkillId(1069);

        ApplyWireRow(entity, row);
        EntityAbnormalVisuals visuals = pawn.GetComponent<EntityAbnormalVisuals>();
        Assert.IsTrue(visuals.TryGetActiveFx(AbnormalAveFlags.Sleep, out GameObject first));

        ApplyWireRow(entity, row);
        Assert.IsTrue(visuals.TryGetActiveFx(AbnormalAveFlags.Sleep, out GameObject second));
        Assert.AreSame(first, second);
    }

    [Test]
    public void Sleep_and_root_coexist_and_clear_independently()
    {
        GameObject pawn = Track(BuildGremlinPawn());
        Entity entity = pawn.GetComponent<Entity>();
        var sleepRow = DebuffAbnormalWire2223EditModeTests.GoldenDebuffRow.BySkillId(1069);
        var rootRow = DebuffAbnormalWire2223EditModeTests.GoldenDebuffRow.BySkillId(1201);

        var both = BuildEffectsFromRow(sleepRow);
        both.AddRange(BuildEffectsFromRow(rootRow));
        entity.ReplaceTargetEffects(both);

        EntityAbnormalVisuals visuals = pawn.GetComponent<EntityAbnormalVisuals>();
        Assert.IsTrue(visuals.TryGetActiveFx(AbnormalAveFlags.Sleep, out _));
        Assert.IsTrue(visuals.TryGetActiveFx(AbnormalAveFlags.Root, out _));

        entity.ReplaceTargetEffects(BuildEffectsFromRow(rootRow));
        visuals.SyncNow();
        Assert.IsFalse(visuals.TryGetActiveFx(AbnormalAveFlags.Sleep, out _));
        Assert.IsTrue(visuals.TryGetActiveFx(AbnormalAveFlags.Root, out _));

        entity.ReplaceTargetEffects(System.Array.Empty<EffectHolder>());
        visuals.SyncNow();
        Assert.IsFalse(visuals.TryGetActiveFx(AbnormalAveFlags.Root, out _));
    }

    [Test]
    public void Pooled_l2_particle_cast_after_host_ave_clears_host_bind_and_uses_cast_window()
    {
        GameObject prefab = Resources.Load<GameObject>(AbnormalVisualCatalog.SleepPrefabPath);
        GameObject instance = Track(Object.Instantiate(prefab));
        L2Particle particle = instance.GetComponent<L2Particle>();

        AbnormalLoopEffectPlayback.BindHostAndPlayInactive(particle);
        ParticleGroupV2 group = instance.GetComponentInChildren<ParticleGroupV2>(true);
        Assert.IsTrue(group.HasUnboundedEmissionWindow);

        particle.ClearLifetimeHostBinding();
        instance.SetActive(true);
        particle.Play();
        Assert.IsFalse(group.IsHostOwnedEmission);
        Assert.IsFalse(group.HasUnboundedEmissionWindow);

        float baseNow = Time.realtimeSinceStartup;
        float t = 0f;
        while (t < 3f)
        {
            t += 0.25f;
            group.TickAt(baseNow + t);
        }

        Assert.IsTrue(group.IsComplete);
    }

    [Test]
    public void Host_owned_bleeding_burst_does_not_respawn_when_uc_respawn_is_false()
    {
        GameObject prefab = Resources.Load<GameObject>(AbnormalVisualCatalog.BleedingPrefabPath);
        GameObject instance = Track(Object.Instantiate(prefab));
        instance.SetActive(false);
        L2Particle particle = instance.GetComponent<L2Particle>();
        particle.BindLifetimeToHost();
        particle.Setup(null, null, instance.transform);
        instance.SetActive(true);
        particle.Play();

        ParticleGroupV2 group = instance.GetComponentInChildren<ParticleGroupV2>(true);
        var so = new SerializedObject(group);
        Assert.IsFalse(so.FindProperty("_respawnDeadParticles").boolValue);

        float baseNow = Time.realtimeSinceStartup;
        float t = 0f;
        while (t < 5f)
        {
            t += 0.25f;
            group.TickAt(baseNow + t);
        }

        Assert.IsTrue(group.IsComplete);
        Assert.AreEqual(0, group.ActiveParticleCount);
    }

    [UnityTest]
    public IEnumerator Every_loop_abnormal_with_uc_respawn_true_stays_live_for_ten_seconds()
    {
        AbnormalVisualDescriptor[] descriptors = AbnormalVisualCatalog.AllDescriptors;
        for (int i = 0; i < descriptors.Length; i++)
        {
            AbnormalVisualDescriptor desc = descriptors[i];
            if (desc.Playback != AbnormalVisualPlayback.Loop || desc.Kind != AbnormalVisualKind.Prefab)
            {
                continue;
            }

            if (!LoopPrefabExpectsRespawn(desc))
            {
                continue;
            }

            GameObject pawn = Track(new GameObject("loop-" + desc.InterludeName));
            Entity entity = pawn.AddComponent<Entity>();
            var head = new GameObject("Bip01 head");
            head.transform.SetParent(pawn.transform, false);
            entity.SetAbnormalEffectMask(desc.NormalBitMask);

            EntityAbnormalVisuals visuals = pawn.GetComponent<EntityAbnormalVisuals>();
            Assert.IsTrue(visuals.TryGetActiveFx(desc.Flag, out GameObject fx), desc.InterludeName);

            float deadline = Time.realtimeSinceStartup + 10f;
            while (Time.realtimeSinceStartup < deadline)
            {
                yield return null;
                ParticleGroupV2[] groups = fx.GetComponentsInChildren<ParticleGroupV2>(true);
                int live = 0;
                for (int g = 0; g < groups.Length; g++)
                {
                    live += groups[g].ActiveParticleCount;
                }

                Assert.Greater(live, 0, desc.InterludeName + " must keep live particles");
            }
        }
    }

    static bool LoopPrefabExpectsRespawn(AbnormalVisualDescriptor desc)
    {
        string cls = Path.GetFileName(desc.ResourcePath);
        string ucPath = Path.Combine(Application.dataPath, "Resources", "Data", "Effects", "ave", cls, cls + ".uc");
        if (!File.Exists(ucPath))
        {
            return true;
        }

        string uc = File.ReadAllText(ucPath);
        if (uc.Contains("RespawnDeadParticles=False", System.StringComparison.Ordinal))
        {
            return false;
        }

        return true;
    }

    static GameObject BuildGremlinPawn()
    {
        GameObject pawn = new GameObject("gremlin_m00");
        Entity entity = pawn.AddComponent<Entity>();
        var skeleton = new GameObject("gremlin_m00_render");
        skeleton.transform.SetParent(pawn.transform, false);
        var mesh = new Mesh { name = "gremlin_m00" };
        skeleton.AddComponent<SkinnedMeshRenderer>().sharedMesh = mesh;
        var head = new GameObject("Bip01 head");
        head.transform.SetParent(pawn.transform, false);
        return pawn;
    }

    static void ApplyWireRow(Entity entity, DebuffAbnormalWire2223EditModeTests.GoldenDebuffRow row)
    {
        entity.ReplaceTargetEffects(BuildEffectsFromRow(row));
    }

    static List<EffectHolder> BuildEffectsFromRow(DebuffAbnormalWire2223EditModeTests.GoldenDebuffRow row)
    {
        return DecodeWireDto(row.PeerHex).ListEffect;
    }

    static AbnormalStatusUpdateDto DecodeWireDto(string hex)
    {
        byte[] payload = WireHexToBytes(hex);
        AbnormalStatusUpdateNetMsg msg = NetCodec.DecodeAbnormalStatusUpdate(payload);
        var effects = new NetAbnormalEffect[msg.Effects.Length];
        for (int i = 0; i < effects.Length; i++)
        {
            AbnormalEffectNet e = msg.Effects[i] ?? new AbnormalEffectNet();
            effects[i] = new NetAbnormalEffect
            {
                Id = e.Id,
                Value = e.Value,
                DurationSeconds = e.DurationSeconds,
                Slot = e.Slot,
                Visual = e.Visual,
            };
        }

        return AbnormalStatusUpdateDto.FromZoneEffects(msg.ObjectId, effects);
    }

    static byte[] WireHexToBytes(string hex)
    {
        var bytes = new byte[hex.Length / 2];
        for (int i = 0; i < bytes.Length; i++)
        {
            bytes[i] = byte.Parse(hex.Substring(i * 2, 2), NumberStyles.HexNumber, CultureInfo.InvariantCulture);
        }

        return bytes;
    }
}