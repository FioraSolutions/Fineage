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

    MonsterEntity TargetNpc(Vector3 worldPos, float halfHeightM = -1f, float radiusM = -1f)
    {
        if (halfHeightM < 0f)
            halfHeightM = 23f / L2WorldUnits.UuPerMeter;
        if (radiusM < 0f)
            radiusM = 9f / L2WorldUnits.UuPerMeter;
        GameObject go = NewObject("target-mob");
        go.transform.position = worldPos;
        MonsterEntity npc = go.AddComponent<MonsterEntity>();
        npc.Identity = new EntityIdentity { Id = TargetNpcId, Name = "mob", EntityType = EntityType.Monster, NpcId = 0 };
        npc.Appearance = new Appearance { CollisionHeight = halfHeightM, CollisionRadius = radiusM };
        return npc;
    }

    static void AddVisibleMesh(Entity entity, float halfHeightM)
    {
        if (entity == null)
            return;
        GameObject meshGo = GameObject.CreatePrimitive(PrimitiveType.Cube);
        meshGo.name = "mesh";
        meshGo.transform.SetParent(entity.transform, false);
        meshGo.transform.localPosition = new Vector3(0f, halfHeightM, 0f);
        meshGo.transform.localScale = new Vector3(0.4f, 2f * halfHeightM, 0.4f);
        Object.DestroyImmediate(meshGo.GetComponent<Collider>());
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

    static Vector3 SpawnWorldFromPart(CompositePart part, PlayerEntity caster, Entity targetEntity, Transform targetTransform)
    {
        var ctx = new EffectResolveContext
        {
            CasterEntity = caster,
            CasterTransform = caster.transform,
            TargetEntity = targetEntity,
            TargetTransform = targetTransform
        };
        Assert.IsTrue(part.TryResolveSpawn(Resolver, ctx, out Transform follow, out Vector3 anchor), "spawn resolve");
        return CompositeEffectUtilities.ResolveV2PartSpawnPosition(
            follow,
            anchor,
            part.spawnOffset,
            part.spawnOffsetLocal,
            part.boneAliasLocalOffset);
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
        List<SkillVisualAction> bRows = r.Actions.FindAll(
            a => string.Equals(a.EffectClass, "m_u003_b", System.StringComparison.OrdinalIgnoreCase));
        Assert.NotNull(c);
        Assert.AreEqual(2, bRows.Count, "H5 catalogs two m_u003_b shot rows for dual home flight");
        Assert.AreEqual("shot", c.Phase);
        Assert.AreEqual(9, c.AttachOn, "attach_on=9 is trail in the H5 catalog, not TargetOverHead enum 9");
        Assert.IsFalse(c.OnTarget, "bSpawnOnTarget=0 on m_u003_c");
        Assert.AreEqual(1f, c.OffsetZ, 0.001f);
        Assert.IsTrue(c.RelativeToCylinder);
        for (int i = 1; i < bRows.Count; i++)
        {
            SkillVisualAction first = bRows[0];
            SkillVisualAction other = bRows[i];
            Assert.AreEqual(first.Delay, other.Delay, 0.0001f, "duplicate m_u003_b rows share delay");
            Assert.AreEqual(first.OffsetX, other.OffsetX, 0.0001f);
            Assert.AreEqual(first.OffsetY, other.OffsetY, 0.0001f);
            Assert.AreEqual(first.OffsetZ, other.OffsetZ, 0.0001f);
            Assert.AreEqual(first.RelativeToCylinder, other.RelativeToCylinder);
            Assert.IsFalse(other.OnTarget, "both m_u003_b rows carry bSpawnOnTarget=0 in placement data");
        }
    }

    [Test]
    public void M_u003_c_spawns_on_target_nameplate_not_caster()
    {
        PlayerEntity caster = LocalCaster("caster");
        float halfHeightM = 23f / L2WorldUnits.UuPerMeter;
        MonsterEntity target = TargetNpc(new Vector3(8f, 0f, 0f), halfHeightM);
        AddVisibleMesh(target, halfHeightM);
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
        Assert.IsTrue(trailer.spawnOffsetLocal);
        Assert.AreEqual(halfHeightM, trailer.spawnOffset.y, 0.001f, "built part carries catalog z=+1 cylinder offset in follow-local Y");

        Vector3 spawn = SpawnWorldFromPart(trailer, caster, target, target.transform);
        Assert.Less(DistanceXZ(spawn, target.transform.position), 1.5f, "hit trailer must anchor on the target XZ");
        Assert.Greater(DistanceXZ(spawn, caster.transform.position), 5f, "hit trailer must not stay on the caster XZ");
        float expectedTop = 2f * halfHeightM;
        Assert.AreEqual(expectedTop, spawn.y, 0.05f, "TargetCenter + part.spawnOffset is cylinder top (matches TargetOverHead height, no nameplate stack)");
    }

    [Test]
    public void M_u003_b_home_orb_world_spawn_at_target_overhead_small_and_large_mobs()
    {
        AssertHomeOrbStartsAtOverhead(halfHeightM: 23f / L2WorldUnits.UuPerMeter, "small");
        AssertHomeOrbStartsAtOverhead(halfHeightM: 65f / L2WorldUnits.UuPerMeter, "large");
    }

    void AssertHomeOrbStartsAtOverhead(float halfHeightM, string label)
    {
        PlayerEntity caster = LocalCaster("caster-" + label);
        MonsterEntity target = TargetNpc(new Vector3(6f, 0f, 0f), halfHeightM);
        AddVisibleMesh(target, halfHeightM);
        GameObject worldGo = NewObject("world-" + label);
        World world = worldGo.AddComponent<World>();
        RegisterTarget(world, target);

        CompositePart[] parts = BuildParts(caster, TargetNpcId, world);
        var home = FindPart(parts, "m_u003_b") as HomeFlightPart;
        Assert.NotNull(home);
        Assert.AreEqual(Vector3.zero, home.spawnOffset, label + " mob must not stack body-center offset on TargetOverHead");
        float expectedY = L2OverheadAnchor.GetWorldPos(target, target.transform).y;
        Vector3 spawn = SpawnWorldFromPart(home, caster, target, target.transform);
        Assert.AreEqual(expectedY, spawn.y, 0.05f, label + " mob orb starts at retail overhead, not overhead + extra half-height");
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
        Assert.AreEqual(Vector3.zero, home.spawnOffset);
    }

    [Test]
    public void Target_despawn_before_shot_resolves_home_orb_from_last_transform_without_throw()
    {
        PlayerEntity caster = LocalCaster("caster");
        MonsterEntity target = TargetNpc(new Vector3(5f, 0f, 0f));
        float halfHeightM = 23f / L2WorldUnits.UuPerMeter;
        AddVisibleMesh(target, halfHeightM);
        GameObject worldGo = NewObject("world-despawn");
        World world = worldGo.AddComponent<World>();
        RegisterTarget(world, target);
        CompositePart[] parts = BuildParts(caster, TargetNpcId, world);
        var home = FindPart(parts, "m_u003_b") as HomeFlightPart;
        Assert.NotNull(home);

        Transform lastRoot = target.transform;
        Object.DestroyImmediate(target);
        float expectedY = L2OverheadAnchor.GetWorldPos(null, lastRoot).y;

        var ctx = new EffectResolveContext
        {
            CasterEntity = caster,
            CasterTransform = caster.transform,
            TargetEntity = null,
            TargetTransform = lastRoot
        };
        Assert.DoesNotThrow(() =>
        {
            Assert.IsTrue(home.TryResolveSpawn(Resolver, ctx, out _, out Vector3 anchor));
            Vector3 spawn = CompositeEffectUtilities.ResolveV2PartSpawnPosition(
                lastRoot,
                anchor,
                home.spawnOffset,
                home.spawnOffsetLocal,
                home.boneAliasLocalOffset);
            Assert.AreEqual(expectedY, spawn.y, 0.05f,
                "without Entity, overhead uses mesh/renderer fallback on the last transform (no throw)");
        });
    }

    [Test]
    public void Vampiric_claw_pipeline_delivers_once_at_server_hit_without_waiting_for_return_orbs()
    {
        const int serverHitMs = 1800;
        int deliverCount = 0;
        var resources = new SkillCastResourceRegistry();
        var pipeline = new SkillCastPipeline(resources);
        SkillCastPipeline.TestDeliverSink = (_, skill, __, ___) =>
        {
            deliverCount++;
            Assert.AreEqual(VampiricClaw, skill);
        };
        CastLease.Clear();
        try
        {
            PlayerEntity caster = LocalCaster("pipeline-caster");
            using SkillPlanRealTiming timing = new SkillPlanRealTiming(caster.Identity.Id, "MMagic");
            MagicSkillUseDto use = timing.Use(VampiricClaw, serverHitMs, 60_000, TargetNpcId, 1);
            SkillPlanKind kind = SkillExecutionPlanResolver.PlayerCastKindOf(use);
            AnimationCombo combo = SkillExecutionPlanResolver.CastComboOf(use);
            SkillExecutionPlan execPlan = timing.Build(
                use, kind, combo.GetAnimCycle(), () => PipelineBody(timing));
            SkillCastSnapshot snap = SkillCastSnapshot.Capture(
                new SkillCastId(caster.Identity.Id, 1UL),
                use,
                new SkillActorProfile(
                    new EntityHandle(caster.Identity.Id, 1), "MMagic", timing.WeaponToken, false),
                () => SkillCastTargetCapture.FromMagic(use, caster.Identity.Id));
            SkillTimelinePlan timeline = SkillTimelinePlanResolver.Build(snap, execPlan);
            Assert.Greater(timeline.Release.FlightMs, 0f, "catalog carries authored flying_time for the visual family");
            int impactWallMs = timeline.Release.ImpactGateMs;
            Assert.AreEqual(
                serverHitMs,
                impactWallMs,
                "impact gate must match server hit; outbound m_u003_b is not a combat projectile so nothing waits for orb arrival");

            pipeline.TestStartSession(
                snap,
                timeline,
                new PipelineNoopFacing(),
                new PipelineNoopVisual(),
                use,
                System.Environment.TickCount);
            pipeline.OnSkillHitRows(caster, VampiricClaw, 1, new[] { new Hit(TargetNpcId, 10, 0) });
            Assert.AreEqual(0, deliverCount, "authoritative rows before impact wall must not deliver");
            pipeline.NotifyProjectileImpact(caster.Identity.Id, impactWallMs);
            Assert.AreEqual(1, deliverCount, "exactly one delivery when impact wall opens (server hit), without a real outbound projectile");
            pipeline.NotifyProjectileImpact(caster.Identity.Id, impactWallMs + 3_000);
            Assert.AreEqual(1, deliverCount, "late impact notifies must not double-deliver");
        }
        finally
        {
            SkillCastPipeline.TestDeliverSink = null;
            pipeline.Clear();
            CastLease.Clear();
        }
    }

    static SkillBodyProfile PipelineBody(SkillPlanRealTiming timing) =>
        new SkillBodyProfile(
            new EntityHandle(timing.ObjectId, 1), timing.Race, timing.WeaponToken, _ => true, _ => null,
            new SkillAnimationMissLog(new UnityConsoleMissSink()));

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

    sealed class PipelineNoopFacing : ISkillFacingDriver
    {
        public void BeginCast(in SkillCastSnapshot snapshot) { }
        public void EndCast(in SkillCastId castId) { }
    }

    sealed class PipelineNoopVisual : ISkillVisualDirector
    {
        public void BeginCast(SkillCastSession session) { }
        public void DetachAnimation(in SkillCastId castId) { }
        public void EndCast(in SkillCastId castId, SkillCastEndReason reason) { }
    }
}