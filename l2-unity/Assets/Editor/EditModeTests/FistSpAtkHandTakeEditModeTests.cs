using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using NUnit.Framework;
using UnityEngine;

/// <summary>
/// #2289 / #2319-#2325: a fist weapon (WeaponType.fist / dualfist) swings its normal attack with the dual takes, but its
/// SpAtk skill phases play the retail Hand take (Orc.ukx has no SpAtk*_Dual_*; SpAtk06..26 exist only as _Hand_).
/// The tokens come from the production functions the pawn uses for its equipped weapon's weapongrp row:
/// LineageWarriorBodyWeapon.BodyToken (AnimationManager.GetEquipAnimName, Entity locomotion token) and
/// LineageWarriorBodyWeapon.SpAtkToken (AnimationManager.GetSpAtkEquipAnimName → BodyProfileOf and the timing clip lookup).
/// </summary>
public sealed class FistSpAtkHandTakeEditModeTests
{
    [OneTimeSetUp]
    public void LoadCatalogs()
    {
        AnimTweenTable.Instance.Initialize();
        InterludeAnimResourceTakeTable.EnsureLoaded();
        LineageWarriorAnimAlias.EnsureLoaded();
        EditModeSkillgrp.Bind();
    }

    [Test]
    public void SpAtk_equip_suffix_comes_from_handness_and_LineageWarrior_int_not_WeaponType_fist_branch()
    {
        Assert.AreEqual("dual", WeaponTypeParser.GetWeaponAnim(WeaponType.fist));
        Assert.AreEqual("dual", WeaponTypeParser.GetSpAtkWeaponAnim(WeaponType.fist), "GetSpAtkWeaponAnim follows GetWeaponAnim; handness rule lives in GetSpAtkEquipAnimName");
        string dualfistBody = BodyToken("MOrc", DualfistItemId);
        Assert.AreEqual("hand", dualfistBody);
        Assert.AreEqual("dualfist", SpAtkToken(dualfistBody, DualfistItemId));
        Assert.AreEqual("dual", SpAtkToken(BodyToken("MOrc", DualSwordItemId), DualSwordItemId));
        foreach (WeaponType t in new[] { WeaponType.dual, WeaponType.sword, WeaponType.bigword, WeaponType.pole, WeaponType.bow, WeaponType.blunt, WeaponType.dagger })
            Assert.AreEqual(WeaponTypeParser.GetWeaponAnim(t), WeaponTypeParser.GetSpAtkWeaponAnim(t), "SpAtk suffix of " + t);
    }

    [Test]
    public void Dualfist_skills_plan_their_SpAtk_phase_with_the_Hand_take_on_Orc_bodies()
    {
        List<int> skills = DualfistSkills();
        Assert.IsNotEmpty(skills, "no player-tree skill requires DUALFIST");
        int objectId = 900489;
        foreach (string body in new[] { "MOrc", "FOrc" })
        {
            foreach (int fists in new[] { DualfistItemId })
            {
                // LineageWarrior.int: MOrc/FOrc Wait/Atk*[7] = *_Hand_*; the gear token "dual" is the attack style only.
                string bodyToken = BodyToken(body, fists);
                Assert.AreEqual("hand", bodyToken, body + " item " + fists + ": locomotion/normal attack token");
                string spAtkToken = SpAtkToken(bodyToken, fists);
                Assert.AreEqual("dualfist", spAtkToken, body + " item " + fists + ": SpAtk token (LineageWarrior.int index 7)");
                // A gear-less timing pawn carries one token for both reads; it is the SpAtk token, the one the cast plan uses.
                using (var real = new SkillPlanRealTiming(objectId++, body, spAtkToken))
                {
                    foreach (int skillId in skills)
                    {
                        MagicSkillUseDto use = real.Use(skillId, 4000, 4000, real.ObjectId, 1);
                        if (use.Kind != MagicSkillUseKind.Cast)
                            continue;
                        AnimationCombo combo = SkillExecutionPlanResolver.CastComboOf(use);
                        SkillExecutionPlan plan = real.Build(
                            use, SkillExecutionPlanResolver.PlayerCastKindOf(use), combo.GetAnimCycle(),
                            () => real.Manager.BodyProfileOf(real.ObjectId));
                        Assert.IsNotEmpty(plan.Phases, "skill " + skillId + " on " + body + " has no phase");
                        for (int i = 0; i < plan.Phases.Count; i++)
                        {
                            string clip = plan.Phases[i].Clip ?? "";
                            Assert.Greater(plan.Timing.ClipDurations[i], 0f,
                                "skill " + skillId + " on " + body + " item " + fists + " phase " + i + " '" + clip + "' has no clip");
                            if (clip.IndexOf("SpAtk", StringComparison.OrdinalIgnoreCase) >= 0)
                                StringAssert.DoesNotContain("dual", clip.ToLowerInvariant(),
                                    "skill " + skillId + " on " + body + " item " + fists + " phase " + i + " '" + clip + "' must not use a Dual take");
                        }
                    }
                }
            }

            Assert.AreEqual("dual", SpAtkToken(BodyToken(body, DualSwordItemId), DualSwordItemId),
                body + " dual swords keep the dual SpAtk suffix");
        }
    }

    [Test]
    public void Starter_fist_items_handness_3_keep_the_dual_SpAtk_suffix()
    {
        // weapongrp: 244-252 (race "Fighter Fist") are handness 3, weapon_type 0.
        // Retail stance for handness 3 is dual (Lineage2Elbera character-pipeline 7.4), so SpAtk keeps dual.
        foreach (string body in new[] { "MOrc", "FOrc", "MFighter" })
        {
            Assert.AreEqual(3, WeaponGrp(StarterFistItemId).Handness, "starter fist 244 weapongrp handness");
            string normal = BodyToken(body, StarterFistItemId);
            Assert.AreEqual(normal, SpAtkToken(normal, StarterFistItemId),
                body + " starter fist (handness 3) must keep its normal-attack suffix for SpAtk, got normal " + normal);
        }
    }

    /// <summary>
    /// #2331: MOrc with fists (handness 7) idled like a woman. LineageWarrior.int MOrc: WaitAnimName[7]=wait_Hand_MOrc,
    /// AtkWaitAnimName[7]=atkWait_Hand_MOrc, Walk/Run[7]=*_Hand_MOrc, Atk01-03[7]=Atk0N_Hand_MOrc. The body token must be
    /// "hand" for the world pawn (GetEquipAnimName, locomotion rates) and for every SpAtk-independent stance.
    /// Dual swords (handness 3) keep "dual"; starter fists (handness 3) keep "dual".
    /// </summary>
    [Test]
    public void Dualfist_body_token_is_the_LineageWarrior_int_index7_stance_on_all_bodies()
    {
        string[] bodies = { "MFighter", "FFighter", "MMagic", "FMagic", "MElf", "FElf", "MDarkElf", "FDarkElf",
            "MOrc", "FOrc", "MShaman", "FShaman", "MDwarf", "FDwarf" };
        foreach (string body in bodies)
        {
            Assert.IsTrue(LineageWarriorAnimAlias.TryGetSlot(body, "WaitAnimName", 7, out string wait7), body + " WaitAnimName[7]");
            string retail = LineageWarriorAnimAlias.CanonicalWeaponToken(wait7.Split('_')[1]);
            // One function serves GetEquipAnimName and the Entity locomotion token (LineageWarriorBodyWeapon.Token).
            Assert.AreEqual(retail, BodyToken(body, DualfistItemId),
                body + " item " + DualfistItemId + ": body/locomotion token must follow LineageWarrior.int WaitAnimName[7]=" + wait7);
            if (body == "MOrc")
                Assert.AreEqual("hand", retail, "MOrc WaitAnimName[7]");

            Assert.AreEqual("dual", BodyToken(body, DualSwordItemId), body + " dual swords keep the dual stance");
            // 244: weapongrp handness 3 (WT_DUAL, Pawn.uc:30-41); LineageWarrior.int WaitAnimName[3] = wait_Dual_<body>
            // on all 14 bodies, although its weapon_type 0 makes the gear token "hand".
            Assert.AreEqual("dual", BodyToken(body, StarterFistItemId),
                body + " starter fists (handness 3) keep the dual stance");
        }
    }

    /// <summary>253 Spiked Gloves: Mobius DUALFIST, weapongrp handness 7.</summary>
    const int DualfistItemId = 253;
    /// <summary>1299: dual swords, weapongrp handness 3.</summary>
    const int DualSwordItemId = 1299;
    /// <summary>244 Elven Fighter Fist: Mobius FIST starter, weapongrp handness 3.</summary>
    const int StarterFistItemId = 244;

    static Weapongrp WeaponGrp(int itemId)
    {
        WeapongrpTable table = WeapongrpTable.TryLoadForEditModeTests();
        if (table == null || table.WeaponGrps == null || table.WeaponGrps.Count == 0)
            throw new InvalidOperationException("FistSpAtk test: Weapongrp_interlude.txt not loaded");
        if (!table.WeaponGrps.TryGetValue(itemId, out Weapongrp grp) || grp == null)
            throw new InvalidOperationException("FistSpAtk test: weapon item " + itemId + " has no row in Weapongrp_interlude.txt");
        return grp;
    }

    static string BodyToken(string body, int itemId) =>
        LineageWarriorBodyWeapon.BodyToken(body, itemId, WeaponGrp(itemId));

    static string SpAtkToken(string bodyToken, int itemId) =>
        LineageWarriorBodyWeapon.SpAtkToken(bodyToken, itemId, WeaponGrp(itemId));

    [Serializable] sealed class TreesFile { public TreeRow[] trees; }
    [Serializable] sealed class TreeRow { public SkillRow[] skills; }
    [Serializable] sealed class SkillRow { public int skillId; }

    /// <summary>Player-tree skills whose Mobius cast requirement is DUALFIST (skill-weapon-conditions.tsv skill rows).</summary>
    static List<int> DualfistSkills()
    {
        string path = Path.GetFullPath(Path.Combine(
            Application.dataPath, "..", "docs", "interlude-ref", "skills", "skill-weapon-conditions.tsv"));
        if (!File.Exists(path))
            throw new FileNotFoundException("FistSpAtk test: no skill weapon conditions at " + path, path);
        string treesPath = Path.Combine(Path.GetDirectoryName(path), "player-skill-trees.json");
        if (!File.Exists(treesPath))
            throw new FileNotFoundException("FistSpAtk test: no class skill trees at " + treesPath, treesPath);
        TreesFile trees = JsonUtility.FromJson<TreesFile>(File.ReadAllText(treesPath));
        if (trees == null || trees.trees == null)
            throw new InvalidOperationException("FistSpAtk test: player skill trees at " + treesPath + " did not parse");
        var inTree = new HashSet<int>();
        foreach (TreeRow tree in trees.trees)
        {
            if (tree?.skills == null)
                continue;
            foreach (SkillRow row in tree.skills)
                inTree.Add(row.skillId);
        }
        var result = new List<int>();
        foreach (string line in File.ReadAllLines(path))
        {
            string[] c = line.Split('\t');
            if (c.Length < 6 || c[0] != "skill")
                continue;
            if (!c[3].Split(',').Contains("DUALFIST"))
                continue;
            int id = int.Parse(c[1]);
            if (inTree.Contains(id))
                result.Add(id);
        }
        return result;
    }
}
