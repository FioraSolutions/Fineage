using System.Collections.Generic;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;

/// <summary>
/// Refs #3536: Self-buff and target _ta shot rings (PHYS_Trailer) must anchor on the pawn cylinder center,
/// not the EAM_Trail weapon ribbon socket, so magic-circle meshes stay horizontal.
/// </summary>
public sealed class SkillVisualBuffRing3536EditModeTests
{
    const int Shield = 1040;
    const int Concentration = 1078;
    const int CasterId = 7001;

    readonly List<GameObject> _objects = new List<GameObject>();
    static readonly DefaultEffectAttachmentResolver Resolver = new DefaultEffectAttachmentResolver();
    static readonly BindingFlags InstanceNonPublic =
        BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public;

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
    public void Shield_1040_shot_wh_shield_ta_maps_to_target_center()
    {
        SkillVisualResolution r = SkillVisualRuntime.Catalog().Resolve(Shield, 1, _ => true);
        Assert.AreEqual(SkillVisualStatus.Ready, r.Status);
        SkillVisualAction ta = Find(r, "wh_shield_ta");
        Assert.AreEqual(9, ta.AttachOn);
        Assert.IsTrue(ta.OnTarget);
        Assert.AreEqual(EffectAttachmentPoint.TargetCenter, ta.Attachment);
        Assert.AreNotEqual(EffectAttachmentPoint.TargetTrail, ta.Attachment);
    }

    [Test]
    public void Self_buff_shield_ring_follows_entity_root_when_weapon_trail_socket_exists()
    {
        PlayerEntity caster = PlayerWithWeaponTrailBone(CasterId);
        BindSelfTargetWorld(caster);

        CompositePart[] parts = BuildParts(caster, Shield, CasterId);
        CompositePart ta = FindPart(parts, "wh_shield_ta");
        Assert.NotNull(ta);
        Assert.AreEqual(EffectAttachmentPoint.TargetCenter, ta.spawnAttachmentPoint);

        var ctx = new EffectResolveContext
        {
            CasterEntity = caster,
            CasterTransform = caster.transform,
            TargetEntity = caster,
            TargetTransform = caster.transform,
            CasterUserId = CasterId,
        };
        Assert.IsTrue(ta.TryResolveSpawn(Resolver, ctx, out Transform follow, out _));
        Assert.AreEqual(caster.transform, follow, "ring must not parent to Weapon_R_Bone");

        Quaternion rotation = ResolveV2SpawnYawOnlyRotation(ta, follow);
        float pitch = NormalizePitch(rotation.eulerAngles.x);
        Assert.Less(Mathf.Abs(pitch), 8f, "spawn rotation must stay horizontal (no 90° weapon-tilt pitch)");
    }

    [Test]
    public void Concentration_1078_shot_keeps_authored_yaw_and_alias_attach()
    {
        SkillVisualResolution r = SkillVisualRuntime.Catalog().Resolve(Concentration, 1, _ => true);
        SkillVisualAction ta = Find(r, "su_concentration_ta");
        Assert.AreEqual(8, ta.AttachOn);
        Assert.IsTrue(ta.EffectBoneAlias);
        Assert.AreEqual("e_bone", ta.Bone);
        Assert.IsFalse(ta.UseCharacterRotation);
        Assert.AreEqual(-65576f, ta.RotationYaw, 1f);
    }

    static SkillVisualAction Find(SkillVisualResolution r, string effectClass)
    {
        Assert.NotNull(r);
        for (int i = 0; i < r.Actions.Count; i++)
        {
            SkillVisualAction a = r.Actions[i];
            if (string.Equals(a.EffectClass, effectClass, System.StringComparison.OrdinalIgnoreCase))
                return a;
        }

        Assert.Fail("missing effect " + effectClass);
        return null;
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

    PlayerEntity PlayerWithWeaponTrailBone(int objectId)
    {
        GameObject go = NewObject("caster-shield");
        PlayerEntity pawn = go.AddComponent<PlayerEntity>();
        pawn.Identity = new EntityIdentity
        {
            Id = objectId,
            Name = "caster",
            EntityType = EntityType.Player,
            PlayerClass = 0,
        };
        pawn.Appearance = new PlayerAppearance { Sex = 0, CollisionHeight = 23f, CollisionRadius = 9f };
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
        entities.RegisterPlayer(CasterId, caster);
        typeof(World).GetField("_entities", InstanceNonPublic)?.SetValue(world, entities);
        ControllerPacketServices.Bind(gameWorld: world);
    }

    static CompositePart[] BuildParts(PlayerEntity caster, int skillId, int targetId)
    {
        SkillVisualResolution resolution = SkillVisualRuntime.Catalog().Resolve(skillId, 1, _ => true);
        Assert.IsTrue(
            SkillVisualPlayback.TryBuildParts(caster, resolution, targetId, out CompositePart[] parts),
            "TryBuildParts skill " + skillId);
        return parts;
    }

    static Quaternion ResolveV2SpawnYawOnlyRotation(CompositePart part, Transform follow)
    {
        var effect = new GameObject("v2-yaw-test").AddComponent<CompositeEffectV2>();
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

    GameObject NewObject(string name)
    {
        var go = new GameObject(name);
        _objects.Add(go);
        return go;
    }
}