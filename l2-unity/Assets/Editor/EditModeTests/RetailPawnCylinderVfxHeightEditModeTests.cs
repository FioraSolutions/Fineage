using System.Reflection;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

/// <summary>
/// FIN-492 (#2865, #2868, #2869): skill VFX placed relative to the cylinder use the retail pawn cylinder
/// (center = feet + CollisionHeight, CollisionHeight = half-height), not the CharacterController, which
/// BindCharacterController makes only CollisionHeight tall on the local player.
/// </summary>
public sealed class RetailPawnCylinderVfxHeightEditModeTests
{
    const int FlameStrike = 1159;
    const int DoorTargetId = 88001;
    readonly System.Collections.Generic.List<GameObject> _objects = new System.Collections.Generic.List<GameObject>();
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

    /// <summary>Local human male player: Appearance CH=23 UU, R=9 UU, controller configured by the real BindCharacterController.</summary>
    PlayerEntity LocalPlayer(string name, float chUu = 23f, float rUu = 9f)
    {
        GameObject go = NewObject(name);
        PlayerEntity player = go.AddComponent<PlayerEntity>();
        player.Identity = new EntityIdentity { Id = 1001, Name = name, EntityType = EntityType.Player, PlayerClass = 0 };
        player.Appearance = new PlayerAppearance { Sex = 0, CollisionHeight = chUu, CollisionRadius = rUu };
        go.AddComponent<CharacterController>();
        PlayerPawnCollisionApply.BindCharacterController(go, player.Appearance);
        return player;
    }

    /// <summary>Local player with a tall body mesh (capsule center sits low under renderer bounds).</summary>
    PlayerEntity LocalPlayerWithBodyMesh(string name, float chUu = 23f, float rUu = 9f, float meshHeight = 1.8f)
    {
        PlayerEntity player = LocalPlayer(name, chUu, rUu);
        GameObject body = GameObject.CreatePrimitive(PrimitiveType.Cube);
        body.transform.SetParent(player.transform, false);
        body.transform.localScale = new Vector3(0.5f, meshHeight, 0.5f);
        body.transform.localPosition = new Vector3(0f, meshHeight * 0.5f, 0f);
        _objects.Add(body);
        return player;
    }

    UserEntity OtherPlayer(string name)
    {
        GameObject go = NewObject(name);
        UserEntity user = go.AddComponent<UserEntity>();
        user.Identity = new EntityIdentity { Id = 1002, Name = name, EntityType = EntityType.User, PlayerClass = 0 };
        user.Appearance = new PlayerAppearance { Sex = 0, CollisionHeight = 23f, CollisionRadius = 9f };
        // Other players keep the prefab controller (Resources/Prefab/User.prefab: height 0.85, center 0.5).
        CharacterController cc = go.AddComponent<CharacterController>();
        cc.height = 0.85f;
        cc.center = new Vector3(0f, 0.5f, 0f);
        return user;
    }

    MonsterEntity Npc(string name, float radiusM, float halfHeightM, float scale = 1f)
    {
        GameObject go = NewObject(name);
        MonsterEntity npc = go.AddComponent<MonsterEntity>();
        npc.Identity = new EntityIdentity { Id = 2001, Name = name, EntityType = EntityType.Monster, NpcId = 0 };
        npc.Appearance = new Appearance { CollisionRadius = radiusM, CollisionHeight = halfHeightM };
        go.transform.localScale = Vector3.one * scale;
        return npc;
    }

    static SkillVisualAction Part(int attachOn, EffectAttachmentPoint attachment, float ox, float oy, float oz, bool onTarget = false, bool namedBone = false)
    {
        return new SkillVisualAction
        {
            AttachOn = attachOn,
            Attachment = attachment,
            OffsetX = ox,
            OffsetY = oy,
            OffsetZ = oz,
            OnTarget = onTarget,
            NamedBone = namedBone,
            RelativeToCylinder = true,
            AssetKey = "test_part"
        };
    }

    static EffectResolveContext AttachContext(Entity entity, SkillVisualAction action)
    {
        var ctx = new EffectResolveContext();
        if (action.OnTarget)
        {
            ctx.TargetEntity = entity;
            ctx.TargetTransform = entity.transform;
        }
        else
        {
            ctx.CasterEntity = entity;
            ctx.CasterTransform = entity.transform;
        }

        ctx.SkillWorldHitAtRetailCylinderCenter =
            action.Attachment == EffectAttachmentPoint.WorldHitPoint;
        return ctx;
    }

    /// <summary>Height above the pawn root where the part spawns: anchor height + resolved local offset (scale 1).</summary>
    static float SpawnHeight(SkillVisualAction action, Entity entity, int skillId)
    {
        Assert.IsTrue(
            SkillVisualPlayback.TryResolveOffset(action, entity, skillId, out Vector3 offset),
            "precondition: offset resolves for this fixture");
        Transform root = entity.transform;
        EffectResolveContext ctx = AttachContext(entity, action);
        Assert.IsTrue(
            Resolver.Resolve(action.Attachment, ctx, out _, out Vector3 anchorWorld),
            "precondition: resolver anchor for " + action.Attachment);
        return anchorWorld.y + root.TransformVector(offset).y - root.position.y;
    }

    static void InjectWorldEntities(World world, WorldEntityRegistry<Entity> entities)
    {
        FieldInfo field = typeof(World).GetField("_entities", BindingFlags.Instance | BindingFlags.NonPublic);
        field.SetValue(world, entities);
    }

    static bool PartsIncludeCastEffect(CompositePart[] parts)
    {
        if (parts == null)
            return false;
        for (int i = 0; i < parts.Length; i++)
        {
            string name = parts[i].name ?? string.Empty;
            if (name.IndexOf("_ca", System.StringComparison.Ordinal) >= 0)
                return true;
        }

        return false;
    }

    static CompositePart[] BuildFlameStrikeParts(PlayerEntity caster, int targetId, World world = null)
    {
        if (world != null)
            ControllerPacketServices.Bind(gameWorld: world);

        SkillVisualResolution resolution = SkillVisualRuntime.Catalog().Resolve(FlameStrike, 1, _ => true);
        Assert.IsTrue(
            SkillVisualPlayback.TryBuildParts(caster, resolution, targetId, out CompositePart[] parts),
            "Flame Strike caster parts must resolve");
        return parts;
    }

    static CompositePart FindPartNamed(CompositePart[] parts, string nameFragment)
    {
        if (parts == null)
            return null;
        for (int i = 0; i < parts.Length; i++)
        {
            string name = parts[i].name ?? string.Empty;
            if (name.IndexOf(nameFragment, System.StringComparison.Ordinal) >= 0)
                return parts[i];
        }

        return null;
    }

    MonsterEntity DoorTargetWithoutCollision()
    {
        GameObject doorGo = NewObject("door");
        MonsterEntity door = doorGo.AddComponent<MonsterEntity>();
        door.Identity = new EntityIdentity { Id = DoorTargetId, EntityType = EntityType.Monster, NpcId = 0 };
        door.Appearance = new Appearance();

        GameObject worldGo = NewObject("world");
        World world = worldGo.AddComponent<World>();
        var entities = new WorldEntityRegistry<Entity>();
        entities.RegisterNpc(DoorTargetId, door);
        InjectWorldEntities(world, entities);
        ControllerPacketServices.Bind(gameWorld: world);
        return door;
    }

    [Test]
    public void BindCharacterController_makes_the_local_controller_half_the_retail_cylinder()
    {
        PlayerEntity p = LocalPlayer("local");
        CharacterController cc = p.GetComponent<CharacterController>();
        Assert.AreEqual(23f / L2WorldUnits.UuPerMeter, cc.height, 0.002f, "precondition: CC height = CollisionHeight (half-height)");
        Assert.Less(cc.center.y, 0.25f, "precondition: CC center near 0.236");
    }

    [TestCase(1159, "el_flame_strike_fl")]
    [TestCase(1177, "el_wind_strike_fl")]
    [TestCase(1239, "el_hurricane_fl")]
    public void Projectile_fl_starts_at_the_retail_cylinder_center_on_the_local_player(int skillId, string part)
    {
        PlayerEntity p = LocalPlayer("local");
        // fl: attach_on none, offset (1,0,0) -> CasterRoot
        SkillVisualAction fl = Part(0, EffectAttachmentPoint.CasterRoot, 1f, 0f, 0f);
        fl.AssetKey = part;
        float y = SpawnHeight(fl, p, skillId);
        Assert.AreEqual(23f / L2WorldUnits.UuPerMeter, y, 0.002f, part + " must start at retail CH (~0.438), not at the CC center (~0.236)");
    }

    [TestCase(1159)]
    [TestCase(1177)]
    [TestCase(1239)]
    public void Cast_effect_ca_stays_at_the_feet_on_the_local_player(int skillId)
    {
        PlayerEntity p = LocalPlayer("local");
        // ca: attach_on trail, offset (0,0,-1) -> CasterCenter
        SkillVisualAction ca = Part(9, EffectAttachmentPoint.CasterCenter, 0f, 0f, -1f);
        Assert.AreEqual(0f, SpawnHeight(ca, p, skillId), 0.002f);
    }

    [Test]
    public void Dark_elf_projectile_uses_its_own_retail_height()
    {
        PlayerEntity p = LocalPlayer("de", 24f, 7.5f);
        SkillVisualAction fl = Part(0, EffectAttachmentPoint.CasterRoot, 1f, 0f, 0f);
        Assert.AreEqual(24f / L2WorldUnits.UuPerMeter, SpawnHeight(fl, p, 1177), 0.002f);
    }

    [Test]
    public void Hand_attachment_with_zero_offset_does_not_move()
    {
        PlayerEntity p = LocalPlayer("local");
        SkillVisualAction rh = Part(2, EffectAttachmentPoint.WeaponSocket, 0f, 0f, 0f);
        Assert.AreEqual(Vector3.zero, SkillVisualPlayback.ResolveOffset(rh, p, 1177));
        SkillVisualAction lh = Part(3, EffectAttachmentPoint.LeftWeaponSocket, 0f, 0f, 0f);
        Assert.AreEqual(Vector3.zero, SkillVisualPlayback.ResolveOffset(lh, p, 1177));
    }

    [Test]
    public void Bone_or_alias_attachment_with_zero_offset_does_not_move()
    {
        PlayerEntity p = LocalPlayer("local");
        SkillVisualAction bone = Part(7, EffectAttachmentPoint.CasterCenter, 0f, 0f, 0f, false, true);
        Assert.AreEqual(Vector3.zero, SkillVisualPlayback.ResolveOffset(bone, p, 1177));
        SkillVisualAction alias = Part(8, EffectAttachmentPoint.CasterCenter, 0f, 0f, 0f, false, true);
        Assert.AreEqual(Vector3.zero, SkillVisualPlayback.ResolveOffset(alias, p, 1177));
    }

    [Test]
    public void CasterCenter_and_CasterRoot_with_the_same_offset_end_at_the_same_height()
    {
        PlayerEntity p = LocalPlayer("local");
        SkillVisualAction trail = Part(9, EffectAttachmentPoint.CasterCenter, 1f, 0f, 0f);
        SkillVisualAction none = Part(0, EffectAttachmentPoint.CasterRoot, 1f, 0f, 0f);
        float a = SpawnHeight(trail, p, 1177);
        float b = SpawnHeight(none, p, 1177);
        Assert.AreEqual(b, a, 0.002f, "center offset must not be added twice");
        Assert.AreEqual(23f / L2WorldUnits.UuPerMeter, a, 0.002f);
    }

    [Test]
    public void Other_player_caster_uses_its_retail_cylinder()
    {
        UserEntity u = OtherPlayer("peer");
        SkillVisualAction fl = Part(0, EffectAttachmentPoint.CasterRoot, 1f, 0f, 0f);
        Assert.AreEqual(23f / L2WorldUnits.UuPerMeter, SpawnHeight(fl, u, 1159), 0.002f);
        SkillVisualAction ca = Part(9, EffectAttachmentPoint.CasterCenter, 0f, 0f, -1f);
        Assert.AreEqual(0f, SpawnHeight(ca, u, 1159), 0.002f);
    }

    [Test]
    public void Player_without_appearance_collision_falls_back_to_the_class_table()
    {
        GameObject go = NewObject("no-collision");
        PlayerEntity p = go.AddComponent<PlayerEntity>();
        p.Identity = new EntityIdentity { Id = 1003, EntityType = EntityType.Player, PlayerClass = 0 };
        p.Appearance = new PlayerAppearance { Sex = 0 };
        Assert.IsTrue(RetailPawnCylinder.TryGet(p, go.transform, out float r, out float h, out string failure), failure);
        Assert.AreEqual(23f / L2WorldUnits.UuPerMeter, h, 0.002f);
        Assert.AreEqual(9f / L2WorldUnits.UuPerMeter, r, 0.002f);
    }

    [Test]
    public void Missing_cylinder_is_reported_not_guessed()
    {
        GameObject go = NewObject("npc-no-collision");
        MonsterEntity npc = go.AddComponent<MonsterEntity>();
        npc.Identity = new EntityIdentity { Id = 2002, EntityType = EntityType.Monster, NpcId = 0 };
        npc.Appearance = new Appearance();
        Assert.IsFalse(RetailPawnCylinder.TryGet(npc, go.transform, out _, out _, out string failure));
        Assert.IsNotNull(failure);
        SkillVisualAction fl = Part(0, EffectAttachmentPoint.CasterRoot, 1f, 0f, 0f);
        LogAssert.Expect(LogType.Error, new System.Text.RegularExpressions.Regex("skill=1159 part=test_part"));
        Assert.IsFalse(SkillVisualPlayback.TryResolveOffset(fl, npc, 1159, out _));
    }

    [Test]
    public void Skill_1159_with_missing_target_still_plays_caster_cast_and_logs_once()
    {
        PlayerEntity caster = LocalPlayer("caster");
        LogAssert.Expect(LogType.Error, new System.Text.RegularExpressions.Regex("spawn_on_target.*missing"));
        CompositePart[] parts = BuildFlameStrikeParts(caster, targetId: 0);
        Assert.IsTrue(PartsIncludeCastEffect(parts), "casting _ca must still spawn when the target is missing");
        Assert.AreEqual(2, parts.Length, "ca + fl without target _ta");
    }

    [Test]
    public void Skill_1159_zero_offset_ta_without_collision_keeps_part_nonzero_offset_skips()
    {
        PlayerEntity caster = LocalPlayer("caster");
        MonsterEntity door = DoorTargetWithoutCollision();

        LogAssert.Expect(LogType.Error, new System.Text.RegularExpressions.Regex("skill=1159.*b_relative_to_cylinder"));
        CompositePart[] parts = BuildFlameStrikeParts(caster, DoorTargetId);
        Assert.IsTrue(PartsIncludeCastEffect(parts));
        Assert.AreEqual(3, parts.Length, "zero-offset _ta stays when cylinder data is missing");
        CompositePart ta = FindPartNamed(parts, "_ta");
        Assert.NotNull(ta, "precondition: Flame Strike builds el_flame_strike_ta");
        Assert.AreEqual(Vector3.zero, ta.spawnOffset, "zero offset keeps the resolver attachment point");

        SkillVisualAction taNonZero = Part(9, EffectAttachmentPoint.WorldHitPoint, 0f, 0f, 1f, true);
        LogAssert.Expect(LogType.Error, new System.Text.RegularExpressions.Regex("skill=1159.*b_relative_to_cylinder"));
        Assert.IsFalse(
            SkillVisualPlayback.TryResolveOffset(taNonZero, door, FlameStrike, out _),
            "non-zero relative offset must skip the part when retail cylinder is missing");
    }

    [Test]
    public void Non_skill_WorldHitPoint_with_HasHitPoint_stays_at_hit_not_body_center()
    {
        UserEntity target = OtherPlayer("victim");
        Vector3 hitPoint = target.transform.position + new Vector3(0.4f, 0.55f, 0.1f);
        var ctx = new EffectResolveContext
        {
            TargetEntity = target,
            TargetTransform = target.transform,
            HasHitPoint = true,
            HitPoint = hitPoint,
            SkillWorldHitAtRetailCylinderCenter = false,
        };
        Assert.IsTrue(Resolver.Resolve(EffectAttachmentPoint.WorldHitPoint, ctx, out _, out Vector3 resolved));
        Assert.AreEqual(hitPoint, resolved, "melee / arrow / soulshot hit FX must stay on the combat hit point");
    }

    [Test]
    public void Hit_effect_on_player_target_is_at_the_retail_center_where_the_projectile_aims()
    {
        UserEntity target = OtherPlayer("victim");
        // ta: trail, on target, offset (0,0,0) -> WorldHitPoint
        SkillVisualAction ta = Part(9, EffectAttachmentPoint.WorldHitPoint, 0f, 0f, 0f, true);
        float taY = SpawnHeight(ta, target, 1177);
        float aim = VectorWorldUtils.GetCollision(target.transform.position + new Vector3(0f, 0f, -3f), target.transform).y - target.transform.position.y;
        Assert.AreEqual(23f / L2WorldUnits.UuPerMeter, taY, 0.002f);
        Assert.AreEqual(taY, aim, 0.002f, "projectile target point must match the hit effect center");
    }

    [Test]
    public void Hit_effect_on_npc_target_is_at_the_retail_center_where_the_projectile_aims()
    {
        MonsterEntity gremlin = Npc("gremlin", 0.2f, 0.3f);
        SkillVisualAction ta = Part(9, EffectAttachmentPoint.WorldHitPoint, 0f, 0f, 0f, true);
        float taY = SpawnHeight(ta, gremlin, 1177);
        float aim = VectorWorldUtils.GetCollision(gremlin.transform.position + new Vector3(0f, 0f, -3f), gremlin.transform).y - gremlin.transform.position.y;
        Assert.AreEqual(0.3f, taY, 0.002f);
        Assert.AreEqual(taY, aim, 0.002f);
    }

    [Test]
    public void Large_npc_in_meters_above_2_5_is_not_treated_as_unreal_units()
    {
        MonsterEntity big = Npc("big", 1.5f, 3.2f);
        Assert.IsTrue(RetailPawnCylinder.TryGet(big, big.transform, out float r, out float h, out _));
        Assert.AreEqual(3.2f, h, 0.001f);
        Assert.AreEqual(1.5f, r, 0.001f);
        SkillVisualAction fl = Part(0, EffectAttachmentPoint.CasterRoot, 1f, 0f, 0f);
        Assert.AreEqual(3.2f, SpawnHeight(fl, big, 1239), 0.002f);
    }

    [Test]
    public void Scaled_npc_root_does_not_scale_the_retail_cylinder_twice()
    {
        MonsterEntity scaled = Npc("scaled", 0.4f, 1.0f, 2f);
        SkillVisualAction fl = Part(0, EffectAttachmentPoint.CasterRoot, 1f, 0f, 0f);
        Assert.AreEqual(1.0f, SpawnHeight(fl, scaled, 1239), 0.002f, "npcgrp collision is world size; root scale must not apply twice");
    }

    [Test]
    public void Mounted_player_keeps_its_appearance_cylinder()
    {
        // Mounting (strider/wyvern) does not change Appearance collision or the controller in the client.
        PlayerEntity p = LocalPlayer("mounted");
        SkillVisualAction fl = Part(0, EffectAttachmentPoint.CasterRoot, 1f, 0f, 0f);
        Assert.AreEqual(23f / L2WorldUnits.UuPerMeter, SpawnHeight(fl, p, 1177), 0.002f);
    }

    [Test]
    public void Pawn_without_controller_zero_offset_none_and_trail_start_at_the_retail_center()
    {
        UserEntity peer = OtherPlayer("peer-no-cc");
        Object.DestroyImmediate(peer.GetComponent<CharacterController>());
        Assert.IsNull(peer.GetComponent<CharacterController>());

        // 1230 el_prominence_fl: none, offset (0,0,0)
        SkillVisualAction prominence = Part(0, EffectAttachmentPoint.CasterRoot, 0f, 0f, 0f);
        Assert.AreEqual(23f / L2WorldUnits.UuPerMeter, SpawnHeight(prominence, peer, 1230), 0.002f);

        // trail on caster, offset 0
        SkillVisualAction trail = Part(9, EffectAttachmentPoint.CasterCenter, 0f, 0f, 0f);
        Assert.AreEqual(23f / L2WorldUnits.UuPerMeter, SpawnHeight(trail, peer, 1234), 0.002f);
    }

    [Test]
    public void Npc_without_controller_uses_appearance_meters()
    {
        MonsterEntity npc = Npc("npc", 0.3f, 0.8f);
        Assert.IsNull(npc.GetComponent<CharacterController>());
        SkillVisualAction fl = Part(0, EffectAttachmentPoint.CasterRoot, 1f, 0f, 0f);
        Assert.AreEqual(0.8f, SpawnHeight(fl, npc, 1159), 0.002f);
    }

    // --- Refs #2732 step 1: CasterCenter/TargetCenter unify on RetailPawnCylinder ---

    static float ResolverAnchorHeight(Entity entity, EffectAttachmentPoint attachment, bool onTarget = false)
    {
        SkillVisualAction stub = Part(9, attachment, 0f, 0f, 0f, onTarget);
        EffectResolveContext ctx = AttachContext(entity, stub);
        Assert.IsTrue(Resolver.Resolve(attachment, ctx, out _, out Vector3 anchorWorld));
        return anchorWorld.y - entity.transform.position.y;
    }

    [Test]
    public void Issue2732_local_player_CasterCenter_anchor_is_retail_cylinder_center()
    {
        PlayerEntity p = LocalPlayerWithBodyMesh("local_mesh");
        float retailCh = 23f / L2WorldUnits.UuPerMeter;
        Assert.AreEqual(retailCh, ResolverAnchorHeight(p, EffectAttachmentPoint.CasterCenter), 0.002f);
        SkillVisualAction zeroTrail = Part(9, EffectAttachmentPoint.CasterCenter, 0f, 0f, 0f);
        Assert.AreEqual(retailCh, SpawnHeight(zeroTrail, p, 1177), 0.002f);
    }

    [Test]
    public void Issue2732_other_player_TargetCenter_anchor_is_retail_cylinder_center()
    {
        UserEntity u = OtherPlayer("peer");
        float retailCh = 23f / L2WorldUnits.UuPerMeter;
        Assert.AreEqual(retailCh, ResolverAnchorHeight(u, EffectAttachmentPoint.TargetCenter, onTarget: true), 0.002f);
    }

    [Test]
    public void Issue2732_small_monster_center_matches_appearance_half_height()
    {
        MonsterEntity gremlin = Npc("gremlin", 0.2f, 0.3f);
        Assert.AreEqual(0.3f, ResolverAnchorHeight(gremlin, EffectAttachmentPoint.CasterCenter), 0.002f);
    }

    [Test]
    public void Issue2732_large_monster_center_matches_npcgrp_meters()
    {
        MonsterEntity big = Npc("big", 1.5f, 3.2f);
        Assert.AreEqual(3.2f, ResolverAnchorHeight(big, EffectAttachmentPoint.TargetCenter, onTarget: true), 0.002f);
    }

    [Test]
    public void Issue2732_without_collision_caster_center_falls_back_to_feet()
    {
        GameObject go = NewObject("no-cylinder");
        MonsterEntity npc = go.AddComponent<MonsterEntity>();
        npc.Identity = new EntityIdentity { Id = 2999, EntityType = EntityType.Monster, NpcId = 0 };
        npc.Appearance = new Appearance();
        Assert.AreEqual(0f, ResolverAnchorHeight(npc, EffectAttachmentPoint.CasterCenter), 0.002f);
    }

    [Test]
    public void Issue2732_local_player_wind_strike_cast_parts_spawn_heights()
    {
        PlayerEntity p = LocalPlayer("local");
        float retailCh = 23f / L2WorldUnits.UuPerMeter;
        SkillVisualAction ca = Part(9, EffectAttachmentPoint.CasterCenter, 0f, 0f, -1f);
        SkillVisualAction pr = Part(9, EffectAttachmentPoint.CasterCenter, 1f, 0f, 0f);
        Assert.AreEqual(0f, SpawnHeight(ca, p, 1177), 0.002f, "ca (0,0,-1) stays on the floor (step 2 unchanged)");
        Assert.AreEqual(retailCh, SpawnHeight(pr, p, 1177), 0.002f, "pr orb at retail cylinder center height");
    }

    [Test]
    public void Issue2732_local_player_blaze_cast_parts_spawn_heights()
    {
        PlayerEntity p = LocalPlayer("local");
        float retailCh = 23f / L2WorldUnits.UuPerMeter;
        SkillVisualAction ca = Part(9, EffectAttachmentPoint.CasterCenter, 0f, 0f, -1f);
        SkillVisualAction pr = Part(9, EffectAttachmentPoint.CasterCenter, 0f, 0f, 1f);
        Assert.AreEqual(0f, SpawnHeight(ca, p, 1220), 0.002f);
        Assert.AreEqual(retailCh * 2f, SpawnHeight(pr, p, 1220), 0.002f, "pr (0,0,1) is one half-height above cylinder center");
    }

    [Test]
    public void Issue2732_local_player_prominence_cast_orb_spawn_height()
    {
        PlayerEntity p = LocalPlayer("local");
        float retailCh = 23f / L2WorldUnits.UuPerMeter;
        SkillVisualAction ca = Part(9, EffectAttachmentPoint.CasterCenter, 1f, 0f, 0f);
        Assert.AreEqual(retailCh, SpawnHeight(ca, p, 1230), 0.002f);
    }
}
