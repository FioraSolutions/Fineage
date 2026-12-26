using System.Collections.Generic;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

/// <summary>
/// Refs #2866: l2_1090_skill (Vampiric Claw / Life Drain family) hit trailer and return orbs.
/// </summary>
public sealed class SkillVisualL21090VampiricEditModeTests
{
    const int VampiricClaw = 1234;
    const int WindStrike = 1177;
    const int TargetNpcId = 88002;
    const float Uu = 52.5f;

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
        player.Identity = new EntityIdentity { Id = 1001, Name = name, EntityType = EntityType.Player, PlayerClass = 0 };
        player.Appearance = new PlayerAppearance { Sex = 0, CollisionHeight = 23f, CollisionRadius = 9f };
        go.AddComponent<CharacterController>();
        PlayerPawnCollisionApply.BindCharacterController(go, player.Appearance);
        go.transform.position = Vector3.zero;
        return player;
    }

    MonsterEntity TargetNpc(Vector3 worldPos)
    {
        GameObject go = NewObject("target-mob");
        go.transform.position = worldPos;
        MonsterEntity npc = go.AddComponent<MonsterEntity>();
        npc.Identity = new EntityIdentity { Id = TargetNpcId, Name = "mob", EntityType = EntityType.Monster, NpcId = 0 };
        // NPC Appearance collision is in meters (see RetailPawnCylinder); 23 UU half-height ≈ humanoid mob.
        float halfHeightM = 23f / Uu;
        float radiusM = 9f / Uu;
        npc.Appearance = new Appearance { CollisionHeight = halfHeightM, CollisionRadius = radiusM };
        return npc;
    }

    static void RegisterTarget(World world, Entity target)
    {
        var entities = new WorldEntityRegistry<Entity>();
        entities.RegisterNpc(target.Identity.Id, target);
        FieldInfo field = typeof(World).GetField("_entities", BindingFlags.Instance | BindingFlags.NonPublic);
        field.SetValue(world, entities);
    }

    static SkillVisualResolution Resolve(int skillId)
    {
        SkillVisualResolution r = SkillVisualRuntime.Catalog().Resolve(skillId, 1, _ => true);
        Assert.AreEqual(SkillVisualPlaybackOverrides.VisualL2_1090Skill, r.VisualKey, "skill " + skillId);
        return r;
    }

    static CompositePart[] BuildParts(PlayerEntity caster, int targetId, World world = null)
    {
        if (world != null)
            ControllerPacketServices.Bind(gameWorld: world);

        SkillVisualResolution resolution = Resolve(VampiricClaw);
        Assert.IsTrue(
            SkillVisualPlayback.TryBuildParts(caster, resolution, targetId, out CompositePart[] parts),
            "Vampiric Claw parts must build when the target exists");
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

    static Vector3 SpawnWorldOnTarget(Entity target, CompositePart part, int skillId)
    {
        SkillVisualResolution r = Resolve(VampiricClaw);
        SkillVisualAction row = r.Actions.Find(a => a.EffectClass == part.name);
        Assert.NotNull(row, "catalog row for " + part.name);
        Assert.IsTrue(
            SkillVisualPlayback.TryResolveOffset(row, target, skillId, out Vector3 offset),
            "offset must resolve on target");

        var ctx = new EffectResolveContext
        {
            TargetEntity = target,
            TargetTransform = target.transform
        };
        Assert.IsTrue(Resolver.Resolve(part.spawnAttachmentPoint, ctx, out Transform follow, out Vector3 anchor));
        return anchor + follow.TransformVector(offset);
    }

    static float DistanceXZ(Vector3 a, Vector3 b)
    {
        a.y = 0f;
        b.y = 0f;
        return Vector3.Distance(a, b);
    }

    [Test]
    public void Catalog_rows_for_m_u003_c_and_m_u003_b_match_h5_placement_dump()
    {
        SkillVisualResolution r = Resolve(VampiricClaw);
        SkillVisualAction c = r.Actions.Find(a => a.EffectClass == "m_u003_c");
        SkillVisualAction b = r.Actions.Find(a => a.EffectClass == "m_u003_b");
        Assert.NotNull(c);
        Assert.NotNull(b);
        Assert.AreEqual("shot", c.Phase);
        Assert.AreEqual(9, c.AttachOn, "attach_on=9 is trail in the H5 catalog, not TargetOverHead enum 9");
        Assert.IsFalse(c.OnTarget, "bSpawnOnTarget=0 on m_u003_c");
        Assert.AreEqual(1f, c.OffsetZ, 0.001f);
        Assert.IsTrue(c.RelativeToCylinder);
        Assert.IsFalse(b.OnTarget, "both m_u003_b rows carry bSpawnOnTarget=0 in placement data");
    }

    [Test]
    public void M_u003_c_spawns_on_target_nameplate_not_caster()
    {
        PlayerEntity caster = LocalCaster("caster");
        MonsterEntity target = TargetNpc(new Vector3(8f, 0f, 0f));
        GameObject worldGo = NewObject("world");
        World world = worldGo.AddComponent<World>();
        RegisterTarget(world, target);

        CompositePart[] parts = BuildParts(caster, TargetNpcId, world);
        var trailer = FindPart(parts, "m_u003_c") as IndependentEffectPart;
        Assert.NotNull(trailer);
        Assert.AreEqual(EffectAttachmentPoint.TargetCenter, trailer.spawnAttachmentPoint);
        Assert.IsTrue(trailer.follow);
        Assert.IsTrue(trailer.inheritRotation);
        Assert.IsTrue(trailer.directional);

        Vector3 spawn = SpawnWorldOnTarget(target, trailer, VampiricClaw);
        Assert.Less(DistanceXZ(spawn, target.transform.position), 1.5f, "hit trailer must anchor on the target XZ");
        Assert.Greater(DistanceXZ(spawn, caster.transform.position), 5f, "hit trailer must not stay on the caster XZ");
        float halfHeightM = 23f / Uu;
        float expectedTop = 2f * halfHeightM;
        Assert.AreEqual(expectedTop, spawn.y, 0.05f, "TargetCenter + catalog z=+1 cylinder offset is cylinder top (matches TargetOverHead height, no nameplate stack)");
    }

    [Test]
    public void M_u003_b_is_single_home_flight_to_caster_center()
    {
        PlayerEntity caster = LocalCaster("caster");
        MonsterEntity target = TargetNpc(new Vector3(6f, 0f, 0f));
        GameObject worldGo = NewObject("world");
        World world = worldGo.AddComponent<World>();
        RegisterTarget(world, target);

        CompositePart[] parts = BuildParts(caster, TargetNpcId, world);
        int homeCount = 0;
        HomeFlightPart home = null;
        for (int i = 0; i < parts.Length; i++)
        {
            if (parts[i] is HomeFlightPart hf && string.Equals(parts[i].name, "m_u003_b", System.StringComparison.OrdinalIgnoreCase))
            {
                homeCount++;
                home = hf;
            }

            Assert.IsFalse(parts[i] is ShotProjectilePart && parts[i].name == "m_u003_b", "return orb must not be outbound projectile");
        }

        Assert.AreEqual(1, homeCount, "two catalog rows collapse to one dual home flight");
        Assert.NotNull(home);
        Assert.AreEqual(EffectAttachmentPoint.TargetOverHead, home.spawnAttachmentPoint);
        Assert.AreEqual(EffectAttachmentPoint.CasterCenter, home.homeAttachmentPoint);
        Assert.IsTrue(home.mirrorDualFlight);
        Assert.IsFalse(home.follow);
    }

    [Test]
    public void Missing_target_skips_target_shot_parts_and_logs()
    {
        PlayerEntity caster = LocalCaster("caster");
        SkillVisualResolution resolution = Resolve(VampiricClaw);
        LogAssert.Expect(LogType.Error, new System.Text.RegularExpressions.Regex("part=m_u003_c.*field=spawn_on_target"));
        LogAssert.Expect(LogType.Error, new System.Text.RegularExpressions.Regex("part=m_u003_b.*field=spawn_on_target"));
        Assert.IsTrue(SkillVisualPlayback.TryBuildParts(caster, resolution, 0, out CompositePart[] parts));
        Assert.Null(FindPart(parts, "m_u003_c"));
        Assert.Null(FindPart(parts, "m_u003_b"));
        Assert.Greater(parts.Length, 0, "casting m_u003_a should still play without a target");
    }

    [Test]
    public void Home_mover_re_resolves_caster_center_when_caster_moves()
    {
        PlayerEntity caster = LocalCaster("caster");
        MonsterEntity target = TargetNpc(new Vector3(5f, 0f, 0f));
        GameObject moverGo = NewObject("mover");
        var mover = moverGo.AddComponent<HomeProjectileMover>();
        var ctx = new EffectResolveContext
        {
            CasterEntity = caster,
            CasterTransform = caster.transform,
            TargetEntity = target,
            TargetTransform = target.transform
        };
        var config = new CompositeHomeProjectileConfig
        {
            homeAttachmentPoint = EffectAttachmentPoint.CasterCenter,
            homeOffset = new Vector3(0f, 0.1f, 0f),
            speed = 0.01f
        };
        mover.transform.position = target.transform.position;
        mover.Launch(null, ctx, config, null, ParticleGroupHomeFlightProfile.DefaultAnchor, Resolver);
        MethodInfo resolveHome = typeof(HomeProjectileMover).GetMethod(
            "ResolveHomePosition",
            BindingFlags.Instance | BindingFlags.NonPublic);
        Assert.NotNull(resolveHome);
        Vector3 homeBefore = (Vector3)resolveHome.Invoke(mover, null);
        caster.transform.position += new Vector3(0f, 0f, 4f);
        Vector3 homeAfter = (Vector3)resolveHome.Invoke(mover, null);
        Assert.Greater(Vector3.Distance(homeBefore, homeAfter), 0.5f, "home target must track live caster center");
    }

    [Test]
    public void Wind_strike_cast_trail_regression_unaffected()
    {
        PlayerEntity caster = LocalCaster("caster");
        MonsterEntity target = TargetNpc(new Vector3(5f, 0f, 0f));
        GameObject worldGo = NewObject("world-wind");
        World world = worldGo.AddComponent<World>();
        RegisterTarget(world, target);
        ControllerPacketServices.Bind(gameWorld: world);

        SkillVisualResolution resolution = SkillVisualRuntime.Catalog().Resolve(WindStrike, 1, _ => true);
        Assert.AreEqual("skill.el.1177", resolution.VisualKey);
        Assert.IsTrue(SkillVisualPlayback.TryBuildParts(caster, resolution, TargetNpcId, out CompositePart[] parts));
        CompositePart ca = null;
        for (int i = 0; i < parts.Length; i++)
        {
            if (parts[i].name != null && parts[i].name.IndexOf("_ca", System.StringComparison.Ordinal) >= 0)
                ca = parts[i];
        }

        Assert.NotNull(ca);
        Assert.AreEqual(EffectAttachmentPoint.CasterCenter, ca.spawnAttachmentPoint);
        Assert.IsInstanceOf<StationaryPart>(ca);
    }

    [Test]
    public void All_l2_1090_table_skills_share_the_visual_key()
    {
        int[] ids =
        {
            1090, 1147, 1151, 1234, 2096, 3153, 4002, 4039, 4081, 4152, 4154, 4192, 4193, 4218, 4248, 4260,
            4596, 4597, 4598, 4629, 4664, 4665, 4666, 4668
        };
        for (int i = 0; i < ids.Length; i++)
        {
            SkillVisualResolution r = SkillVisualRuntime.Catalog().Resolve(ids[i], 1, _ => true);
            Assert.AreEqual(SkillVisualPlaybackOverrides.VisualL2_1090Skill, r.VisualKey, "skill " + ids[i]);
        }
    }
}