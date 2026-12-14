using System;
using System.IO;
using NUnit.Framework;
using UnityEngine;

/// <summary>
/// Skill-flow step 7 PR B: a missing asset or datum in the skill/animation path throws with the id and the asset path; it is
/// never logged and continued, and no other clip is played in its place. Each test drives the production data.
/// </summary>
public sealed class FailLoudlyEditModeTests
{
    const int ObjectId = 910001;
    const int SweepSkill = 42;       // skillgrp animation M -> AnimationCombo "PicItem": no SpAtk phase to play
    const int VampiricNpcSkill = 4999; // follows skill 1147, which has an empty desc: a catalog-reported missing asset

    GameObject _root;
    PlayerEntity _caster;

    [OneTimeSetUp]
    public void LoadSkillgrp() => EditModeSkillgrp.Bind();

    [SetUp]
    public void NewCaster()
    {
        _root = new GameObject("FailLoudlyCaster");
        _caster = _root.AddComponent<PlayerEntity>();
        _caster.Identity = new EntityIdentity { Id = ObjectId };
    }

    [TearDown]
    public void DestroyCaster()
    {
        UnityEngine.Object.DestroyImmediate(_root);
        AnimChannel.Clear();
        CastLease.Clear();
    }

    static MagicSkillUseDto Use(int skillId)
    {
        var use = new MagicSkillUseDto();
        use.InitFromNet(ObjectId, 0, skillId, 1, 1000, 1000, 0, 0, 0, 0, 0, 0, 0);
        return use;
    }

    [Test]
    public void Override_slot_the_race_has_no_take_for_throws_naming_skill_body_and_path_and_borrows_no_clip()
    {
        SkillAnimationResolver.SetActiveSkill(1177);
        try
        {
            var ex = Assert.Throws<InvalidOperationException>(
                () => SkillAnimationDatabase.GetOverrideClip("NoSuchSlot", "MFighter"));

            StringAssert.Contains("override clip missing skillId=1177", ex.Message);
            StringAssert.Contains("body=MFighter", ex.Message);
            StringAssert.Contains("slot=NoSuchSlot", ex.Message);
            StringAssert.Contains("expected=Resources/", ex.Message);
        }
        finally
        {
            SkillAnimationResolver.SetActiveSkill(0);
        }
    }

    [Test]
    public void Override_clip_of_a_body_with_no_race_row_throws_instead_of_returning_nothing()
    {
        var ex = Assert.Throws<InvalidOperationException>(
            () => SkillAnimationDatabase.GetOverrideClip("CastEnd", "NotARaceBody"));

        StringAssert.Contains("body=NotARaceBody", ex.Message);
        StringAssert.Contains("no race row in RaceClipTable", ex.Message);
    }

    [Test]
    public void Override_clip_without_a_slot_name_throws()
    {
        Assert.Throws<ArgumentException>(() => SkillAnimationDatabase.GetOverrideClip(string.Empty, "MFighter"));
    }

    [Test]
    public void Every_cast_slot_of_every_player_body_has_its_take_so_throwing_breaks_no_player_cast()
    {
        string[] bodies =
        {
            "MFighter", "FFighter", "MMagic", "FMagic", "MElf", "FElf", "MDarkElf", "FDarkElf",
            "MOrc", "FOrc", "MShaman", "FShaman", "MDwarf", "FDwarf",
        };
        string[] slots = { "CastLong", "CastShort", "CastMid", "CastEnd", "MagicShot", "MagicThrow", "MagicNoTarget" };
        foreach (string body in bodies)
        {
            foreach (string slot in slots)
                Assert.IsNotNull(SkillAnimationDatabase.GetOverrideClip(slot, body), "slot=" + slot + " body=" + body);
        }
    }

    [Test]
    public void Physical_skill_whose_combo_has_no_SpAtk_phase_throws_with_the_skill_and_its_tag()
    {
        var ex = Assert.Throws<InvalidOperationException>(
            () => PhysicalSkillPresentation.Play(_caster, Use(SweepSkill), null));

        StringAssert.Contains("physical skill cannot be presented skillId=" + SweepSkill, ex.Message);
        StringAssert.Contains("animTag=M", ex.Message);
        StringAssert.Contains("AnimationCombo_Interlude.txt", ex.Message);
    }

    [Test]
    public void Skill_visual_with_an_asset_the_catalog_reports_missing_throws_with_the_skill_and_the_asset()
    {
        SkillVisualResolution resolution = SkillVisualRuntime.Catalog().Resolve(VampiricNpcSkill, 1, key => true);
        Assert.AreEqual(SkillVisualStatus.Missing, resolution.Status, "precondition: the committed report lists this skill");

        var ex = Assert.Throws<InvalidOperationException>(
            () => SkillVisualPlayback.Play(_caster, resolution, null, 0));

        StringAssert.Contains("[SkillVisual] skill=" + VampiricNpcSkill, ex.Message);
        StringAssert.Contains("followed skill=1147 empty desc", ex.Message);
    }

    [Test]
    public void Skill_visual_prefab_that_cannot_load_throws_with_skill_key_and_path()
    {
        var ex = Assert.Throws<InvalidOperationException>(
            () => SkillVisualRuntime.LoadPrefab("no_such_effect_key", 1177, 1));

        StringAssert.Contains("skill=1177 level=1 missing asset=no_such_effect_key", ex.Message);
        StringAssert.Contains("effect-prefabs.txt", ex.Message);
    }

    [Test]
    public void Level_up_celebration_without_an_entity_throws()
    {
        var ex = Assert.Throws<ArgumentNullException>(
            () => LevelUpCelebrationPresentation.TryPlay(null, InterludePresentationKind.LevelUpCelebration, "test"));

        StringAssert.Contains("[LevelUpCelebration] no entity trigger=test", ex.Message);
    }

    [Test]
    public void Melee_soulshot_consume_without_an_attacker_throws()
    {
        Assert.Throws<ArgumentNullException>(() => WeaponChargePresentation.PlayMeleeSoulshotConsume(null));
    }

    [Test]
    public void Orb_launch_at_release_without_a_caster_throws_with_the_skill()
    {
        var ex = Assert.Throws<ArgumentNullException>(() => MagicSkillOrbLaunch.ForceAtRelease(null, 1177));

        StringAssert.Contains("skill=1177", ex.Message);
    }

    [Serializable]
    sealed class SoundEntry
    {
        public int skillId;
        public int level;
        public string cast;
        public string shot;
    }

    [Serializable]
    sealed class SoundRoot
    {
        public SoundEntry[] entries;
    }

    /// <summary>
    /// The data the weapon-charge throws rely on: every soulshot / spiritshot / blessed spiritshot skill of the use-kind catalog
    /// has a level-1 skillsoundgrp row with both a cast and a shot token (Resources/Data/SkillSoundGrp.json).
    /// </summary>
    [Test]
    public void Every_charge_skill_has_a_skillsoundgrp_row_with_cast_and_shot_tokens()
    {
        string path = Path.Combine(Application.dataPath, "Resources", "Data", "SkillSoundGrp.json");
        SoundRoot root = JsonUtility.FromJson<SoundRoot>(File.ReadAllText(path));
        int checkedSkills = 0;
        foreach (WeaponChargeShot shot in Enum.GetValues(typeof(WeaponChargeShot)))
        {
            foreach (ItemGrade grade in new[] { ItemGrade.none, ItemGrade.d, ItemGrade.c, ItemGrade.b, ItemGrade.a, ItemGrade.s })
            {
                int skillId = MagicSkillUseKindCatalog.ChargeSkillId(shot, grade);
                SoundEntry row = Array.Find(root.entries, e => e.skillId == skillId && e.level == 1);
                Assert.IsNotNull(row, "skillsoundgrp row for charge skill " + skillId + " (" + shot + "/" + grade + ")");
                Assert.IsFalse(string.IsNullOrEmpty(row.cast), "cast token of charge skill " + skillId);
                Assert.IsFalse(string.IsNullOrEmpty(row.shot), "shot token of charge skill " + skillId);
                checkedSkills++;
            }
        }

        Assert.AreEqual(18, checkedSkills, "3 shot families x 6 grades");
    }
}
