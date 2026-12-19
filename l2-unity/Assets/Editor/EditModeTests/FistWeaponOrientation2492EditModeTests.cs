using System;
using System.IO;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

/// <summary>
/// #2492 — Regression tests for fist/dualfist weapon hand orientation and left-hand Z-mirror contract
/// across all playable Interlude rigs, plus non-regression for swords/duals/bows/shields.
/// </summary>
public sealed class FistWeaponOrientation2492EditModeTests
{
    [Test]
    public void AllPlayerRigs_WeaponSockets_ShareXY_AndFlipOnlyZ()
    {
        string[] guids = AssetDatabase.FindAssets("_anim_player t:Prefab", new[] { "Assets/Resources/Data/Animations" });
        Assert.Greater(guids.Length, 0, "Expected playable *_anim_player prefabs under Assets/Resources/Data/Animations");

        int checkedRigs = 0;
        foreach (string g in guids)
        {
            string path = AssetDatabase.GUIDToAssetPath(g);
            string fn = Path.GetFileNameWithoutExtension(path);
            if (!fn.EndsWith("_anim_player", StringComparison.OrdinalIgnoreCase))
                continue;

            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            Assert.IsNotNull(prefab, "Failed to load prefab: " + path);
            var go = UnityEngine.Object.Instantiate(prefab);
            try
            {
                string folder = Path.GetDirectoryName(path);
                AnimationClip waitHand = FindExactWaitHandClip(folder);
                if (waitHand != null)
                    waitHand.SampleAnimation(go, 0f);

                AssertHandSocketBasis(go, fn, rightHand: true);
                AssertHandSocketBasis(go, fn, rightHand: false);
                checkedRigs++;
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(go);
            }
        }

        Assert.GreaterOrEqual(checkedRigs, 12, "Expected all 12 playable *_anim_player rigs to be validated");
    }

    [Test]
    public void DualFist_BothHands_SpikesForward_AndBackPlateOnBackOfHand_OnMOrcAndMFighter()
    {
        VerifyDualFistOnBody("MOrc", "training_gloves_m00_wp", expectAsymmetricBackPlate: false);
        VerifyDualFistOnBody("MOrc", "demon_splinter_m00_wp", expectAsymmetricBackPlate: true);
        VerifyDualFistOnBody("MFighter", "training_gloves_m00_wp", expectAsymmetricBackPlate: false);
        VerifyDualFistOnBody("MFighter", "demon_splinter_m00_wp", expectAsymmetricBackPlate: true);
    }

    [Test]
    public void NonFistWeapons_KeepExpectedOrientationAndMirrorPolicy()
    {
        // 1H sword on right hand: no mirror, blade extends along -X (thumb side)
        var sword1h = new Weapongrp
        {
            Model = "LineageWeapons.sword_of_damascus_m00_wp",
            BodyPart = ItemSlot.rhand,
            WeaponType = WeaponType.sword,
        };
        var p1h = WeaponAttachProfileResolver.Resolve(sword1h, WeaponAttachEquipMode.RightHand);
        Assert.AreEqual(1, p1h.Mounts.Count);
        Assert.IsFalse(p1h.Mounts[0].MirrorScaleZ);

        // Same-mesh dual swords: MirrorScaleZ keeps blade on -X (thumb side, normal grip) instead of reverse grip
        var dualSame = new Weapongrp
        {
            Model = "LineageWeapons.sword_of_damascus_m00_wp",
            ModelLeft = "LineageWeapons.sword_of_damascus_m00_wp",
            BodyPart = ItemSlot.lrhand,
            WeaponType = WeaponType.dual,
        };
        var pDualSame = WeaponAttachProfileResolver.Resolve(dualSame, WeaponAttachEquipMode.BothHands);
        Assert.AreEqual(2, pDualSame.Mounts.Count);
        Assert.IsFalse(pDualSame.Mounts[0].MirrorScaleZ);
        Assert.IsTrue(pDualSame.Mounts[1].MirrorScaleZ);

        VerifyDualSwordThumbGripOnBody("MFighter", dualSame);

        // Distinct-mesh dual swords: no mirror
        var dualDistinct = new Weapongrp
        {
            Model = "LineageWeapons.saber_m00_wp",
            ModelLeft = "LineageWeapons.bastard_sword_m00_wp",
            BodyPart = ItemSlot.lrhand,
            WeaponType = WeaponType.dual,
        };
        var pDualDistinct = WeaponAttachProfileResolver.Resolve(dualDistinct, WeaponAttachEquipMode.BothHands);
        Assert.IsFalse(pDualDistinct.Mounts[0].MirrorScaleZ);
        Assert.IsFalse(pDualDistinct.Mounts[1].MirrorScaleZ);

        // Bow and shield: no mirror
        var bow = new Weapongrp { Model = "LineageWeapons.short_bow_m00_wp", WeaponType = WeaponType.bow };
        var pBow = WeaponAttachProfileResolver.Resolve(bow, WeaponAttachEquipMode.Bow);
        Assert.IsFalse(pBow.Mounts[0].MirrorScaleZ);

        var shield = new Weapongrp { Model = "LineageWeapons.wooden_shield_m00_sh", WeaponType = WeaponType.shield };
        var pShield = WeaponAttachProfileResolver.Resolve(shield, WeaponAttachEquipMode.Shield);
        Assert.IsFalse(pShield.Mounts[0].MirrorScaleZ);
        Assert.IsTrue(pShield.Mounts[0].DoubleSidedMaterials);
    }

    static void VerifyDualFistOnBody(string body, string weaponModel, bool expectAsymmetricBackPlate)
    {
        GameObject rigPrefab = LoadAnimPlayer(body, out string folder);
        GameObject wpnPrefab = Resources.Load<GameObject>("Data/Animations/LineageWeapons/" + weaponModel);
        Assert.IsNotNull(rigPrefab, "Missing anim_player prefab for " + body);
        Assert.IsNotNull(wpnPrefab, "Missing weapon prefab: " + weaponModel);

        var grp = new Weapongrp
        {
            Model = "LineageWeapons." + weaponModel,
            ModelLeft = "LineageWeapons." + weaponModel,
            BodyPart = ItemSlot.lrhand,
            WeaponType = WeaponType.dualfist,
        };
        var profile = WeaponAttachProfileResolver.Resolve(grp, WeaponAttachEquipMode.BothHands);
        Assert.AreEqual(2, profile.Mounts.Count);

        var rig = UnityEngine.Object.Instantiate(rigPrefab);
        try
        {
            AnimationClip waitHand = FindExactWaitHandClip(folder);
            if (waitHand != null)
                waitHand.SampleAnimation(rig, 0f);

            CheckMountedFistHand(rig, body, weaponModel, wpnPrefab, profile.Mounts[0], rightHand: true, expectAsymmetricBackPlate);
            CheckMountedFistHand(rig, body, weaponModel, wpnPrefab, profile.Mounts[1], rightHand: false, expectAsymmetricBackPlate);
        }
        finally
        {
            UnityEngine.Object.DestroyImmediate(rig);
        }
    }

    static void CheckMountedFistHand(
        GameObject rig,
        string body,
        string weaponModel,
        GameObject wpnPrefab,
        WeaponAttachMount mount,
        bool rightHand,
        bool expectAsymmetricBackPlate)
    {
        string side = rightHand ? "R" : "L";
        Transform hand = FindBone(rig.transform, "Bip01_" + side + "_Hand");
        Transform f1 = FindBone(rig.transform, "Bip01_" + side + "_Finger1");
        Transform f0 = FindBone(rig.transform, "Bip01_" + side + "_Finger0");
        Transform sock = FindBone(rig.transform, "Weapon_" + side + "_Bone");
        Assert.IsNotNull(sock, body + " missing Weapon_" + side + "_Bone");

        Vector3 knuckleFwd = (f1.position - hand.position).normalized;
        Vector3 thumbDir = (f0.position - hand.position).normalized;
        Vector3 palmNorm = rightHand
            ? Vector3.Cross(knuckleFwd, thumbDir).normalized
            : Vector3.Cross(thumbDir, knuckleFwd).normalized;

        GameObject wpn = UnityEngine.Object.Instantiate(wpnPrefab);
        mount = ApplyBaseGloveFistSocketMount(mount, body, rightHand);
        WeaponAttachApplicator.Apply(wpn, sock, mount);

        MeshFilter mf = wpn.GetComponentInChildren<MeshFilter>(true);
        Assert.IsNotNull(mf, weaponModel + " missing MeshFilter");
        Assert.IsNotNull(mf.sharedMesh, weaponModel + " missing sharedMesh");

        Vector3[] verts = mf.sharedMesh.vertices;
        float minFwd = float.MaxValue, maxFwd = float.MinValue;
        float minPalm = float.MaxValue, maxPalm = float.MinValue;
        for (int i = 0; i < verts.Length; i++)
        {
            Vector3 worldDelta = mf.transform.TransformPoint(verts[i]) - sock.position;
            float fwd = Vector3.Dot(worldDelta, knuckleFwd);
            float palm = Vector3.Dot(worldDelta, palmNorm);
            if (fwd < minFwd) minFwd = fwd;
            if (fwd > maxFwd) maxFwd = fwd;
            if (palm < minPalm) minPalm = palm;
            if (palm > maxPalm) maxPalm = palm;
        }

        // Spikes / striking face must extend forward out of the knuckles (+knuckleFwd), larger than rear overhang
        Assert.Greater(
            maxFwd,
            Mathf.Abs(minFwd),
            body + " " + side + " " + weaponModel + ": spikes must point forward along knuckleFwd (maxFwd=" + maxFwd + ", minFwd=" + minFwd + ")");

        if (expectAsymmetricBackPlate)
        {
            // Back-of-hand armguard must extend on -palmNorm (back of hand), NOT +palmNorm (inside palm)
            Assert.Greater(
                Mathf.Abs(minPalm),
                maxPalm,
                body + " " + side + " " + weaponModel + ": back-of-hand armguard must sit on back of hand (-palmNorm), not palm side (minPalm=" + minPalm + ", maxPalm=" + maxPalm + ")");
        }
    }

    static void VerifyDualSwordThumbGripOnBody(string body, Weapongrp grp)
    {
        GameObject rigPrefab = LoadAnimPlayer(body, out string folder);
        GameObject wpnPrefab = Resources.Load<GameObject>("Data/Animations/LineageWeapons/sword_of_damascus_m00_wp");
        Assert.IsNotNull(rigPrefab);
        Assert.IsNotNull(wpnPrefab);

        var profile = WeaponAttachProfileResolver.Resolve(grp, WeaponAttachEquipMode.BothHands);
        var rig = UnityEngine.Object.Instantiate(rigPrefab);
        try
        {
            for (int h = 0; h < 2; h++)
            {
                bool rightHand = h == 0;
                string side = rightHand ? "R" : "L";
                Transform hand = FindBone(rig.transform, "Bip01_" + side + "_Hand");
                Transform f0 = FindBone(rig.transform, "Bip01_" + side + "_Finger0");
                Transform sock = FindBone(rig.transform, "Weapon_" + side + "_Bone");
                Vector3 thumbDir = (f0.position - hand.position).normalized;

                GameObject wpn = UnityEngine.Object.Instantiate(wpnPrefab);
                WeaponAttachApplicator.Apply(wpn, sock, profile.Mounts[h]);
                MeshFilter mf = wpn.GetComponentInChildren<MeshFilter>(true);
                Vector3[] verts = mf.sharedMesh.vertices;
                float minThumb = float.MaxValue, maxThumb = float.MinValue;
                for (int i = 0; i < verts.Length; i++)
                {
                    float p = Vector3.Dot(mf.transform.TransformPoint(verts[i]) - sock.position, thumbDir);
                    if (p < minThumb) minThumb = p;
                    if (p > maxThumb) maxThumb = p;
                }

                // Sword blade extends along thumbDir (+maxThumb >> |minThumb|), never reversed into pinky side
                Assert.Greater(
                    maxThumb,
                    Mathf.Abs(minThumb),
                    body + " " + side + " dual sword blade must extend along thumb side (maxThumb=" + maxThumb + ", minThumb=" + minThumb + ")");
            }
        }
        finally
        {
            UnityEngine.Object.DestroyImmediate(rig);
        }
    }

    static void AssertHandSocketBasis(GameObject rig, string body, bool rightHand)
    {
        string side = rightHand ? "R" : "L";
        Transform hand = FindBone(rig.transform, "Bip01_" + side + "_Hand");
        Transform f1 = FindBone(rig.transform, "Bip01_" + side + "_Finger1");
        Transform f0 = FindBone(rig.transform, "Bip01_" + side + "_Finger0");
        Transform sock = FindBone(rig.transform, "Weapon_" + side + "_Bone");
        Assert.IsNotNull(hand, body + " missing Bip01_" + side + "_Hand");
        Assert.IsNotNull(f1, body + " missing Bip01_" + side + "_Finger1");
        Assert.IsNotNull(f0, body + " missing Bip01_" + side + "_Finger0");
        Assert.IsNotNull(sock, body + " missing Weapon_" + side + "_Bone");

        Vector3 knuckleFwd = (f1.position - hand.position).normalized;
        Vector3 thumbDir = (f0.position - hand.position).normalized;
        Vector3 palmNorm = rightHand
            ? Vector3.Cross(knuckleFwd, thumbDir).normalized
            : Vector3.Cross(thumbDir, knuckleFwd).normalized;

        Assert.Greater(Vector3.Dot(knuckleFwd, -sock.up), 0.85f, body + " " + side + ": -Y must align with knuckleFwd");
        Assert.Greater(Vector3.Dot(thumbDir, -sock.right), 0.45f, body + " " + side + ": -X must align with thumbDir");
        float palmDotZ = Vector3.Dot(palmNorm, sock.forward);
        if (rightHand)
            Assert.Less(palmDotZ, -0.85f, body + " R: +Z must point out back of hand (-palmNorm)");
        else
            Assert.Greater(palmDotZ, 0.85f, body + " L: +Z must point into palm (+palmNorm, requiring MirrorScaleZ)");
    }

    static GameObject LoadAnimPlayer(string body, out string folder)
    {
        string[] guids = AssetDatabase.FindAssets(body + "_anim_player t:Prefab", new[] { "Assets/Resources/Data/Animations" });
        foreach (string g in guids)
        {
            string p = AssetDatabase.GUIDToAssetPath(g);
            if (Path.GetFileNameWithoutExtension(p).Equals(body + "_anim_player", StringComparison.OrdinalIgnoreCase))
            {
                folder = Path.GetDirectoryName(p);
                return AssetDatabase.LoadAssetAtPath<GameObject>(p);
            }
        }
        folder = null;
        return null;
    }

    static AnimationClip FindExactWaitHandClip(string folder)
    {
        if (string.IsNullOrEmpty(folder))
            return null;
        string[] guids = AssetDatabase.FindAssets("t:AnimationClip", new[] { folder });
        foreach (string g in guids)
        {
            string p = AssetDatabase.GUIDToAssetPath(g);
            string fn = Path.GetFileNameWithoutExtension(p);
            if (fn.IndexOf("wait_Hand", StringComparison.OrdinalIgnoreCase) >= 0
                && fn.IndexOf("atkWait", StringComparison.OrdinalIgnoreCase) < 0)
            {
                foreach (var obj in AssetDatabase.LoadAllAssetsAtPath(p))
                    if (obj is AnimationClip c && !c.name.StartsWith("__preview__"))
                        return c;
            }
        }
        return null;
    }

    static WeaponAttachMount ApplyBaseGloveFistSocketMount(WeaponAttachMount mount, string body, bool rightHand)
    {
        string gloveKey = body + "_m000_g";
        if (string.Equals(body, "FShaman", StringComparison.Ordinal))
            gloveKey = "FShaman_M000_g";
        if (WeaponAttachFistGloveSocket.TryGetSocketInverseLocal(gloveKey, rightHand, out Vector3 p, out Quaternion r))
            return mount.WithFistGloveSocketInverse(p, r);
        return mount;
    }

    static Transform FindBone(Transform root, string name)
    {
        if (root.name == name) return root;
        for (int i = 0; i < root.childCount; i++)
        {
            Transform r = FindBone(root.GetChild(i), name);
            if (r != null) return r;
        }
        return null;
    }
}
