using System;
using System.Collections.Generic;
using System.Globalization;
using NUnit.Framework;
using NUnit.Framework.Constraints;
using UnityEditor;
using UnityEngine;
using Fineage.Net.Contract;
using GoldenDebuffRow = DebuffAbnormalWire2223EditModeTests.GoldenDebuffRow;

/// <summary>
/// Refs #2736: Sleep and other CC abnormal VFX on monsters (Gremlin bounds) from
/// <see cref="AbnormalStatusUpdate"/> effect rows and <c>NpcInfo</c> abnormal visual masks.
/// </summary>
public sealed class SleepMobAve2736EditModeTests
{
    const string GremlinPrefab =
        "Assets/Resources/Data/Animations/LineageMonsters/gremlin_m00/gremlin_m00.prefab";

    readonly List<UnityEngine.Object> _cleanup = new List<UnityEngine.Object>();
    StatusApplyService _previousStatus;

    [TearDown]
    public void TearDown()
    {
        ApplyServices.Bind(status: _previousStatus);
        for (int i = _cleanup.Count - 1; i >= 0; i--)
        {
            if (_cleanup[i] != null)
                UnityEngine.Object.DestroyImmediate(_cleanup[i]);
        }

        _cleanup.Clear();
    }

    GameObject Track(GameObject go)
    {
        _cleanup.Add(go);
        return go;
    }

    [Test]
    public void Gremlin_prefab_sleep_wire_attaches_moon_at_e_bone_alias()
    {
        GameObject pawn = Track(SpawnGremlinMonsterPawn());
        Entity entity = pawn.GetComponent<MonsterEntity>();
        ApplySleepWire(entity);

        AssertSleepFxAboveHead(entity);
    }

    [Test]
    public void Gremlin_prefab_sleep_npcinfo_mask_only_shows_moon()
    {
        GameObject pawn = Track(SpawnGremlinMonsterPawn());
        Entity entity = pawn.GetComponent<MonsterEntity>();
        entity.Appearance.AbnormalVisualEffectMask = 0x00000080u;
        EntityAbnormalPresenceWire.ApplyAppearanceMask(entity);

        AssertSleepFxAboveHead(entity);
        Assert.AreEqual(0, entity.TargetEffects.Count, "mask-only path must not require effect rows");
    }

    [Test]
    public void Gremlin_sleep_clears_on_mask_zero_and_empty_effect_row()
    {
        GameObject pawn = Track(SpawnGremlinMonsterPawn());
        Entity entity = pawn.GetComponent<MonsterEntity>();
        ApplySleepWire(entity);
        EntityAbnormalVisuals visuals = entity.GetComponent<EntityAbnormalVisuals>();
        Assert.IsTrue(visuals.TryGetActiveFx(AbnormalAveFlags.Sleep, out _));

        entity.Appearance.AbnormalVisualEffectMask = 0u;
        EntityAbnormalPresenceWire.ApplyAppearanceMask(entity);
        entity.ReplaceTargetEffects(System.Array.Empty<EffectHolder>());
        Assert.IsFalse(visuals.TryGetActiveFx(AbnormalAveFlags.Sleep, out _));
    }

    [TestCase(92, AbnormalAveFlags.Stun)]
    [TestCase(1201, AbnormalAveFlags.Root)]
    [TestCase(1064, AbnormalAveFlags.Silence)]
    public void Gremlin_prefab_cc_golden_wire_does_not_regress_other_ave_loops(int skillId, AbnormalAveFlags expectedFlag)
    {
        GameObject pawn = Track(SpawnGremlinMonsterPawn());
        Entity entity = pawn.GetComponent<MonsterEntity>();
        GoldenDebuffRow row = GoldenDebuffRow.BySkillId(skillId);
        entity.ReplaceTargetEffects(DecodeWireRow(row.PeerHex).ListEffect);

        EntityAbnormalVisuals visuals = entity.GetComponent<EntityAbnormalVisuals>();
        Assert.AreEqual(expectedFlag, visuals.ActiveFlags & expectedFlag);
        Assert.IsTrue(visuals.TryGetActiveFx(expectedFlag, out GameObject fx), row.Label);
        Assert.IsNotNull(fx);
        Assert.IsFalse(visuals.TryGetActiveFx(AbnormalAveFlags.Sleep, out _), "other CC must not leave Sleep active");
    }

    [Test]
    public void Spawn_reset_then_pending_sleep_replays_with_active_fx()
    {
        GoldenDebuffRow sleepRow = GoldenDebuffRow.BySkillId(1069);
        AbnormalStatusUpdateDto dto = DecodeWireRow(sleepRow.PeerHex);
        const int objectId = 2736001;

        _previousStatus = ApplyServices.Status;
        var status = new StatusApplyService(new NullLateBound<BufferPanel>());
        ApplyServices.Bind(status: status);
        QueueApplyIncomingPacketServices.Bind(applyQueue: new PacketApplyQueue(new InlinePump()));
        dto.ObjectId = objectId;

        status.ApplyPeerAbnormalStatusUpdate(dto);
        Assert.AreEqual(1, PendingPeerCount(status));

        GameObject pawn = Track(SpawnGremlinMonsterPawn());
        MonsterEntity entity = pawn.GetComponent<MonsterEntity>();
        entity.Identity.Id = objectId;
        EntitySpawnShared.ResetNpcRuntimeForSpawn(entity);

        AbnormalStatusUpdateApplyIncomingPacketServices.FlushPendingPeerAbnormals(objectId);
        Assert.AreEqual(0, PendingPeerCount(status));

        AssertSleepFxAboveHead(entity);
    }

    static void AssertSleepFxAboveHead(Entity entity)
    {
        EntityAbnormalVisuals visuals = entity.GetComponent<EntityAbnormalVisuals>();
        Assert.IsNotNull(visuals);
        Assert.IsTrue(visuals.TryGetActiveFx(AbnormalAveFlags.Sleep, out GameObject sleepFx));
        Assert.IsNotNull(sleepFx);
        Assert.IsTrue(sleepFx.activeInHierarchy);

        Transform head = EffectBoneAliasResolver.ResolveHeadBone(entity.transform);
        Assert.IsNotNull(head, "Gremlin prefab must expose a head bone for AVE alias attach");
        Assert.AreEqual(head, sleepFx.transform.parent, "Sleep moon must parent to resolved head / e_bone");

        float aliasY = 10.2f / L2WorldUnits.UuPerMeter;
        Vector3 expectedOffset = entity.transform.rotation * new Vector3(0f, aliasY, 0f);
        Assert.That(
            sleepFx.transform.position,
            Is.EqualTo(head.position + expectedOffset).Within(0.02f),
            "Gremlin e_bone Z offset from EffectBoneAlias.tsv");
    }

    static GameObject SpawnGremlinMonsterPawn()
    {
        GameObject prototype = AssetDatabase.LoadAssetAtPath<GameObject>(GremlinPrefab);
        Assert.IsNotNull(prototype, GremlinPrefab);
        GameObject instance = UnityEngine.Object.Instantiate(prototype);
        MonsterEntity entity = instance.GetComponentInChildren<MonsterEntity>(true);
        Assert.IsNotNull(entity, "Gremlin prefab must carry MonsterEntity");
        if (entity.Appearance == null)
            entity.Appearance = new Appearance();
        entity.Appearance.CollisionHeight = 0.35f;
        entity.Appearance.CollisionRadius = 0.15f;
        entity.Identity ??= new EntityIdentity();
        entity.Identity.EntityType = EntityType.Monster;
        instance.SetActive(true);
        return instance;
    }

    static void ApplySleepWire(Entity entity) =>
        entity.ReplaceTargetEffects(DecodeWireRow(GoldenDebuffRow.BySkillId(1069).PeerHex).ListEffect);

    static AbnormalStatusUpdateDto DecodeWireRow(string hex)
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

        return AbnormalStatusUpdateDto.FromZoneEffects(0, effects);
    }

    static byte[] WireHexToBytes(string hex)
    {
        var bytes = new byte[hex.Length / 2];
        for (int i = 0; i < bytes.Length; i++)
            bytes[i] = byte.Parse(hex.Substring(i * 2, 2), NumberStyles.HexNumber, CultureInfo.InvariantCulture);
        return bytes;
    }

    static int PendingPeerCount(StatusApplyService status)
    {
        var field = typeof(StatusApplyService).GetField(
            "_pendingPeers",
            System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
        var dict = field.GetValue(status) as Dictionary<int, AbnormalStatusUpdateDto>;
        return dict?.Count ?? 0;
    }

    sealed class InlinePump : IMainThreadApplyPump
    {
<<<<<<< HEAD
        public void QueueOnMainThread(Action action) => action();
=======
        public void QueueOnMainThread(System.Action action) => action();
>>>>>>> origin/dev
    }

    sealed class NullLateBound<T> : ILateBound<T> where T : class
    {
        public T Value => null;
    }
}