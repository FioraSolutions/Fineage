using System.Collections.Generic;
using System.IO;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

public sealed class GloveEHandFistSocketEditModeTests
{
    const float PosToleranceMetres = 0.0005f;

    [SetUp]
    public void SetUp() => GloveEHandSocketMetadata.ResetCache();

    [TearDown]
    public void TearDown() => GloveEHandSocketMetadata.ClearTestOverride();

    [Test]
    public void Metadata_loads_all_playable_race_base_gloves_with_e_Hand()
    {
        string path = Path.Combine(Application.dataPath, "Resources/Data/Animations/glove_e_hand_sockets.json");
        Assert.IsTrue(File.Exists(path), "Missing exported glove_e_hand_sockets.json");
        string json = File.ReadAllText(path);
        var table = GloveEHandSocketMetadata.ParseJson(json);
        string[] races =
        {
            "MFighter", "FFighter", "MOrc", "FOrc", "MElf", "FElf",
            "MDarkElf", "FDarkElf", "MDwarf", "FDwarf", "MMagic", "FMagic",
            "MShaman", "FShaman",
        };
        foreach (string race in races)
        {
            string key = race.StartsWith("FShaman", System.StringComparison.Ordinal)
                ? race + "_M000_g"
                : race + "_m000_g";
            Assert.IsTrue(table.ContainsKey(key), "Expected base glove entry " + key);
            Assert.IsNotNull(table[key].right, key + " missing right/e_Hand attach");
            Assert.AreEqual("e_Hand", table[key].right.alias);
            Assert.AreEqual("Weapon_R_Bone", table[key].right.bone);
        }
    }

    [Test]
    public void SocketInverse_MFighter_matches_negated_origin_in_metres()
    {
        Assert.IsTrue(GloveEHandSocketMetadata.TryGet("MFighter_m000_g", out var entry));
        Assert.IsTrue(WeaponAttachFistGloveSocket.TryGetSocketInverseLocal(entry.right, rightHand: true, out Vector3 p, out Quaternion r));
        Assert.Less(Quaternion.Angle(r, Quaternion.identity), 0.01f);
        Assert.AreEqual(-0.8f * GloveEHandSocketMetadata.UeUnitToMetres, p.x, PosToleranceMetres);
        Assert.AreEqual(-2.3f * GloveEHandSocketMetadata.UeUnitToMetres, p.y, PosToleranceMetres);
        Assert.AreEqual(0f, p.z, PosToleranceMetres);
    }

    [Test]
    public void SocketInverse_MOrc_matches_measured_UKX_origin()
    {
        Assert.IsTrue(GloveEHandSocketMetadata.TryGet("MOrc_m000_g", out var entry));
        Assert.IsTrue(WeaponAttachFistGloveSocket.TryGetSocketInverseLocal(entry.right, rightHand: true, out Vector3 p, out _));
        Assert.AreEqual(-1.5f * GloveEHandSocketMetadata.UeUnitToMetres, p.x, PosToleranceMetres);
        Assert.AreEqual(-4.3f * GloveEHandSocketMetadata.UeUnitToMetres, p.y, PosToleranceMetres);
    }

    [Test]
    public void Missing_glove_mesh_logs_error_and_does_not_fallback_to_m001()
    {
        GloveEHandSocketMetadata.SetTestOverride(new Dictionary<string, GloveEHandSocketMetadata.Entry>());
        LogAssert.Expect(LogType.Error, new System.Text.RegularExpressions.Regex(
            "Fist weapon attach: missing e_Hand socket metadata for glove mesh 'MFighter_m999_g'"));
        Assert.IsFalse(WeaponAttachFistGloveSocket.TryGetSocketInverseLocal("MFighter_m999_g", true, out _, out _));
    }

    [Test]
    public void Applicator_applies_fist_inverse_before_mirror_scale()
    {
        var go = new GameObject("wpn");
        var socket = new GameObject("Weapon_R_Bone").transform;
        Vector3 invPos = new Vector3(-0.01f, -0.02f, 0f);
        var mount = new WeaponAttachMount(
            WeaponAttachSocket.RightHand,
            "LineageWeapons.training_gloves_m00_wp",
            mirrorScaleZ: false,
            applyFistGloveSocketInverse: true,
            fistGloveSocketInverseLocalPosition: invPos,
            fistGloveSocketInverseLocalRotation: Quaternion.identity,
            snapIdentityAtSocket: false);
        WeaponAttachApplicator.Apply(go, socket, mount);
        Assert.AreEqual(invPos, go.transform.localPosition);
        Assert.AreEqual(Quaternion.identity, go.transform.localRotation);
        Object.DestroyImmediate(go);
        Object.DestroyImmediate(socket.gameObject);
    }

    [Test]
    public void Requires_correction_only_for_handness_7_or_dualfist_type()
    {
        var dualfist = new Weapongrp { Handness = 7, WeaponType = WeaponType.dualfist };
        var sword = new Weapongrp { Handness = 1, WeaponType = WeaponType.sword };
        Assert.IsTrue(WeaponAttachFistGloveSocket.RequiresFistGloveSocketCorrection(dualfist));
        Assert.IsFalse(WeaponAttachFistGloveSocket.RequiresFistGloveSocketCorrection(sword));
    }
}