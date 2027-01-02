using System.Collections.Generic;
using System.IO;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;

/// <summary>
/// Refs #2746 / #3572: empirical spawn parent, world position, and rotation for casting attach_on=9 _ta
/// (trail vs cylinder-center modes). Songs/potions use center; phenomenon dance skill_ids use trail.
/// </summary>
public sealed class CastingTaSpawnComparison2746EditModeTests
{
    const int SongOfEarth = 264;
    const int DanceOfWarrior = 271;
    const int HealingPotion = 2031;

    static readonly BindingFlags InstanceNonPublic =
        BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public;

    readonly List<GameObject> _objects = new List<GameObject>();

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

    [Test]
    public void Song_264_center_mode_parents_pawn_root_with_near_zero_pitch()
    {
        SpawnSnapshot center = BuildSnapshot(SongOfEarth, EffectAttachmentPoint.TargetCenter);
        Assert.AreEqual("caster", center.ParentName);
        Assert.Less(Mathf.Abs(NormalizePitch(center.Rotation.eulerAngles.x)), 8f);
    }

    [Test]
    public void Song_264_trail_mode_parents_weapon_bone_with_tilted_pitch()
    {
        SpawnSnapshot trail = BuildSnapshot(SongOfEarth, EffectAttachmentPoint.TargetTrail);
        Assert.AreEqual("Weapon_R_Bone", trail.ParentName);
        Assert.Greater(Mathf.Abs(NormalizePitch(trail.Rotation.eulerAngles.x)), 20f);
    }

    [Test]
    public void Song_264_trail_and_center_world_height_differ_on_tilted_weapon_bone()
    {
        SpawnSnapshot center = BuildSnapshot(SongOfEarth, EffectAttachmentPoint.TargetCenter);
        SpawnSnapshot trail = BuildSnapshot(SongOfEarth, EffectAttachmentPoint.TargetTrail);
        Assert.Greater(
            Mathf.Abs(center.WorldPosition.y - trail.WorldPosition.y),
            0.05f,
            "center Y=" + center.WorldPosition.y + " trail Y=" + trail.WorldPosition.y);
    }

    [Test]
    public void Dance_271_trail_mode_parents_weapon_bone()
    {
        SpawnSnapshot trail = BuildSnapshot(DanceOfWarrior, EffectAttachmentPoint.TargetTrail);
        Assert.AreEqual("Weapon_R_Bone", trail.ParentName);
    }

    [Test]
    public void Potion_2031_center_and_trail_snapshots_document_offset_and_rotation_semantics()
    {
        SpawnSnapshot center = BuildSnapshot(HealingPotion, EffectAttachmentPoint.TargetCenter);
        SpawnSnapshot trail = BuildSnapshot(HealingPotion, EffectAttachmentPoint.TargetTrail);
        Assert.AreEqual("caster", center.ParentName);
        Assert.AreEqual("Weapon_R_Bone", trail.ParentName);
        Assert.Less(Mathf.Abs(NormalizePitch(center.Rotation.eulerAngles.x)), 8f);
        Assert.Greater(Mathf.Abs(NormalizePitch(trail.Rotation.eulerAngles.x)), 20f);
        Assert.Greater(Mathf.Abs(center.WorldPosition.y - trail.WorldPosition.y), 0.05f);
    }

    [Test]
    public void Skills_264_271_2031_spawn_snapshots_trail_vs_center_world_parent_rotation()
    {
        var report = new System.Text.StringBuilder();
        foreach (int skillId in new[] { SongOfEarth, DanceOfWarrior, HealingPotion })
        {
            SpawnSnapshot center = BuildSnapshot(skillId, EffectAttachmentPoint.TargetCenter);
            SpawnSnapshot trail = BuildSnapshot(skillId, EffectAttachmentPoint.TargetTrail);
            report.Append("skill ").Append(skillId).AppendLine();
            report.Append("  center  parent=").Append(center.ParentName)
                .Append(" world=").Append(center.WorldPosition)
                .Append(" rot=").Append(center.Rotation.eulerAngles).AppendLine();
            report.Append("  trail   parent=").Append(trail.ParentName)
                .Append(" world=").Append(trail.WorldPosition)
                .Append(" rot=").Append(trail.Rotation.eulerAngles).AppendLine();
        }

        TestContext.WriteLine(report.ToString());
        Assert.Pass(report.ToString());
    }

    [Test]
    public void Dance_271_catalog_uses_trail_healing_potion_uses_center()
    {
        SkillVisualAction song = CastingTaAction(SongOfEarth);
        SkillVisualAction dance = CastingTaAction(DanceOfWarrior);
        SkillVisualAction potion = CastingTaAction(HealingPotion);
        Assert.AreEqual(EffectAttachmentPoint.TargetCenter, song.Attachment);
        Assert.AreEqual(EffectAttachmentPoint.TargetTrail, dance.Attachment);
        Assert.AreEqual(EffectAttachmentPoint.TargetCenter, potion.Attachment);
        Assert.IsFalse(song.UseCharacterRotation);
        Assert.IsFalse(dance.UseCharacterRotation);
        Assert.IsFalse(potion.UseCharacterRotation);
    }

    [Test]
    public void Phenomenon_dance_skill_365_shares_visual_271_and_trail_anchor()
    {
        SkillVisualResolution r271 = SkillVisualRuntime.Catalog().Resolve(271, 1, _ => true);
        SkillVisualResolution r365 = SkillVisualRuntime.Catalog().Resolve(365, 1, _ => true);
        Assert.AreEqual("skill.phenomenon.271", r365.VisualKey);
        SkillVisualAction a271 = CastingTaAction(r271);
        SkillVisualAction a365 = CastingTaAction(r365);
        Assert.AreEqual(a271.Attachment, a365.Attachment);
        Assert.AreEqual(EffectAttachmentPoint.TargetTrail, a365.Attachment);
    }

    [Test]
    public void Dance_271_center_mode_places_cast_ta_near_feet_not_weapon_height()
    {
        SpawnSnapshot center = BuildSnapshot(DanceOfWarrior, EffectAttachmentPoint.TargetCenter);
        SpawnSnapshot trail = BuildSnapshot(DanceOfWarrior, EffectAttachmentPoint.TargetTrail);
        RetailPawnCylinder.TryGet(
            _lastCaster,
            _lastCaster.transform,
            out _,
            out float halfHeightWorld,
            out _);
        float centerY = RetailPawnCylinder.CenterWorld(_lastCaster.transform, halfHeightWorld).y;
        float feetY = centerY - halfHeightWorld;
        Assert.Less(
            Mathf.Abs(center.WorldPosition.y - feetY),
            0.15f,
            "#3572 center: (0,0,-1) cylinder units from root lands at feet, not overhead sword ribbon");
        Assert.Greater(trail.WorldPosition.y - center.WorldPosition.y, 0.4f);
    }

    PlayerEntity _lastCaster;

    struct SpawnSnapshot
    {
        public Vector3 WorldPosition;
        public string ParentName;
        public Quaternion Rotation;
    }

    SpawnSnapshot BuildSnapshot(int skillId, EffectAttachmentPoint attachOverride)
    {
        const int casterId = 88001;
        PlayerEntity caster = PlayerWithWeaponTrailBone(casterId);
        _lastCaster = caster;
        BindSelfTargetWorld(caster);

        CompositePart[] parts = BuildParts(caster, skillId, casterId);
        CompositePart part = parts[0];
        part.spawnAttachmentPoint = attachOverride;

        var ctx = new EffectResolveContext
        {
            CasterEntity = caster,
            CasterTransform = caster.transform,
            TargetEntity = caster,
            TargetTransform = caster.transform,
            CasterUserId = casterId,
        };

        var resolver = new DefaultEffectAttachmentResolver();
        Assert.IsTrue(part.TryResolveSpawn(resolver, ctx, out Transform follow, out Vector3 anchor));
        Vector3 world = CompositeEffectUtilities.ResolveV2PartSpawnPosition(
            follow,
            anchor,
            part.spawnOffset,
            part.spawnOffsetLocal,
            part.boneAliasLocalOffset);
        Quaternion rot = InvokeV2SpawnRotation(part, follow);
        return new SpawnSnapshot
        {
            WorldPosition = world,
            ParentName = follow != null ? follow.name : "<null>",
            Rotation = rot,
        };
    }

    static SkillVisualAction CastingTaAction(int skillId)
    {
        SkillVisualResolution r = SkillVisualRuntime.Catalog().Resolve(skillId, 1, _ => true);
        return CastingTaAction(r);
    }

    static SkillVisualAction CastingTaAction(SkillVisualResolution r)
    {
        Assert.AreEqual(SkillVisualStatus.Ready, r.Status);
        for (int i = 0; i < r.Actions.Count; i++)
        {
            SkillVisualAction a = r.Actions[i];
            if (string.Equals(a.Phase, "casting", System.StringComparison.OrdinalIgnoreCase) &&
                a.EffectClass != null &&
                a.EffectClass.EndsWith("_ta", System.StringComparison.OrdinalIgnoreCase))
            {
                return a;
            }
        }

        Assert.Fail("no casting _ta");
        return null;
    }

    static Quaternion InvokeV2SpawnRotation(CompositePart part, Transform follow)
    {
        var effect = new GameObject("v2-rot").AddComponent<CompositeEffectV2>();
        MethodInfo resolve = typeof(CompositeEffectV2).GetMethod(
            "ResolveV2SpawnRotation",
            InstanceNonPublic);
        Assert.NotNull(resolve);
        object rot = resolve.Invoke(effect, new object[] { part, follow });
        Object.DestroyImmediate(effect.gameObject);
        return (Quaternion)rot;
    }

    static float NormalizePitch(float degrees)
    {
        if (degrees > 180f)
            degrees -= 360f;
        return degrees;
    }

    static CompositePart[] BuildParts(PlayerEntity caster, int skillId, int targetId)
    {
        SkillVisualResolution resolution = SkillVisualRuntime.Catalog().Resolve(skillId, 1, _ => true);
        Assert.IsTrue(
            SkillVisualPlayback.TryBuildParts(caster, resolution, targetId, out CompositePart[] parts),
            "TryBuildParts skill " + skillId);
        Assert.AreEqual(1, parts.Length);
        return parts;
    }

    PlayerEntity PlayerWithWeaponTrailBone(int objectId)
    {
        GameObject go = NewObject("caster");
        PlayerEntity pawn = go.AddComponent<PlayerEntity>();
        pawn.Identity = new EntityIdentity
        {
            Id = objectId,
            Name = "caster",
            EntityType = EntityType.Player,
            PlayerClass = 0,
        };
        const float chUu = 23f;
        const float rUu = 9f;
        pawn.Appearance = new PlayerAppearance { Sex = 0, CollisionHeight = chUu, CollisionRadius = rUu };
        go.AddComponent<CharacterController>();
        PlayerPawnCollisionApply.BindCharacterController(go, pawn.Appearance);

        GameObject gearGo = NewObject("gear");
        gearGo.transform.SetParent(go.transform, false);
        PlayerGear gear = gearGo.AddComponent<PlayerGear>();
        gear.Initialize(objectId, CharacterRaceAnimation.MMagic);
        Transform weaponBone = NewObject("Weapon_R_Bone").transform;
        weaponBone.SetParent(gearGo.transform, false);
        weaponBone.localPosition = new Vector3(0.2f, 1.2f, 0.5f);
        weaponBone.localRotation = Quaternion.Euler(0f, 35f, 90f);
        typeof(Gear).GetField("_rightHandBone", InstanceNonPublic)?.SetValue(gear, weaponBone);
        typeof(Entity).GetField("_gear", InstanceNonPublic)?.SetValue(pawn, gear);
        return pawn;
    }

    void BindSelfTargetWorld(PlayerEntity caster)
    {
        GameObject worldGo = NewObject("world");
        World world = worldGo.AddComponent<World>();
        var entities = new WorldEntityRegistry<Entity>();
        entities.RegisterPlayer(caster.Identity.Id, caster);
        typeof(World).GetField("_entities", InstanceNonPublic)?.SetValue(world, entities);
        ControllerPacketServices.Bind(gameWorld: world);
    }

    GameObject NewObject(string name)
    {
        var go = new GameObject(name);
        _objects.Add(go);
        return go;
    }
}