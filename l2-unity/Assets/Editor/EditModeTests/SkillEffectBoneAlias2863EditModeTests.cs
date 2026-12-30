using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text.RegularExpressions;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

/// <summary>
/// Refs #2863: skill <c>attach_on=8</c> (UKX alias tags) must not treat <c>e_bone</c> as a literal bone name.
/// </summary>
public sealed class SkillEffectBoneAlias2863EditModeTests
{
    readonly List<UnityEngine.Object> _cleanup = new List<UnityEngine.Object>();

    [TearDown]
    public void TearDown()
    {
        EffectBoneAliasTable.ClearTestOverride();
        EffectBoneAliasResolver.SkillVisualWarnSink.ClearForTests();
        EffectBoneAliasResolver.SkillVisualErrorSink.ClearForTests();
        for (int i = _cleanup.Count - 1; i >= 0; i--)
        {
            if (_cleanup[i] != null)
                UnityEngine.Object.DestroyImmediate(_cleanup[i]);
        }
        _cleanup.Clear();
        LogAssert.ignoreFailingMessages = false;
    }

    T Track<T>(T o) where T : UnityEngine.Object
    {
        if (o != null)
            _cleanup.Add(o);
        return o;
    }

    static void BindGear(Entity entity, Gear gear)
    {
        FieldInfo field = typeof(Entity).GetField("_gear", BindingFlags.Instance | BindingFlags.NonPublic);
        Assert.IsNotNull(field, "Entity._gear");
        field.SetValue(entity, gear);
    }

    Entity MakeMobEntity(string meshRootName, string resolvedBoneChildName)
    {
        GameObject go = Track(new GameObject(meshRootName));
        Entity entity = go.AddComponent<Entity>();
        MonsterGear gear = go.AddComponent<MonsterGear>();
        BindGear(entity, gear);
        GameObject bone = new GameObject(resolvedBoneChildName);
        bone.transform.SetParent(go.transform, false);
        return entity;
    }

    static SkillVisualCatalog LoadCatalog()
    {
        string root = Path.Combine(Application.dataPath, "StreamingAssets", "Data", "Meta", "SkillVisual");
        string error;
        SkillVisualCatalog catalog;
        Assert.IsTrue(SkillVisualCatalog.TryParse(
            File.ReadAllText(Path.GetFullPath(Path.Combine(Application.dataPath, "..", "docs", "interlude-ref", "dats", "skillgrp.tsv"))),
            File.ReadAllText(Path.GetFullPath(Path.Combine(Application.dataPath, "..", "docs", "interlude-ref", "skills", "skill-effect-placement.tsv"))),
            File.ReadAllText(Path.Combine(root, "skill-visual-table.txt")),
            File.ReadAllText(Path.Combine(root, "skill-effects-h5-placement.txt")),
            out catalog,
            out error),
            error);
        return catalog;
    }

    static SkillVisualAction FindAction(SkillVisualResolution resolution, string assetKey)
    {
        for (int i = 0; i < resolution.Actions.Count; i++)
        {
            if (resolution.Actions[i].AssetKey == assetKey)
                return resolution.Actions[i];
        }
        Assert.Fail("missing action " + assetKey);
        return null;
    }

    static HashSet<string> LoadH5PlacementClassNames()
    {
        string path = Path.Combine(
            Application.dataPath, "StreamingAssets", "Data", "Meta", "SkillVisual", "skill-effects-h5-placement.txt");
        var set = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (string line in File.ReadAllLines(path))
        {
            if (string.IsNullOrWhiteSpace(line))
                continue;
            string[] cols = line.Split('\t');
            if (cols.Length == 0)
                continue;
            string cls = cols[0].Trim();
            if (cls.StartsWith("l2_", StringComparison.OrdinalIgnoreCase))
                set.Add(cls);
        }

        return set;
    }

    static string H5ClassFromTableSource(string source)
    {
        if (string.IsNullOrEmpty(source))
            return string.Empty;
        int arrow = source.LastIndexOf(':');
        return arrow >= 0 ? source.Substring(arrow + 1).Trim() : source.Trim();
    }

    static bool TryResolvePart(
        Entity caster,
        Entity target,
        int skillId,
        StationaryPart part,
        out Transform follow,
        out Vector3 world)
    {
        var ctx = new EffectResolveContext
        {
            CasterEntity = caster,
            TargetEntity = target,
            CastData = new MagicCastData { SkillId = skillId },
        };
        return part.TryResolveSpawn(null, ctx, out follow, out world);
    }

    [Test]
    public void Catalog_1078_concentration_shot_uses_EffectBoneAlias_not_literal_named_bone()
    {
        SkillVisualResolution r = LoadCatalog().Resolve(1078, 1, _ => true);
        Assert.AreEqual(SkillVisualStatus.Ready, r.Status);
        SkillVisualAction shot = FindAction(r, "su_concentration_ta");
        Assert.IsTrue(shot.OnTarget);
        Assert.IsTrue(shot.EffectBoneAlias);
        Assert.IsFalse(shot.NamedBone);
        Assert.AreEqual("e_bone", shot.Bone);
        Assert.AreEqual(8, shot.AttachOn);
    }

    [Test]
    public void Skill_1078_target_attach_resolves_head_with_alias_offset_without_missing_bone_error()
    {
        Entity caster = MakeMobEntity("MFighter_m000_b", "Bip01 head");
        Entity target = MakeMobEntity("MFighter_m000_f", "Bip01 head");
        Transform targetHead = target.transform.GetChild(0);

        var part = new StationaryPart
        {
            name = "su_concentration_ta",
            requireEffectBoneAlias = true,
            boneName = "e_bone",
            boneOnTarget = true,
            follow = true,
        };

        LogAssert.NoUnexpectedReceived();
        Assert.IsTrue(TryResolvePart(caster, target, 1078, part, out Transform follow, out _));
        Assert.AreEqual(targetHead, follow);
        Assert.AreEqual(7.8f / L2WorldUnits.UuPerMeter, part.boneAliasLocalOffset.y, 0.001f,
            "MFighter_m000_f e_bone UE Z offset applied once in bone local metres");
    }

    [Test]
    public void EffectBoneAlias_uses_target_mesh_when_boneOnTarget_not_caster()
    {
        Entity caster = MakeMobEntity("MFighter_m000_f", "Bip01 head");
        Entity target = MakeMobEntity("MDarkElf_m000_f", "Bip01 head");
        Transform targetHead = target.transform.GetChild(0);

        var part = new StationaryPart
        {
            requireEffectBoneAlias = true,
            boneName = "e_bone",
            boneOnTarget = true,
        };

        Assert.IsTrue(TryResolvePart(caster, target, 1078, part, out Transform follow, out _));
        Assert.AreEqual(targetHead, follow);
        Assert.AreEqual(7.3f / L2WorldUnits.UuPerMeter, part.boneAliasLocalOffset.y, 0.001f,
            "MDarkElf_m000_f table offset must win over caster MFighter");
    }

    [Test]
    public void Mob_target_Aggression_28_e_bone_resolves_Bone16_on_leech_mesh()
    {
        SkillVisualResolution r = LoadCatalog().Resolve(28, 1, _ => true);
        SkillVisualAction ta = FindAction(r, "ph_hate_ta");
        Assert.IsTrue(ta.EffectBoneAlias);

        Entity caster = MakeMobEntity("MFighter_m000_f", "Bip01 head");
        Entity mob = MakeMobEntity("giant_leech_m00", "Bone16");
        Transform bone16 = mob.transform.GetChild(0);

        var part = new StationaryPart
        {
            requireEffectBoneAlias = true,
            boneName = ta.Bone,
            boneOnTarget = true,
        };
        Assert.IsTrue(TryResolvePart(caster, mob, 28, part, out Transform follow, out _));
        Assert.AreEqual(bone16, follow);
        Assert.AreEqual(25.0f / L2WorldUnits.UuPerMeter, part.boneAliasLocalOffset.y, 0.001f);
    }

    [Test]
    public void Missing_mesh_alias_falls_back_to_root_and_logs_once_per_skill_mesh_alias()
    {
        Entity target = MakeMobEntity("totally_unknown_mesh_xyz", "SomeBone");
        var part = new StationaryPart
        {
            requireEffectBoneAlias = true,
            boneName = "e_bone",
            boneOnTarget = true,
        };

        LogAssert.Expect(LogType.Warning, new Regex("\\[EffectBoneAlias\\].*totally_unknown_mesh_xyz.*entity root"));
        Assert.IsTrue(TryResolvePart(target, target, 1078, part, out Transform follow, out _));
        Assert.AreEqual(target.transform, follow);

        LogAssert.NoUnexpectedReceived();
        Assert.IsTrue(TryResolvePart(target, target, 1078, part, out _, out _));
        LogAssert.NoUnexpectedReceived();
    }

    [Test]
    public void Soulshot_327_without_literal_bone_logs_error_and_does_not_attach_to_head()
    {
        Entity caster = MakeMobEntity("MFighter_m000_f", "Bip01 head");
        Transform head = caster.transform.GetChild(0);
        var part = new StationaryPart
        {
            name = "su_empower_ta",
            requireEffectBoneAlias = true,
            boneName = "soulshot1",
            boneOnTarget = false,
        };
        LogAssert.Expect(LogType.Error, new Regex("\\[SkillVisual\\] unknown alias tag=soulshot1.*not spawning"));
        Assert.IsFalse(TryResolvePart(caster, null, 327, part, out Transform follow, out _));
        Assert.IsNull(follow);
        LogAssert.NoUnexpectedReceived();
    }

    [Test]
    public void Soulshot_2033_casting_without_literal_bones_logs_error_and_does_not_spawn()
    {
        Entity caster = MakeMobEntity("MFighter_m000_f", "Bip01 head");
        var soulshot1 = new StationaryPart
        {
            name = "it_soul_shot_d_ca",
            requireEffectBoneAlias = true,
            boneName = "soulshot1",
        };
        var soulshot2 = new StationaryPart
        {
            name = "it_soul_shot_d_ca",
            requireEffectBoneAlias = true,
            boneName = "soulshot2",
        };
        LogAssert.Expect(LogType.Error, new Regex("\\[SkillVisual\\] unknown alias tag=soulshot1"));
        Assert.IsFalse(TryResolvePart(caster, null, 2033, soulshot1, out _, out _));
        LogAssert.Expect(LogType.Error, new Regex("\\[SkillVisual\\] unknown alias tag=soulshot2"));
        Assert.IsFalse(TryResolvePart(caster, null, 2033, soulshot2, out _, out _));
    }

    [Test]
    public void Soulshot_alias_still_uses_literal_bone_when_not_in_EffectBoneAlias_table()
    {
        SkillVisualAction a327 = FindAction(LoadCatalog().Resolve(327, 1, _ => true), "su_empower_ta");
        Assert.IsTrue(a327.EffectBoneAlias);
        Assert.AreEqual("soulshot1", a327.Bone);

        Entity caster = MakeMobEntity("MFighter_m000_f", "Bip01 head");
        GameObject soulshot = new GameObject("soulshot1");
        soulshot.transform.SetParent(caster.transform, false);

        var part = new StationaryPart
        {
            requireEffectBoneAlias = true,
            boneName = "soulshot1",
            boneOnTarget = false,
        };
        Assert.IsTrue(TryResolvePart(caster, null, 327, part, out Transform follow, out _));
        Assert.AreEqual(soulshot.transform, follow);
        Assert.AreEqual(Vector3.zero, part.boneAliasLocalOffset);
    }

    [Test]
    public void Attach_on_7_literal_named_bone_still_requires_recursive_bone_match()
    {
        Entity entity = MakeMobEntity("MFighter_m000_f", "Bip01 head");
        Transform head = entity.transform.GetChild(0);

        var part = new StationaryPart
        {
            requireNamedBone = true,
            boneName = "Bip01 head",
            boneOnTarget = false,
        };
        Assert.IsTrue(TryResolvePart(entity, null, 368, part, out Transform follow, out _));
        Assert.AreEqual(head, follow);

        part.boneName = "definitely_missing_bone";
        LogAssert.Expect(LogType.Error, new Regex("\\[SkillVisual\\] missing bone=definitely_missing_bone"));
        Assert.IsFalse(TryResolvePart(entity, null, 368, part, out _, out _));
    }

    [Test]
    public void Bone_alias_offset_in_rotated_head_matches_abnormal_spawnOffsetLocal_true_and_false()
    {
        Vector3 aliasOffset = new Vector3(0f, 7.8f / L2WorldUnits.UuPerMeter, 0f);
        GameObject player = Track(new GameObject("MFighter_m000_f"));
        GameObject headGo = new GameObject("Bip01 head");
        headGo.transform.SetParent(player.transform, false);
        headGo.transform.localRotation = Quaternion.Euler(15f, 90f, -10f);
        Transform head = headGo.transform;

        Vector3 abnormalWorld = head.TransformPoint(aliasOffset);

        Vector3 withLocal = CompositeEffectUtilities.ResolveV2PartSpawnPosition(
            head, head.position, Vector3.zero, true, aliasOffset);
        Vector3 withWorld = CompositeEffectUtilities.ResolveV2PartSpawnPosition(
            head, head.position, Vector3.zero, false, aliasOffset);

        Assert.AreEqual(abnormalWorld.x, withLocal.x, 0.0005f);
        Assert.AreEqual(abnormalWorld.y, withLocal.y, 0.0005f);
        Assert.AreEqual(abnormalWorld.z, withLocal.z, 0.0005f);
        Assert.AreEqual(withLocal, withWorld);
    }

    static bool ResolutionHasEffectBoneAlias(SkillVisualResolution resolution)
    {
        if (resolution?.Actions == null)
            return false;
        for (int i = 0; i < resolution.Actions.Count; i++)
        {
            if (resolution.Actions[i].EffectBoneAlias)
                return true;
        }

        return false;
    }

    static SortedSet<int> CollectTableRowSkillsWithEffectBoneAlias(SkillVisualCatalog catalog)
    {
        HashSet<string> h5ClassesWithPlacement = LoadH5PlacementClassNames();
        string tableText = File.ReadAllText(
            Path.Combine(Application.dataPath, "StreamingAssets", "Data", "Meta", "SkillVisual", "skill-visual-table.txt"));
        var found = new SortedSet<int>();
        foreach (string line in tableText.Split('\n'))
        {
            if (string.IsNullOrWhiteSpace(line) || line.StartsWith("skill_id", System.StringComparison.Ordinal))
                continue;
            string[] cols = line.Split('\t');
            if (cols.Length < 1 || !int.TryParse(cols[0], out int skillId))
                continue;

            string binding = cols.Length > 1 ? cols[1].Trim() : string.Empty;
            if (string.Equals(binding, "unresolved", StringComparison.OrdinalIgnoreCase))
            {
                string source = cols.Length > 4 ? cols[4] : string.Empty;
                string h5Class = H5ClassFromTableSource(source);
                if (string.IsNullOrEmpty(h5Class) || !h5ClassesWithPlacement.Contains(h5Class))
                    continue;
            }

            SkillVisualResolution r;
            try
            {
                r = catalog.Resolve(skillId, 1, _ => true);
            }
            catch (InvalidOperationException ex)
            {
                Assert.Fail(
                    "catalog.Resolve must not throw for table skill " + skillId.ToString(System.Globalization.CultureInfo.InvariantCulture)
                    + " binding=" + binding + ": " + ex.Message);
                return found;
            }

            if (ResolutionHasEffectBoneAlias(r))
                found.Add(skillId);
        }

        return found;
    }

    [Test]
    public void Catalog_only_nine_interlude_plan_skills_use_attach_on_8_EffectBoneAlias()
    {
        // Interlude placement skill ids (attach_on=8 alias); most resolve via skillgrp desc / skill.usk, not their own table row.
        int[] gameplaySkillIds = { 28, 254, 1078, 327, 2008, 2033, 4697, 4706, 4710 };
        // skill-visual-table rollup rows that carry the same visuals (e.g. 246 is skill.su.1078 for Concentration).
        int[] tableRowSkillIds = { 246, 254, 302, 2097, 4663 };

        SkillVisualCatalog catalog = LoadCatalog();

        for (int i = 0; i < gameplaySkillIds.Length; i++)
        {
            int skillId = gameplaySkillIds[i];
            SkillVisualResolution r = catalog.Resolve(skillId, 1, _ => true);
            Assert.IsTrue(
                ResolutionHasEffectBoneAlias(r),
                "gameplay skill " + skillId.ToString(System.Globalization.CultureInfo.InvariantCulture)
                + " must expose attach_on=8 via EffectBoneAlias");
        }

        SortedSet<int> tableFound = CollectTableRowSkillsWithEffectBoneAlias(catalog);
        CollectionAssert.AreEquivalent(
            tableRowSkillIds,
            tableFound.ToArray(),
            "skill-visual-table rows with EffectBoneAlias (canonical / alias rollup ids)");
    }

    [Test]
    public void Abnormal_sleep_still_resolves_via_shared_mesh_table_with_same_offset()
    {
        GameObject player = Track(new GameObject("MFighter_m000_f"));
        Entity playerEntity = player.AddComponent<Entity>();
        GameObject head = new GameObject("Bip01 head");
        head.transform.SetParent(player.transform, false);

        playerEntity.SetAbnormalEffectMask(0x00000080u);
        EntityAbnormalVisuals visuals = player.GetComponent<EntityAbnormalVisuals>();
        Assert.IsTrue(visuals.TryGetActiveFx(AbnormalAveFlags.Sleep, out GameObject sleepFx));
        Assert.AreEqual(head.transform, sleepFx.transform.parent);
        Assert.AreEqual(7.8f / L2WorldUnits.UuPerMeter, sleepFx.transform.localPosition.y, 0.001f);
    }
}