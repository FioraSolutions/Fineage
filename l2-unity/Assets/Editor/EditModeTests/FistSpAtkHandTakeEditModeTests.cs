using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

/// <summary>
/// #2289 / #2319-#2325: a fist weapon (WeaponType.fist / dualfist) swings its normal attack with the dual takes, but its
/// SpAtk skill phases play the retail Hand take (Orc.ukx has no SpAtk*_Dual_*; SpAtk06..26 exist only as _Hand_).
/// The pawn here is a real PlayerEntity with PlayerGear registered as the animation actor, so the suffix comes from the
/// equipped WeaponType through AnimationManager.GetSpAtkEquipAnimName -> WeaponTypeParser.GetSpAtkWeaponAnim.
/// </summary>
public sealed class FistSpAtkHandTakeEditModeTests
{
    const string RaceControllers = "Assets/Resources/Data/Animations/Animator/Player/";
    readonly List<GameObject> _objects = new List<GameObject>();

    [OneTimeSetUp]
    public void LoadCatalogs()
    {
        AnimTweenTable.Instance.Initialize();
        InterludeAnimResourceTakeTable.EnsureLoaded();
        LineageWarriorAnimAlias.EnsureLoaded();
        EditModeSkillgrp.Bind();
    }

    [TearDown]
    public void DestroyObjects()
    {
        foreach (GameObject go in _objects)
            if (go != null)
                UnityEngine.Object.DestroyImmediate(go);
        _objects.Clear();
    }

    [Test]
    public void SpAtk_equip_suffix_comes_from_handness_and_LineageWarrior_int_not_WeaponType_fist_branch()
    {
        Assert.AreEqual("dual", WeaponTypeParser.GetWeaponAnim(WeaponType.fist));
        Assert.AreEqual("dual", WeaponTypeParser.GetSpAtkWeaponAnim(WeaponType.fist), "GetSpAtkWeaponAnim follows GetWeaponAnim; handness rule lives in GetSpAtkEquipAnimName");
        int objectId = 900788;
        Pawn dualfist = RegisterPawn(objectId++, "MOrc", DualfistItemId);
        Assert.AreEqual("hand", dualfist.Manager.GetEquipAnimName(dualfist.Id));
        Assert.AreEqual("dualfist", dualfist.Manager.GetSpAtkEquipAnimName(dualfist.Id));
        Pawn dual = RegisterPawn(objectId++, "MOrc", DualSwordItemId);
        Assert.AreEqual("dual", dual.Manager.GetSpAtkEquipAnimName(dual.Id));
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
                Pawn pawn = RegisterPawn(objectId++, body, fists);
                // LineageWarrior.int: MOrc/FOrc Wait/Atk*[7] = *_Hand_*; the gear token "dual" is the attack style only.
                Assert.AreEqual("hand", pawn.Manager.GetEquipAnimName(pawn.Id), body + " item " + fists + ": locomotion/normal attack token");
                Assert.AreEqual("dualfist", pawn.Manager.GetSpAtkEquipAnimName(pawn.Id), body + " item " + fists + ": SpAtk token (LineageWarrior.int index 7)");
                foreach (int skillId in skills)
                {
                    MagicSkillUseDto use = Use(pawn.Id, skillId);
                    if (use.Kind != MagicSkillUseKind.Cast)
                        continue;
                    AnimationCombo combo = SkillExecutionPlanResolver.CastComboOf(use);
                    SkillExecutionPlan plan = SkillPlanRealTiming.BuildWith(
                        pawn.Manager, pawn.Entity, use, SkillExecutionPlanResolver.PlayerCastKindOf(use), combo.GetAnimCycle(),
                        () => pawn.Manager.BodyProfileOf(pawn.Id));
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

            Pawn dual = RegisterPawn(objectId++, body, DualSwordItemId);
            Assert.AreEqual("dual", dual.Manager.GetSpAtkEquipAnimName(dual.Id), body + " dual swords keep the dual SpAtk suffix");
        }
    }

    [Test]
    public void Starter_fist_items_handness_3_keep_the_dual_SpAtk_suffix()
    {
        // weapongrp: 244-252 (race "Fighter Fist") are handness 3, weapon_type 0.
        // Retail stance for handness 3 is dual (Lineage2Elbera character-pipeline 7.4), so SpAtk keeps dual.
        int objectId = 900589;
        foreach (string body in new[] { "MOrc", "FOrc", "MFighter" })
        {
            Pawn pawn = RegisterPawn(objectId++, body, StarterFistItemId);
            Assert.AreEqual(3, WeaponGrp(StarterFistItemId).Handness, "starter fist 244 weapongrp handness");
            string normal = pawn.Manager.GetEquipAnimName(pawn.Id);
            Assert.AreEqual(normal, pawn.Manager.GetSpAtkEquipAnimName(pawn.Id),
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
        int objectId = 900689;
        string[] bodies = { "MFighter", "FFighter", "MMagic", "FMagic", "MElf", "FElf", "MDarkElf", "FDarkElf",
            "MOrc", "FOrc", "MShaman", "FShaman", "MDwarf", "FDwarf" };
        foreach (string body in bodies)
        {
            Assert.IsTrue(LineageWarriorAnimAlias.TryGetSlot(body, "WaitAnimName", 7, out string wait7), body + " WaitAnimName[7]");
            string retail = LineageWarriorAnimAlias.CanonicalWeaponToken(wait7.Split('_')[1]);
            Pawn fists = RegisterPawn(objectId++, body, DualfistItemId);
            Assert.AreEqual(retail, fists.Manager.GetEquipAnimName(fists.Id),
                body + " item " + DualfistItemId + ": body token must follow LineageWarrior.int WaitAnimName[7]=" + wait7);
            Assert.AreEqual(retail, ((ILocomotionActor)fists.Entity).LocomotionWeaponToken,
                body + " item " + DualfistItemId + ": locomotion token");
            if (body == "MOrc")
                Assert.AreEqual("hand", retail, "MOrc WaitAnimName[7]");

            Pawn dual = RegisterPawn(objectId++, body, DualSwordItemId);
            Assert.AreEqual("dual", dual.Manager.GetEquipAnimName(dual.Id), body + " dual swords keep the dual stance");
            Pawn starter = RegisterPawn(objectId++, body, StarterFistItemId);
            // 244: weapongrp handness 3 (WT_DUAL, Pawn.uc:30-41); LineageWarrior.int WaitAnimName[3] = wait_Dual_<body>
            // on all 14 bodies, although its weapon_type 0 makes the gear token "hand".
            Assert.AreEqual("dual", starter.Manager.GetEquipAnimName(starter.Id),
                body + " starter fists (handness 3) keep the dual stance");
        }
    }

    sealed class Pawn
    {
        public int Id;
        public PlayerEntity Entity;
        public AnimationManager Manager;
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

    Pawn RegisterPawn(int objectId, string race, int weaponItemId)
    {
        Weapongrp grp = WeaponGrp(weaponItemId);
        WeaponType weaponType = grp.WeaponType;
        string weaponAnim = WeaponTypeParser.GetWeaponAnim(weaponType);
        string path = RaceControllers + race + ".overrideController";
        var body = AssetDatabase.LoadAssetAtPath<RuntimeAnimatorController>(path);
        if (body == null)
            throw new InvalidOperationException("FistSpAtk test: no race body controller at " + path);

        var go = new GameObject("FistSpAtkPawn_" + race);
        _objects.Add(go);
        go.SetActive(false);
        Animator animator = go.AddComponent<Animator>();
        animator.avatar = AvatarBuilder.BuildGenericAvatar(go, "");
        animator.runtimeAnimatorController = body;
        animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
        BaseAnimationController controller = go.AddComponent<BaseAnimationController>();
        PlayerEntity entity = go.AddComponent<PlayerEntity>();
        entity.Identity = new EntityIdentity { Id = objectId };
        PlayerGear gear = go.AddComponent<PlayerGear>();
        var so = new SerializedObject(gear);
        SetEnum(so, "_rightHandType", weaponType);
        SetEnum(so, "_leftHandType", WeaponType.none);
        SerializedProperty anim = so.FindProperty("_weaponAnim");
        if (anim == null)
            throw new InvalidOperationException("FistSpAtk test: PlayerGear has no serialized _weaponAnim");
        anim.stringValue = weaponAnim;
        so.ApplyModifiedPropertiesWithoutUndo();
        // Entity.Initialize binds _gear, but it also needs stats that an EditMode pawn does not have; bind the same field.
        System.Reflection.FieldInfo gearField = typeof(Entity).GetField("_gear",
            System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
        if (gearField == null)
            throw new InvalidOperationException("FistSpAtk test: Entity has no _gear field");
        gearField.SetValue(entity, gear);
        if (entity.Gear != gear)
            throw new InvalidOperationException("FistSpAtk test: PlayerEntity did not bind its PlayerGear");
        go.SetActive(true);
        controller.SetInt(AnimatorUtils.OBJECT_ID, objectId);
        Assert.AreEqual(weaponType, gear.WeaponType, "gear WeaponType after setup");
        Assert.AreEqual(weaponAnim, gear.WeaponAnim, "gear WeaponAnim after setup");
        System.Reflection.FieldInfo rightField = typeof(Gear).GetField("_rightHandWeapon",
            System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
        if (rightField == null)
            throw new InvalidOperationException("FistSpAtk test: Gear has no _rightHandWeapon field");
        rightField.SetValue(gear, new Weapon(weaponItemId, null, grp));
        Assert.AreSame(grp, gear.EquippedRightHandWeapon.Weapongrp, "equipped weapon weapongrp");

        var manager = new AnimationManager();
        manager.RegisterController(objectId, controller, entity);
        return new Pawn { Id = objectId, Entity = entity, Manager = manager };
    }

    static void SetEnum(SerializedObject so, string field, WeaponType value)
    {
        SerializedProperty p = so.FindProperty(field);
        if (p == null)
            throw new InvalidOperationException("FistSpAtk test: PlayerGear has no serialized " + field);
        p.intValue = (int)value;
    }

    static MagicSkillUseDto Use(int objectId, int skillId)
    {
        var use = new MagicSkillUseDto();
        use.InitFromNet(objectId, objectId, skillId, 1, 4000, 4000, 0, 0, 0, 0, 0, 0, 0);
        return use;
    }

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
