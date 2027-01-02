using System.Collections.Generic;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

/// <summary>Refs #2742: Bless Shield (1243) H5 placement, playback, and left-shield attach.</summary>
public sealed class SkillVisualBlessShield2742EditModeTests
{
    const int BlessShield = 1243;
    const int CasterId = 1001;
    const int AllyTargetId = 88042;

    readonly List<GameObject> _objects = new List<GameObject>();
    static readonly DefaultEffectAttachmentResolver Resolver = new DefaultEffectAttachmentResolver();

    [OneTimeSetUp]
    public void BindSkillgrp() => EditModeSkillgrp.Bind();

    [TearDown]
    public void TearDown()
    {
        ControllerPacketServices.EditorClearGameWorldBinding();
        foreach (GameObject go in _objects)
            if (go != null)
                Object.DestroyImmediate(go);
        _objects.Clear();
        LogAssert.ignoreFailingMessages = false;
    }

    [Test]
    public void Bless_shield_1243_catalog_matches_h5_l2_1243_skill()
    {
        SkillVisualResolution r = SkillVisualRuntime.Catalog().Resolve(BlessShield, 1, _ => true);
        Assert.AreEqual(SkillVisualStatus.Ready, r.Status);
        Assert.AreEqual(SkillVisualCatalog.SourceH5Placement, r.Source);
        Assert.AreEqual("l2_1243_skill", r.VisualKey);
        Assert.AreEqual(2, r.Actions.Count);

        SkillVisualAction castA = r.Actions.Find(a => a.EffectClass == "m_u044_a");
        SkillVisualAction shotB = r.Actions.Find(a => a.EffectClass == "m_u044_b");
        Assert.NotNull(castA);
        Assert.NotNull(shotB);
        Assert.AreEqual("casting", castA.Phase);
        Assert.AreEqual(9, castA.AttachOn);
        Assert.IsFalse(castA.OnTarget);
        Assert.AreEqual(-1f, castA.OffsetZ, 0.001f);
        Assert.AreEqual("shot", shotB.Phase);
        Assert.AreEqual(3, shotB.AttachOn);
        Assert.IsTrue(shotB.OnTarget);
        Assert.IsTrue(shotB.OnMultiTarget);
        Assert.AreEqual(0.18f, shotB.OffsetZ, 0.001f);
        Assert.AreEqual(49152f, shotB.RotationPitch, 1f);
        Assert.AreEqual(0f, shotB.RotationYaw, 1f);
        Assert.AreEqual(0f, shotB.RotationRoll, 1f);
        Assert.AreEqual(EffectAttachmentPoint.LeftWeaponSocket, shotB.Attachment);
    }

    [Test]
    public void Bless_shield_builds_parts_for_self_cast()
    {
        PlayerEntity caster = LocalCaster("self-caster");
        int selfId = caster.Identity.Id;
        BindWorld(selfId, caster);
        AttachLeftShield(caster);

        CompositePart[] parts = BuildParts(caster, selfId);
        Assert.NotNull(FindPart(parts, "m_u044_a"));
        Assert.NotNull(FindPart(parts, "m_u044_b"));
    }

    [Test]
    public void Bless_shield_builds_parts_for_ally_cast()
    {
        PlayerEntity caster = LocalCaster("ally-caster");
        PlayerEntity ally = AllyTarget();
        AttachLeftShield(ally);
        BindWorld(AllyTargetId, ally);

        CompositePart[] parts = BuildParts(caster, AllyTargetId);
        CompositePart shot = FindPart(parts, "m_u044_b");
        Assert.NotNull(shot);
        Assert.IsTrue(shot.weaponSocketOnTarget);
    }

    [Test]
    public void Bless_shield_shot_attach_on_3_fails_loud_without_target_gear()
    {
        PlayerEntity caster = LocalCaster("caster");
        MonsterEntity bareTarget = BareTargetNpc();
        BindWorld(AllyTargetId, bareTarget);
        LogAssert.Expect(
            LogType.Error,
            new System.Text.RegularExpressions.Regex(
                "\\[SkillVisual\\] skill=1243 attach_on=3 field=left_weapon_socket"));

        CompositePart[] parts = BuildParts(caster, AllyTargetId);
        CompositePart shot = FindPart(parts, "m_u044_b");
        Assert.NotNull(shot);

        var ctx = new EffectResolveContext
        {
            CasterEntity = caster,
            CasterTransform = caster.transform,
            TargetEntity = bareTarget,
            TargetTransform = bareTarget.transform,
            WeaponSocketOnTarget = true,
            CastData = new MagicCastData { SkillId = BlessShield },
        };
        Assert.IsFalse(shot.TryResolveSpawn(Resolver, ctx, out _, out _));
    }

    GameObject NewObject(string name)
    {
        var go = new GameObject(name);
        _objects.Add(go);
        return go;
    }

    PlayerEntity LocalCaster(string name)
    {
        GameObject go = NewObject(name);
        PlayerEntity player = go.AddComponent<PlayerEntity>();
        player.Identity = new EntityIdentity
        {
            Id = CasterId,
            Name = name,
            EntityType = EntityType.Player,
            PlayerClass = 0,
        };
        player.Appearance = new PlayerAppearance { Sex = 0, CollisionHeight = 23f, CollisionRadius = 9f };
        go.AddComponent<CharacterController>();
        PlayerPawnCollisionApply.BindCharacterController(go, player.Appearance);
        return player;
    }

    MonsterEntity BareTargetNpc()
    {
        GameObject go = NewObject("bare-target");
        MonsterEntity npc = go.AddComponent<MonsterEntity>();
        npc.Identity = new EntityIdentity
        {
            Id = AllyTargetId,
            Name = "mob",
            EntityType = EntityType.Monster,
            NpcId = 0,
        };
        npc.Appearance = new Appearance { CollisionHeight = 23f / L2WorldUnits.UuPerMeter, CollisionRadius = 9f / L2WorldUnits.UuPerMeter };
        return npc;
    }

    PlayerEntity AllyTarget()
    {
        GameObject go = NewObject("ally");
        go.transform.position = new Vector3(6f, 0f, 0f);
        PlayerEntity ally = go.AddComponent<PlayerEntity>();
        ally.Identity = new EntityIdentity
        {
            Id = AllyTargetId,
            Name = "ally",
            EntityType = EntityType.Player,
            PlayerClass = 0,
        };
        ally.Appearance = new PlayerAppearance { Sex = 0, CollisionHeight = 23f, CollisionRadius = 9f };
        go.AddComponent<CharacterController>();
        PlayerPawnCollisionApply.BindCharacterController(go, ally.Appearance);
        return ally;
    }

    static void AttachLeftShield(Entity entity)
    {
        Gear gear = entity.gameObject.GetComponent<Gear>();
        if (gear == null)
            gear = entity.gameObject.AddComponent<Gear>();

        var hand = new GameObject("LeftHandBone");
        hand.transform.SetParent(entity.transform, false);
        var shield = new GameObject(Gear.weaponName + "_shield");
        shield.transform.SetParent(hand.transform, false);
        shield.transform.localPosition = new Vector3(0f, 1.1f, 0.2f);

        FieldInfo leftHandBone = typeof(Gear).GetField("_leftHandBone", BindingFlags.Instance | BindingFlags.NonPublic);
        leftHandBone.SetValue(gear, hand.transform);
    }

    void BindWorld(int targetId, Entity target)
    {
        GameObject worldGo = NewObject("world");
        World world = worldGo.AddComponent<World>();
        var entities = new WorldEntityRegistry<Entity>();
        if (target.Identity.EntityType == EntityType.Player)
            entities.RegisterPlayer(targetId, target);
        else
            entities.RegisterNpc(targetId, target);
        typeof(World).GetField("_entities", BindingFlags.Instance | BindingFlags.NonPublic)
            .SetValue(world, entities);
        ControllerPacketServices.Bind(gameWorld: world);
    }

    static CompositePart[] BuildParts(PlayerEntity caster, int targetId)
    {
        SkillVisualResolution resolution = SkillVisualRuntime.Catalog().Resolve(BlessShield, 1, _ => true);
        Assert.IsTrue(
            SkillVisualPlayback.TryBuildParts(caster, resolution, targetId, out CompositePart[] parts),
            "Bless Shield parts");
        return parts;
    }

    static CompositePart FindPart(CompositePart[] parts, string assetKey)
    {
        if (parts == null)
            return null;
        for (int i = 0; i < parts.Length; i++)
        {
            if (parts[i] != null && string.Equals(parts[i].name, assetKey, System.StringComparison.OrdinalIgnoreCase))
                return parts[i];
        }

        return null;
    }
}