using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

public sealed class WeaponAttachProfileEditModeTests
{
    [Test]
    public void DualFistSameMesh_MirrorsLeftZAtSocket()
    {
        var grp = new Weapongrp
        {
            Model = "LineageWeapons.demon_splinter_m00_wp",
            ModelLeft = "LineageWeapons.demon_splinter_m00_wp",
            BodyPart = ItemSlot.lrhand,
            WeaponType = WeaponType.dualfist,
        };

        var profile = WeaponAttachProfileResolver.Resolve(grp, WeaponAttachEquipMode.BothHands);
        Assert.AreEqual(2, profile.Mounts.Count);
        Assert.AreEqual(WeaponAttachSocket.RightHand, profile.Mounts[0].Socket);
        Assert.IsFalse(profile.Mounts[0].MirrorScaleZ);
        Assert.AreEqual(WeaponAttachSocket.LeftHand, profile.Mounts[1].Socket);
        Assert.IsTrue(profile.Mounts[1].MirrorScaleZ);
    }

    [Test]
    public void DualSwords_DistinctMeshes_NoMirror()
    {
        var grp = new Weapongrp
        {
            Model = "LineageWeapons.saber_m00_wp",
            ModelLeft = "LineageWeapons.bastard_sword_m00_wp",
            BodyPart = ItemSlot.lrhand,
            WeaponType = WeaponType.dual,
        };

        var profile = WeaponAttachProfileResolver.Resolve(grp, WeaponAttachEquipMode.BothHands);
        Assert.AreEqual("LineageWeapons.bastard_sword_m00_wp", profile.Mounts[1].ModelKey);
        Assert.IsFalse(profile.Mounts[1].MirrorScaleZ);
    }

    [Test]
    public void Mirrored_mount_flips_Z_and_forces_double_sided_materials()
    {
        var shader = Shader.Find("Universal Render Pipeline/Lit");
        Assert.IsNotNull(shader);
        var mat = new Material(shader);
        mat.SetFloat("_Cull", 2f);

        var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
        go.GetComponent<Renderer>().sharedMaterial = mat;
        var socket = new GameObject("Weapon_L_Bone").transform;
        var mount = new WeaponAttachMount(
            WeaponAttachSocket.LeftHand,
            "LineageWeapons.test_m00_wp",
            mirrorScaleZ: true);

        WeaponAttachApplicator.Apply(go, socket, mount);
        Assert.Greater(go.transform.localScale.x, 0f, "MirrorScaleZ must keep localScale.x positive");
        Assert.Greater(go.transform.localScale.y, 0f, "MirrorScaleZ must keep localScale.y positive");
        Assert.Less(go.transform.localScale.z, 0f, "MirrorScaleZ must negate localScale.z");
        float cull = go.GetComponent<Renderer>().sharedMaterial.GetFloat("_Cull");
        Assert.AreEqual(0f, cull, 0.01f);

        Object.DestroyImmediate(socket.gameObject);
        Object.DestroyImmediate(go);
    }

    [Test]
    public void Apply_SnapsIdentityAtSocket()
    {
        var socket = new GameObject("Weapon_R_Bone").transform;
        var weapon = new GameObject("weapon");
        weapon.transform.position = new Vector3(9f, 0f, 0f);
        weapon.transform.rotation = Quaternion.Euler(15f, 30f, 45f);

        var mount = new WeaponAttachMount(WeaponAttachSocket.RightHand, "LineageWeapons.test_m00_wp");
        WeaponAttachApplicator.Apply(weapon, socket, mount);

        Assert.AreEqual(socket, weapon.transform.parent);
        Assert.AreEqual(Vector3.zero, weapon.transform.localPosition);
        Assert.AreEqual(Quaternion.identity, weapon.transform.localRotation);
        Object.DestroyImmediate(socket.gameObject);
        Object.DestroyImmediate(weapon);
    }

    [Test]
    public void Apply_LogsError_WhenSocketMissing()
    {
        var weapon = new GameObject("training_gloves_m00_wp");
        var mount = new WeaponAttachMount(WeaponAttachSocket.LeftHand, "LineageWeapons.training_gloves_m00_wp", mirrorScaleZ: true);
        LogAssert.Expect(LogType.Error, new System.Text.RegularExpressions.Regex("WeaponAttachApplicator.*Cannot attach weapon"));
        WeaponAttachApplicator.Apply(weapon, null, mount);
        Object.DestroyImmediate(weapon);
    }
}
