using System;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

/// <summary>#2844 PR1 — per-instance Weapongrp [Texture, TextureLeft] shield material slots.</summary>
public sealed class WeapongrpShieldTextureBindEditModeTests
{
    const string BucklerPrefab = "Data/Animations/LineageWeapons/buckler_m00_sh";
    const string DarkCrystalPrefab = "Data/Animations/LineageWeapons/dark_crystal_shield_m00_sh";

    static Weapongrp BrigandineOnDarkCrystalMeshGrp => new Weapongrp
    {
        Model = "LineageWeapons.dark_crystal_shield_m00_sh",
        WeaponType = WeaponType.shield,
        Texture = "LineageWeaponsTex.brigandine_shield_t00_sh",
        TextureLeft = "LineageWeaponsTex.brigandine_shield_t01_sh",
    };

    static Weapongrp BucklerGrp => new Weapongrp
    {
        Model = "LineageWeapons.buckler_m00_sh",
        WeaponType = WeaponType.shield,
        Texture = "LineageWeaponsTex.buckler_t00_sh",
        TextureLeft = "LineageWeaponsTex.buckler_t01_sh",
    };

    static Weapongrp RoundShieldGrp => new Weapongrp
    {
        Model = "LineageWeapons.buckler_m00_sh",
        WeaponType = WeaponType.shield,
        Texture = "LineageWeaponsTex.round_shield_t00_sh",
        TextureLeft = "LineageWeaponsTex.round_shield_t01_sh",
    };

    [Test]
    public void Bind_TwoInstancesOnSamePrefab_GetDistinctPerInstanceSlotMaterials()
    {
        GameObject prefab = Resources.Load<GameObject>(BucklerPrefab);
        Assert.IsNotNull(prefab, BucklerPrefab);

        GameObject a = UnityEngine.Object.Instantiate(prefab);
        GameObject b = UnityEngine.Object.Instantiate(prefab);
        try
        {
            WeaponPaperdollMaterialSlots.Bind(a, BucklerGrp, itemId: 1);
            WeaponPaperdollMaterialSlots.Bind(b, RoundShieldGrp, itemId: 2);

            string rearA = RearSlotMaterialBaseName(a);
            string rearB = RearSlotMaterialBaseName(b);
            Assert.AreEqual("buckler_t01_sh", rearA);
            Assert.AreEqual("round_shield_t01_sh", rearB);
            Assert.AreNotEqual(rearA, rearB, "shared-model instances must not share rear slot materials");
        }
        finally
        {
            UnityEngine.Object.DestroyImmediate(a);
            UnityEngine.Object.DestroyImmediate(b);
        }
    }

    [Test]
    public void Bind_AttachApplicator_ReplacesRepairSubmeshDuplicateWithTextureLeft()
    {
        GameObject prefab = Resources.Load<GameObject>(BucklerPrefab);
        Assert.IsNotNull(prefab);
        var mount = new WeaponAttachMount(WeaponAttachSocket.Shield, BucklerGrp.Model);
        Transform socket = new GameObject("Shield_L_Bone").transform;
        GameObject shield = UnityEngine.Object.Instantiate(prefab);
        try
        {
            WeaponAttachApplicator.Apply(
                shield, socket, mount, 1f, CharacterRaceAnimation.MFighter, BucklerGrp, itemId: 7);

            string rear = RearSlotMaterialBaseName(shield);
            Assert.AreEqual("buckler_t01_sh", rear,
                "rear slot must use TextureLeft, not RepairSubmeshMaterials slot-0 duplicate");
        }
        finally
        {
            UnityEngine.Object.DestroyImmediate(shield);
            UnityEngine.Object.DestroyImmediate(socket.gameObject);
        }
    }

    [Test]
    public void Bind_MissingMaterial_LogsError()
    {
        GameObject prefab = Resources.Load<GameObject>(DarkCrystalPrefab);
        Assert.IsNotNull(prefab);
        GameObject go = UnityEngine.Object.Instantiate(prefab);
        try
        {
            LogAssert.Expect(LogType.Error, new Predicate<string>(msg =>
                msg.Contains("[WeaponPaperdollMaterialSlots]")
                && msg.Contains("missing material")
                && msg.Contains("brigandine_shield_t00_sh")));
            WeaponPaperdollMaterialSlots.Bind(go, BrigandineOnDarkCrystalMeshGrp, itemId: 2493);
        }
        finally
        {
            UnityEngine.Object.DestroyImmediate(go);
        }
    }

    [Test]
    public void Bind_DarkCrystalGrp_MissingT01Material_LogsErrorForSecondSlot()
    {
        GameObject prefab = Resources.Load<GameObject>(DarkCrystalPrefab);
        Assert.IsNotNull(prefab);
        var grp = new Weapongrp
        {
            Model = "LineageWeapons.dark_crystal_shield_m00_sh",
            WeaponType = WeaponType.shield,
            Texture = "LineageWeaponsTex.dark_crystal_shield_t00_sh",
            TextureLeft = "LineageWeaponsTex.dark_crystal_shield_t01_sh",
        };
        GameObject go = UnityEngine.Object.Instantiate(prefab);
        Transform socket = new GameObject("Shield_L_Bone").transform;
        try
        {
            LogAssert.Expect(LogType.Error, new Predicate<string>(msg =>
                msg.Contains("[WeaponPaperdollMaterialSlots]")
                && msg.Contains("missing material")
                && msg.Contains("dark_crystal_shield_t01_sh")));
            WeaponAttachApplicator.Apply(go, socket, mount: new WeaponAttachMount(
                WeaponAttachSocket.Shield, grp.Model), paperdollGrp: grp, paperdollItemId: 641);
        }
        finally
        {
            UnityEngine.Object.DestroyImmediate(go);
            UnityEngine.Object.DestroyImmediate(socket.gameObject);
        }
    }

    static string RearSlotMaterialBaseName(GameObject shieldRoot)
    {
        MeshRenderer renderer = shieldRoot.GetComponent<MeshRenderer>();
        Assert.IsNotNull(renderer);
        Material[] mats = renderer.materials;
        Assert.GreaterOrEqual(mats.Length, 2, "shield test mesh needs two submesh slots");
        return L2TwoSidedMaterials.BaseName(mats[1].name);
    }
}