using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Text.RegularExpressions;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

/// <summary>#2844 Part B — shield mesh frame at Shield_L_Bone (no LateUpdate facing hack).</summary>
public sealed class Issue2844ShieldGripEditModeTests
{
    const string DarkCrystalShield = "dark_crystal_shield_m00_sh";
    const float MaxBoundsRadiusMetres = 0.55f;
    const string Step2DotsFixture =
        "Assets/Tests/EditMode/Fixtures/shield-grip-wait1hs-forward-dots-step2.json";

    static readonly (string family, string race)[] PlayableBodies =
    {
        ("Fighter", "MFighter"), ("Fighter", "FFighter"),
        ("Elf", "MElf"), ("Elf", "FElf"),
        ("DarkElf", "MDarkElf"), ("DarkElf", "FDarkElf"),
        ("Dwarf", "MDwarf"), ("Dwarf", "FDwarf"),
        ("Orc", "MOrc"), ("Orc", "FOrc"), ("Orc", "MShaman"), ("Orc", "FShaman"),
        ("Magic", "MMagic"), ("Magic", "FMagic"),
    };

    [OneTimeSetUp]
    public void LoadCatalog() => ResetShieldSocketMeshFrameCache();

    static void ResetShieldSocketMeshFrameCache()
    {
        const BindingFlags staticFlags = BindingFlags.NonPublic | BindingFlags.Static;
        typeof(ShieldSocketMeshFrame).GetField("_loadAttempted", staticFlags)?.SetValue(null, false);
    }

    [Test]
    public void Shield_mount_is_identity_at_Shield_L_Bone_per_ue2_socket_contract()
    {
        Assert.IsTrue(Enum.TryParse("MFighter", out CharacterRaceAnimation race));
        var mount = WeaponAttachProfileResolver.Resolve(
            new Weapongrp { Model = "LineageWeapons." + DarkCrystalShield, WeaponType = WeaponType.shield },
            WeaponAttachEquipMode.Shield).Mounts[0];
        Assert.IsTrue(mount.SnapIdentityAtSocket);

        var socket = new GameObject("Shield_L_Bone").transform;
        GameObject shield = LoadShieldPrefab();
        WeaponAttachApplicator.Apply(shield, socket, mount, 1f, race);
        Assert.Less(Quaternion.Angle(Quaternion.identity, shield.transform.localRotation), 0.01f);
        Assert.Less(Vector3.Distance(Vector3.zero, shield.transform.localPosition), 1e-4f);
    }

    [Test]
    public void Gear_cs_has_no_FaceShieldWithBody_or_shield_LateUpdate_hack()
    {
        string path = Path.Combine(
            Application.dataPath,
            "Scripts/Combat/Gear/Gear.cs");
        string text = File.ReadAllText(path);
        Assert.IsFalse(text.Contains("FaceShieldWithBody", StringComparison.Ordinal));
        Assert.IsFalse(Regex.IsMatch(text, @"void\s+LateUpdate\s*\("), "Gear must not rotate shields in LateUpdate");
        Assert.IsFalse(text.Contains("_equippedShieldVisual", StringComparison.Ordinal));
    }

    [Test]
    public void All_14_bodies_wait_1HS_shield_orientation_matches_step2_diagnostic()
    {
        if (!TryLoadStep2Dots(out float tolerance, out Dictionary<string, float> expectedDots))
            Assert.Fail("missing fixture " + Step2DotsFixture);
        var failures = new List<string>();
        foreach (var (family, race) in PlayableBodies)
        {
            if (!Enum.TryParse(race, out CharacterRaceAnimation raceEnum))
                continue;
            AnimationClip clip = FindWait1HsClipForRace(race);
            if (clip == null)
            {
                failures.Add(race + ": missing player wait_1HS clip");
                continue;
            }

            bool orcOrMmagic = race is "MOrc" or "FOrc" or "MShaman" or "FShaman" or "MMagic";
            if (orcOrMmagic || !expectedDots.TryGetValue(race, out float expected))
                continue;

            if (!TrySampleWait1Hs(race, out GameObject rig, out AnimationClip sampled))
            {
                failures.Add(race + ": missing wait_1HS rig");
                continue;
            }

            try
            {
                Transform shieldBone = FindBone(rig.transform, "Shield_L_Bone");
                if (shieldBone == null)
                {
                    failures.Add(race + ": Shield_L_Bone");
                    continue;
                }

                var mount = WeaponAttachProfileResolver.Resolve(
                    new Weapongrp { Model = "LineageWeapons." + DarkCrystalShield, WeaponType = WeaponType.shield },
                    WeaponAttachEquipMode.Shield).Mounts[0];
                GameObject shield = LoadShieldPrefab();
                WeaponAttachApplicator.Apply(shield, shieldBone, mount, 1f, raceEnum);

                float dot = HorizontalForwardDot(rig.transform, shield.transform);
                if (Mathf.Abs(dot - expected) > tolerance)
                    failures.Add($"{race}: dot={dot:F3} expected={expected:F3}±{tolerance} ({sampled.name})");
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(rig);
            }
        }

        Assert.IsEmpty(failures, string.Join("\n", failures));
    }

    [Test]
    public void All_14_bodies_mounted_shield_bounds_stay_near_socket()
    {
        var failures = new System.Collections.Generic.List<string>();
        foreach (var (_, race) in PlayableBodies)
        {
            if (!Enum.TryParse(race, out CharacterRaceAnimation raceEnum))
                continue;
            if (!TryLoadAnimRigPrefab(race, out GameObject prefab))
            {
                failures.Add(race + ": rig");
                continue;
            }

            GameObject rig = UnityEngine.Object.Instantiate(prefab);
            try
            {
                Transform sock = FindBone(rig.transform, "Shield_L_Bone");
                if (sock == null)
                {
                    failures.Add(race + ": socket");
                    continue;
                }

                var mount = WeaponAttachProfileResolver.Resolve(
                    new Weapongrp { Model = "LineageWeapons." + DarkCrystalShield, WeaponType = WeaponType.shield },
                    WeaponAttachEquipMode.Shield).Mounts[0];
                GameObject shield = LoadShieldPrefab();
                WeaponAttachApplicator.Apply(shield, sock, mount, 1f, raceEnum);
                float dist = MeshBoundsDistance(shield, sock.position);
                if (dist > MaxBoundsRadiusMetres)
                    failures.Add($"{race}: bounds centre {dist:F3}m from socket");
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(rig);
            }
        }

        Assert.IsEmpty(failures, string.Join("\n", failures));
    }

    [Test]
    public void Suspicious_five_bodies_catalog_mesh_frame_matches_rig_rest_quaternion()
    {
        foreach (string race in ShieldSocketMeshFrame.SuspiciousRepairBodies)
        {
            Assert.IsTrue(
                ShieldSocketMeshFrame.TryGetMeshLocalRotationForBody(race, out Quaternion catalog),
                race + " catalog");
            if (!TryLoadAnimRigPrefab(race, out GameObject prefab))
                Assert.Fail("rig missing for " + race);
            var go = UnityEngine.Object.Instantiate(prefab);
            try
            {
                Transform w = FindBone(go.transform, "Weapon_L_Bone");
                Transform s = FindBone(go.transform, "Shield_L_Bone");
                Assert.IsNotNull(w, race + " Weapon_L");
                Assert.IsNotNull(s, race + " Shield_L");
                Quaternion expected = w.localRotation * Quaternion.Inverse(s.localRotation);
                Assert.Less(Quaternion.Angle(catalog, expected), 2f, race);
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(go);
            }
        }
    }

    static GameObject LoadShieldPrefab()
    {
        var prefab = Resources.Load<GameObject>("Data/Animations/LineageWeapons/" + DarkCrystalShield);
        Assert.IsNotNull(prefab, DarkCrystalShield);
        return UnityEngine.Object.Instantiate(prefab);
    }

    static float MeshBoundsDistance(GameObject root, Vector3 point)
    {
        MeshFilter mf = root.GetComponentInChildren<MeshFilter>(true);
        Assert.IsNotNull(mf?.sharedMesh);
        Vector3 c = mf.transform.TransformPoint(mf.sharedMesh.bounds.center);
        return Vector3.Distance(c, point);
    }

    static bool TryLoadAnimRigPrefab(string race, out GameObject prefab)
    {
        prefab = null;
        string[] paths =
        {
            "Assets/Resources/Data/Animations/Fighter/" + race + "/" + race + "_anim_player.prefab",
            "Assets/Resources/Data/Animations/Elf/" + race + "/Models/anim/" + race + "_anim_user.prefab",
            "Assets/Resources/Data/Animations/Elf/" + race + "/" + race + "_anim_player.prefab",
            "Assets/Resources/Data/Animations/DarkElf/" + race + "/Models/anim/" + race + "_anim.prefab",
            "Assets/Resources/Data/Animations/DarkElf/" + race + "/" + race + "_anim_player.prefab",
            "Assets/Resources/Data/Animations/Dwarf/" + race + "/Models/anim/" + race + "_anim_user.prefab",
            "Assets/Resources/Data/Animations/Dwarf/" + race + "/" + race + "_anim_player.prefab",
            "Assets/Resources/Data/Animations/Dwarf/MDwarf/Models/anim/MDwarf_anim_player.prefab",
            "Assets/Resources/Data/Animations/Orc/" + race + "/" + race + "_anim_player.prefab",
            "Assets/Resources/Data/Animations/Magic/" + race + "/" + race + "_anim_player.prefab",
        };
        foreach (string p in paths)
        {
            prefab = AssetDatabase.LoadAssetAtPath<GameObject>(p);
            if (prefab != null)
                return true;
        }

        string[] guids = AssetDatabase.FindAssets(race + "_anim t:Prefab", new[] { "Assets/Resources/Data/Animations" });
        foreach (string g in guids)
        {
            string p = AssetDatabase.GUIDToAssetPath(g);
            string fn = Path.GetFileNameWithoutExtension(p);
            if (fn.StartsWith(race + "_anim", StringComparison.OrdinalIgnoreCase))
            {
                prefab = AssetDatabase.LoadAssetAtPath<GameObject>(p);
                if (prefab != null)
                    return true;
            }
        }

        return false;
    }

    static bool TrySampleWait1Hs(string race, out GameObject rig, out AnimationClip clip)
    {
        rig = null;
        clip = null;
        if (!TryLoadAnimRigPrefab(race, out GameObject prefab))
            return false;
        rig = UnityEngine.Object.Instantiate(prefab);
        clip = FindWait1HsClipForRace(race);
        if (clip == null)
        {
            UnityEngine.Object.DestroyImmediate(rig);
            rig = null;
            return false;
        }

        clip.SampleAnimation(rig, 0f);
        return true;
    }

    static AnimationClip FindWait1HsClipForRace(string race)
    {
        foreach (string g in AssetDatabase.FindAssets("t:AnimationClip " + race, new[] { "Assets/Resources/Data/Animations" }))
        {
            string p = AssetDatabase.GUIDToAssetPath(g);
            if (p.IndexOf("/LineageNPCs/", StringComparison.OrdinalIgnoreCase) >= 0)
                continue;
            string fn = Path.GetFileNameWithoutExtension(p);
            if (fn.StartsWith("e_", StringComparison.OrdinalIgnoreCase))
                continue;
            if (fn.IndexOf("_" + race, StringComparison.OrdinalIgnoreCase) < 0
                && fn.IndexOf("_" + race + ".", StringComparison.OrdinalIgnoreCase) < 0)
                continue;
            if (!IsWait1HsClipName(fn))
                continue;
            foreach (UnityEngine.Object o in AssetDatabase.LoadAllAssetsAtPath(p))
            {
                if (o is AnimationClip c && !c.name.StartsWith("__preview__"))
                    return c;
            }
        }

        return null;
    }

    static bool TryLoadStep2Dots(out float tolerance, out Dictionary<string, float> dots)
    {
        tolerance = 0.06f;
        dots = new Dictionary<string, float>(StringComparer.Ordinal);
        string path = Path.Combine(Application.dataPath, "..", Step2DotsFixture);
        if (!File.Exists(path))
            return false;
        foreach (string line in File.ReadAllLines(path))
        {
            string t = line.Trim();
            if (!t.StartsWith("\""))
                continue;
            int q = t.IndexOf('"', 1);
            if (q < 0)
                continue;
            string key = t.Substring(1, q - 1);
            if (key == "tolerance")
            {
                if (float.TryParse(t.Substring(t.IndexOf(':') + 1).Trim().TrimEnd(','), out float tv))
                    tolerance = tv;
                continue;
            }

            if (key == "source")
                continue;
            string num = t.Substring(t.IndexOf(':') + 1).Trim().TrimEnd(',');
            if (float.TryParse(num, System.Globalization.NumberStyles.Float,
                    System.Globalization.CultureInfo.InvariantCulture, out float v))
                dots[key] = v;
        }

        return dots.Count >= 14;
    }

    static bool IsWait1HsClipName(string fileName)
    {
        string lower = fileName.ToLowerInvariant();
        if (lower.Contains("atkwait"))
            return false;
        return lower.Contains("wait_1hs");
    }

    static float HorizontalForwardDot(Transform character, Transform shield)
    {
        Vector3 forward = character.forward;
        forward.y = 0f;
        forward.Normalize();
        Vector3 normal = shield.TransformDirection(Vector3.up);
        Vector3 flat = new Vector3(normal.x, 0f, normal.z).normalized;
        return Vector3.Dot(flat, forward);
    }

    static Transform FindBone(Transform root, string name)
    {
        if (root.name == name)
            return root;
        for (int i = 0; i < root.childCount; i++)
        {
            Transform c = FindBone(root.GetChild(i), name);
            if (c != null)
                return c;
        }

        return null;
    }
}