using System.Reflection;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

/// <summary>#3053 — beast weapon-charge attach points (wolf / strider / servitor) and fail-loud when missing.</summary>
public sealed class WeaponChargeAttach3053EditModeTests
{
    const int BeastSoulSkillId = 2033;

    [Test]
    public void Wolf_charge_attach_uses_soulshot_alias_not_entity_root()
    {
        MonsterEntity wolf = SpawnBeastWithSoulshotAlias("wolf_m00", new Vector3(2f, 1.2f, 0f));
        try
        {
            Assert.IsTrue(WeaponChargeAttach.TryResolve(wolf, BeastSoulSkillId, out Transform attach));
            Assert.AreNotEqual(wolf.transform, attach);
            Assert.Greater(attach.position.y, wolf.transform.position.y + 0.5f);
        }
        finally
        {
            Object.DestroyImmediate(wolf.gameObject);
        }
    }

    [Test]
    public void Strider_charge_attach_uses_soulshot_alias_on_mesh()
    {
        MonsterEntity strider = SpawnBeastWithSoulshotAlias("strider", new Vector3(-1f, 1.5f, 0.5f));
        try
        {
            Assert.IsTrue(WeaponChargeAttach.TryResolve(strider, BeastSoulSkillId, out Transform attach));
            Assert.AreEqual("soulshot1", attach.name);
        }
        finally
        {
            Object.DestroyImmediate(strider.gameObject);
        }
    }

    [Test]
    public void Servitor_with_weapon_mesh_uses_weapon_transform()
    {
        var root = new GameObject("servitor");
        PlayerEntity servitor = root.AddComponent<PlayerEntity>();
        Gear gear = root.AddComponent<Gear>();
        SetEntityGear(servitor, gear);
        var hand = new GameObject("Sword Bone");
        hand.transform.SetParent(root.transform);
        var weapon = new GameObject(Gear.weaponName + "_test");
        weapon.transform.SetParent(hand.transform);
        weapon.transform.position = new Vector3(0f, 1.1f, 0.3f);
        try
        {
            Assert.IsTrue(WeaponChargeAttach.TryResolve(servitor, BeastSoulSkillId, out Transform attach));
            Assert.AreEqual(weapon.transform, attach);
        }
        finally
        {
            Object.DestroyImmediate(root);
        }
    }

    [Test]
    public void Missing_attach_points_fail_without_feet_fallback()
    {
        var root = new GameObject("bare-beast");
        MonsterEntity beast = root.AddComponent<MonsterEntity>();
        try
        {
            LogAssert.Expect(LogType.Error, new System.Text.RegularExpressions.Regex("\\[WeaponCharge\\] cannot attach"));
            WeaponChargeAttach.LogAttachFailureOnce(2033, beast, BeastSoulSkillId);
            Assert.IsFalse(WeaponChargeAttach.TryResolve(beast, BeastSoulSkillId, out _));
        }
        finally
        {
            Object.DestroyImmediate(root);
        }
    }

    static MonsterEntity SpawnBeastWithSoulshotAlias(string meshToken, Vector3 aliasWorldPos)
    {
        var root = new GameObject("beast-" + meshToken);
        MonsterEntity entity = root.AddComponent<MonsterEntity>();
        Gear gear = root.AddComponent<Gear>();
        SetEntityGear(entity, gear);
        var meshGo = new GameObject("LineageMonsters." + meshToken);
        meshGo.transform.SetParent(root.transform);
        var alias = new GameObject(WeaponChargeAttach.BeastSoulAliasPrimary);
        alias.transform.SetParent(meshGo.transform);
        alias.transform.position = aliasWorldPos;
        return entity;
    }

    static void SetEntityGear(Entity entity, Gear gear) =>
        typeof(Entity).GetField("_gear", BindingFlags.Instance | BindingFlags.NonPublic)?.SetValue(entity, gear);
}