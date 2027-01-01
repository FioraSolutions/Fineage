using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Reflection.Emit;
using System.Text.RegularExpressions;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

/// <summary>
/// Skill-flow step 6: what a MagicSkillUse is comes from data, classified once by MagicSkillPresentation.Classify into
/// <see cref="MagicSkillUseDto.Kind"/> / <see cref="MagicSkillUseDto.ChargeShot"/> / <see cref="MagicSkillUseDto.PresentationKind"/>.
/// The expected ids below are NOT read from the generated catalog under test: potions come from Fineage-Backend
/// data/item-skills.json (etcType POTION) and data/herbs.json at dec35a00 (imported from L2J Mobius CT0 Interlude
/// e4b90cdf; ItemTemplate.isPotion ItemTemplate.java:600-602, herbs Player.java:3383-3389, simultaneous casts
/// Creature.java:1836-1847), shots from the pinned Mobius e4b90cdf dist/game/data/stats/skills names, celebrations from
/// the class-change triggers (5103 05100-05199.xml:27, 2527 Mobius ClassMasterInstance.changeClass).
/// </summary>
public sealed class MagicSkillUseKindEditModeTests
{
    static readonly AudioClip StubClip = AudioClip.Create("magic-skill-use-kind-stub", 4410, 1, 44100, false);
    static readonly Regex AttachFailure =
        new Regex("\\[WeaponCharge\\] cannot attach", RegexOptions.Compiled);

    Func<string, AudioClip> _prevLoad;

    [OneTimeSetUp]
    public void BindSkillgrp() => EditModeSkillgrp.Bind();

    [SetUp]
    public void BindWeaponChargeAudioStub()
    {
        _prevLoad = InterludeSfxBridge.LoadClip;
        InterludeSfxBridge.LoadClip = _ => StubClip;
    }

    [TearDown]
    public void RestoreWeaponChargeAudioStub() => InterludeSfxBridge.LoadClip = _prevLoad;

    static void ArmPlayerChargeTestIdentity(PlayerEntity pawn, int objectId = 268_435_501) =>
        pawn.Identity = new EntityIdentity { Id = objectId };

    static void ExpectChargeAttachFailureOnce() =>
        LogAssert.Expect(LogType.Error, AttachFailure);

    static MagicSkillUseDto Use(int skillId, int level = 1)
    {
        var dto = new MagicSkillUseDto();
        dto.InitFromNet(268_435_501, 268_435_501, skillId, level, 500, 500, 0, 0, 0, 0, 0, 0, 0);
        return dto;
    }

    [TestCase(2011)] // item 734 Haste Potion
    [TestCase(2012)] // item 735 Alacrity Potion
    [TestCase(2031)] // item 1060 Lesser Healing Potion
    [TestCase(2032)] // item 1061 Greater Healing Potion
    [TestCase(2034)] // item 1374 Greater Haste Potion
    [TestCase(2035)] // item 1375 Greater Swift Attack Potion
    [TestCase(2037)] // item 1539 Greater Healing Potion
    [TestCase(2038)] // item 1540 Quick Healing Potion
    [TestCase(2042)] // item 1831 Antidote
    [TestCase(2043)] // item 1832 Greater Antidote
    [TestCase(2044)] // item 1833 Bandage
    [TestCase(2045)] // item 1834 Emergency Dressing
    [TestCase(2060)] // item 3889 Potion of Recovery
    [TestCase(2076)] // item 4679 Bless of Eva
    [TestCase(2169)] // item 6035 Magic Haste Potion
    [TestCase(2278)] // herb item 8600
    [TestCase(2279)] // herb item 8603
    [TestCase(2280)] // herb item 8606
    [TestCase(2281)] // herb item 8607
    [TestCase(2282)] // herb item 8608
    [TestCase(2283)] // herb item 8609
    [TestCase(2284)] // herb item 8610
    [TestCase(2285)] // herb item 8611
    [TestCase(10001)] // item 728 Mana Potion
    public void Every_Mobius_potion_and_herb_skill_is_a_potion_and_opens_no_cast(int skillId)
    {
        MagicSkillUseDto dto = Use(skillId);
        Assert.AreEqual(MagicSkillUseKind.Potion, dto.Kind, "skillId=" + skillId);
        Assert.IsFalse(MagicSkillPresentation.OpensCast(dto), "a potion holds no cast lease, skillId=" + skillId);
    }

    [TestCase(2039, WeaponChargeShot.Soulshot, ShotUser.Player)] // 02000-02099.xml:414
    [TestCase(2150, WeaponChargeShot.Soulshot, ShotUser.Player)] // 02100-02199.xml:692
    [TestCase(2151, WeaponChargeShot.Soulshot, ShotUser.Player)] // 02100-02199.xml:698
    [TestCase(2152, WeaponChargeShot.Soulshot, ShotUser.Player)] // 02100-02199.xml:704
    [TestCase(2153, WeaponChargeShot.Soulshot, ShotUser.Player)] // 02100-02199.xml:710
    [TestCase(2154, WeaponChargeShot.Soulshot, ShotUser.Player)] // 02100-02199.xml:716
    [TestCase(2047, WeaponChargeShot.Spiritshot, ShotUser.Player)] // 02000-02099.xml:518
    [TestCase(2155, WeaponChargeShot.Spiritshot, ShotUser.Player)] // 02100-02199.xml:722
    [TestCase(2156, WeaponChargeShot.Spiritshot, ShotUser.Player)] // 02100-02199.xml:728
    [TestCase(2157, WeaponChargeShot.Spiritshot, ShotUser.Player)] // 02100-02199.xml:734
    [TestCase(2158, WeaponChargeShot.Spiritshot, ShotUser.Player)] // 02100-02199.xml:740
    [TestCase(2159, WeaponChargeShot.Spiritshot, ShotUser.Player)] // 02100-02199.xml:746
    [TestCase(2061, WeaponChargeShot.BlessedSpiritshot, ShotUser.Player)] // 02000-02099.xml:752
    [TestCase(2160, WeaponChargeShot.BlessedSpiritshot, ShotUser.Player)] // 02100-02199.xml:752
    [TestCase(2161, WeaponChargeShot.BlessedSpiritshot, ShotUser.Player)] // 02100-02199.xml:758
    [TestCase(2162, WeaponChargeShot.BlessedSpiritshot, ShotUser.Player)] // 02100-02199.xml:764
    [TestCase(2163, WeaponChargeShot.BlessedSpiritshot, ShotUser.Player)] // 02100-02199.xml:770
    [TestCase(2164, WeaponChargeShot.BlessedSpiritshot, ShotUser.Player)] // 02100-02199.xml:776
    [TestCase(2033, WeaponChargeShot.Soulshot, ShotUser.Beast)] // interlude-skill-ids.tsv Item - Beast Soul Shot
    [TestCase(2008, WeaponChargeShot.Spiritshot, ShotUser.Beast)] // Item - Beast Spirit Shot
    [TestCase(2009, WeaponChargeShot.BlessedSpiritshot, ShotUser.Beast)] // Item - Beast Blessed Spirit Shot
    public void Every_Mobius_shot_skill_is_a_charge_of_its_family_and_opens_no_cast(
        int skillId,
        WeaponChargeShot shot,
        ShotUser user)
    {
        MagicSkillUseDto dto = Use(skillId);
        Assert.AreEqual(MagicSkillUseKind.Charge, dto.Kind, "skillId=" + skillId);
        Assert.AreEqual(shot, dto.ChargeShot, "the shot family is resolved with the kind, skillId=" + skillId);
        Assert.AreEqual(user, dto.ChargeUser, "charge user skillId=" + skillId);
        Assert.IsFalse(MagicSkillPresentation.OpensCast(dto), "a charge holds no cast lease, skillId=" + skillId);
    }

    [TestCase(ItemGrade.none, 2039)] // 02000-02099.xml:414
    [TestCase(ItemGrade.d, 2150)] // 02100-02199.xml:692
    [TestCase(ItemGrade.c, 2151)] // 02100-02199.xml:698
    [TestCase(ItemGrade.b, 2152)] // 02100-02199.xml:704
    [TestCase(ItemGrade.a, 2153)] // 02100-02199.xml:710
    [TestCase(ItemGrade.s, 2154)] // 02100-02199.xml:716
    public void Soulshot_skill_for_every_weapon_grade(ItemGrade grade, int skillId)
    {
        Assert.AreEqual(skillId, WeaponChargeSkill.SoulshotSkillIdForGrade(grade));
    }

    [TestCase(5103)] // class change / clan, Fineage-Backend ZoneWorld.ClassChangeAnimationSkillId
    [TestCase(2527)] // Mobius ClassMasterInstance.changeClass MagicSkillUse 2527
    public void Celebrations_are_presentations_resolved_once_and_open_no_cast(int skillId)
    {
        MagicSkillUseDto dto = Use(skillId);
        Assert.AreEqual(MagicSkillUseKind.Presentation, dto.Kind);
        Assert.AreEqual(InterludePresentationKind.LevelUpCelebration, dto.PresentationKind);
        Assert.IsFalse(MagicSkillPresentation.OpensCast(dto));
    }

    [Test]
    public void A_skillgrp_toggle_is_a_toggle_and_opens_no_cast()
    {
        Skillgrp row = TablePacketServices.SkillGrps.GetSkill(312, 1);
        Assert.IsNotNull(row, "precondition: skillgrp row Vicious Stance 312/1");
        Assert.AreEqual(SkillToggleRules.ToggleOperateType, row.OperateType, "precondition: Vicious Stance is operate_type 3");
        MagicSkillUseDto dto = Use(312);
        Assert.AreEqual(MagicSkillUseKind.Toggle, dto.Kind);
        Assert.IsFalse(MagicSkillPresentation.OpensCast(dto));
    }

    [Test]
    public void A_plain_skill_is_a_cast_and_opens_one()
    {
        MagicSkillUseDto dto = Use(1177);
        Assert.AreEqual(MagicSkillUseKind.Cast, dto.Kind, "Wind Strike");
        Assert.IsTrue(MagicSkillPresentation.OpensCast(dto));
        Assert.Throws<InvalidOperationException>(() => { WeaponChargeShot _ = dto.ChargeShot; }, "a cast has no shot family");
        Assert.Throws<InvalidOperationException>(() => { InterludePresentationKind _ = dto.PresentationKind; }, "a cast has no presentation");
    }

    // 2244-2247 (Herb of Life / Mana / Power / Magic, Mobius 02200-02299.xml:1945/1963/1981/2007) were in the old client
    // potion list. They are skill templates without an active herb-item association in the chosen dataset (no item in the
    // backend's Mobius-derived item-skills.json / herbs.json references them), so they are not potions.
    [TestCase(2244)]
    [TestCase(2245)]
    [TestCase(2246)]
    [TestCase(2247)]
    public void Old_herb_templates_without_an_item_are_not_potions(int skillId)
    {
        var row = new Skillgrp { Id = skillId, Level = 1, OperateType = 0 };
        Assert.AreNotEqual(
            MagicSkillUseKind.Potion,
            MagicSkillPresentation.Classify(skillId, 1, row, out _, out _, out _),
            "skillId=" + skillId);
    }

    [Test]
    public void A_skill_outside_the_catalogs_without_a_skillgrp_row_throws_naming_it()
    {
        var classify = Assert.Throws<InvalidOperationException>(() => MagicSkillPresentation.Classify(999991, 3, null, out _, out _, out _));
        StringAssert.Contains("skillId=999991 level=3", classify.Message);
        StringAssert.Contains("Skillgrp_Interlude.txt", classify.Message);
        var packet = Assert.Throws<InvalidOperationException>(() => Use(999991, 3));
        StringAssert.Contains("skillId=999991 level=3", packet.Message);
    }

    [Test]
    public void An_uninitialised_dto_has_no_kind()
    {
        var dto = new MagicSkillUseDto();
        Assert.Throws<InvalidOperationException>(() => { MagicSkillUseKind _ = dto.Kind; });
        Assert.Throws<InvalidOperationException>(() => MagicSkillPresentation.OpensCast(dto));
    }

    // --- one charge-state apply, every consumer -------------------------------------------------------------------------

    [TestCase(2039, true, false)] // Soulshot: No Grade
    [TestCase(2153, true, false)] // Soulshot: A-Grade
    [TestCase(2047, false, true)] // Spiritshot: No Grade
    [TestCase(2158, false, true)] // Spiritshot: A-Grade
    [TestCase(2061, false, true)] // Blessed Spiritshot: No Grade
    [TestCase(2164, false, true)] // Blessed Spiritshot: S-Grade
    public void Entity_action_charge_sets_the_flags_and_effect_of_its_family(int skillId, bool soul, bool spirit)
    {
        var go = new GameObject("ChargePawn");
        try
        {
            PlayerEntity pawn = go.AddComponent<PlayerEntity>();
            ArmPlayerChargeTestIdentity(pawn);
            pawn.IsSoulshotCharged = !soul;
            pawn.IsSpiritshotCharged = !spirit;
            MagicSkillUseDto dto = Use(skillId);
            ExpectChargeAttachFailureOnce();
            Assert.IsTrue(EntityActionSkill.TryApplyWeaponCharge(pawn, dto));
            Assert.AreEqual(soul, pawn.IsSoulshotCharged, "IsSoulshotCharged skillId=" + skillId);
            Assert.AreEqual(spirit, pawn.IsSpiritshotCharged, "IsSpiritshotCharged skillId=" + skillId);

            int effect = WeaponChargeApply.Apply(pawn, dto);
            int expected = WeaponChargeSkill.EffectId(ShotUser.Player, dto.ChargeShot, skillId);
            Assert.AreEqual(expected, effect, "weapon effect family skillId=" + skillId);
        }
        finally
        {
            UnityEngine.Object.DestroyImmediate(go);
        }
    }

    [TestCase(2039, true, false)] // Soulshot: No Grade
    [TestCase(2154, true, false)] // Soulshot: S-Grade
    [TestCase(2047, false, true)] // Spiritshot: No Grade
    [TestCase(2156, false, true)] // Spiritshot: C-Grade
    [TestCase(2061, false, true)] // Blessed Spiritshot: No Grade
    [TestCase(2162, false, true)] // Blessed Spiritshot: B-Grade
    public void Local_physical_skills_intention_charge_sets_the_flags_of_its_family(int skillId, bool soul, bool spirit)
    {
        var go = new GameObject("LocalChargePawn");
        try
        {
            PlayerEntity hero = go.AddComponent<PlayerEntity>();
            ArmPlayerChargeTestIdentity(hero);
            PlayerStateMachine machine = go.AddComponent<PlayerStateMachine>();
            machine.Player = hero;
            hero.IsSoulshotCharged = !soul;
            hero.IsSpiritshotCharged = !spirit;

            ExpectChargeAttachFailureOnce();
            new NewPhysicalSkillsIntention(machine).Enter(Use(skillId));

            Assert.AreEqual(soul, hero.IsSoulshotCharged, "IsSoulshotCharged skillId=" + skillId);
            Assert.AreEqual(spirit, hero.IsSpiritshotCharged, "IsSpiritshotCharged skillId=" + skillId);
        }
        finally
        {
            UnityEngine.Object.DestroyImmediate(go);
        }
    }

    [Test]
    public void Charge_sounds_reject_an_undefined_shot_family()
    {
        var go = new GameObject("ChargeSfxPawn");
        try
        {
            PlayerEntity pawn = go.AddComponent<PlayerEntity>();
            pawn.Identity = new EntityIdentity { Id = 42 };
            // Round 2: the charge sounds take the resolved shot family, and an undefined one throws before any sound lookup.
            Assert.Throws<InvalidOperationException>(() =>
                SkillCastSound.PlayWeaponChargeActivation(pawn, ShotUser.Player, (WeaponChargeShot)99, 2039, 1, Vector3.zero));
            Assert.Throws<InvalidOperationException>(() =>
                SkillCastSound.PlayWeaponChargeImpact(pawn, ShotUser.Player, (WeaponChargeShot)99, 2039, 1, Vector3.zero));
            LogAssert.Expect(LogType.Error, new System.Text.RegularExpressions.Regex(
                "\\[WeaponCharge\\] charge impact undefined shot family="));
            Assert.DoesNotThrow(() =>
                WeaponChargeSkillPlayback.PlayChargeImpactSound(
                    pawn, (WeaponChargeShot)99, 2039, Vector3.zero, WeaponChargeAudioPhase.MeleeImpactConsume));
        }
        finally
        {
            UnityEngine.Object.DestroyImmediate(go);
        }
    }

    [Test]
    public void Undefined_shot_family_has_no_effect()
    {
        Assert.Throws<InvalidOperationException>(() => WeaponChargeSkill.EffectId(ShotUser.Player, (WeaponChargeShot)99, 2039));
        var go = new GameObject("NotCharge");
        try
        {
            PlayerEntity pawn = go.AddComponent<PlayerEntity>();
            Assert.Throws<InvalidOperationException>(() => WeaponChargeApply.Apply(pawn, Use(1177)), "a cast is not a charge");
        }
        finally
        {
            UnityEngine.Object.DestroyImmediate(go);
        }
    }

    // --- catalog validation (the one parser the loader uses) ------------------------------------------------------------

    static readonly (int id, string shot, string grade, string user)[] Shots =
    {
        (2033, "Soulshot", "none", "Beast"),
        (2008, "Spiritshot", "none", "Beast"),
        (2009, "BlessedSpiritshot", "none", "Beast"),
        (2039, "Soulshot", "none", "Player"),
        (2150, "Soulshot", "d", "Player"),
        (2151, "Soulshot", "c", "Player"),
        (2152, "Soulshot", "b", "Player"),
        (2153, "Soulshot", "a", "Player"),
        (2154, "Soulshot", "s", "Player"),
        (2047, "Spiritshot", "none", "Player"),
        (2155, "Spiritshot", "d", "Player"),
        (2156, "Spiritshot", "c", "Player"),
        (2157, "Spiritshot", "b", "Player"),
        (2158, "Spiritshot", "a", "Player"),
        (2159, "Spiritshot", "s", "Player"),
        (2061, "BlessedSpiritshot", "none", "Player"),
        (2160, "BlessedSpiritshot", "d", "Player"),
        (2161, "BlessedSpiritshot", "c", "Player"),
        (2162, "BlessedSpiritshot", "b", "Player"),
        (2163, "BlessedSpiritshot", "a", "Player"),
        (2164, "BlessedSpiritshot", "s", "Player"),
    };

    static string Doc(IEnumerable<string> potionRows, IEnumerable<(int id, string shot, string grade, string user)> chargeRows) =>
        "{\"potion\":[" + string.Join(",", potionRows) + "],\"charge\":[" +
        string.Join(",", chargeRows.Select(c =>
            "{\"skillId\":" + c.id + ",\"shot\":\"" + c.shot + "\",\"grade\":\"" + c.grade + "\",\"user\":\"" + c.user + "\"}")) + "]}";

    static string Potion(int id) => "{\"skillId\":" + id + "}";

    [Test]
    public void A_complete_catalog_parses()
    {
        MagicSkillUseKindCatalog.Table table = MagicSkillUseKindCatalog.Parse(Doc(new[] { Potion(2031) }, Shots), "ok.json");
        Assert.AreEqual(1, table.PotionCount);
        Assert.AreEqual(21, table.ChargeCount);
    }

    static IEnumerable<TestCaseData> BrokenCatalogs()
    {
        yield return new TestCaseData(Doc(new[] { Potion(2031), Potion(2031) }, Shots), "2031").SetName("duplicate potion id");
        yield return new TestCaseData(Doc(new[] { Potion(0) }, Shots), "skillId=0").SetName("non-positive potion id");
        yield return new TestCaseData(Doc(new[] { Potion(2039) }, Shots), "2039").SetName("potion and charge overlap");
        yield return new TestCaseData(Doc(new[] { Potion(2031) }, Shots.Skip(1)), "Soulshot").SetName("incomplete shot x grade set");
        yield return new TestCaseData(Doc(new[] { Potion(2031) }, Shots.Concat(new[] { (2039, "Soulshot", "none", "Player") })), "2039").SetName("duplicate charge id");
        yield return new TestCaseData(Doc(new[] { Potion(2031) }, Shots.Concat(new[] { (7001, "Soulshot", "none", "Player") })), "7001").SetName("duplicate shot and grade");
        yield return new TestCaseData(Doc(new[] { Potion(2031) }, Shots.Select(c => c.id == 2150 ? (c.id, "Fireshot", c.grade, c.user) : c)), "2150").SetName("unknown shot");
        yield return new TestCaseData(Doc(new[] { Potion(2031) }, Shots.Select(c => c.id == 2150 ? (c.id, c.shot, "7", c.user) : c)), "2150").SetName("undefined grade value");
        // Round 2: Enum.TryParse accepted numeric strings ("0" -> Soulshot / none); only the exact enum name is valid.
        yield return new TestCaseData(Doc(new[] { Potion(2031) }, Shots.Select(c => c.id == 2150 ? (c.id, "0", c.grade, c.user) : c)), "2150").SetName("numeric shot string");
        yield return new TestCaseData(Doc(new[] { Potion(2031) }, Shots.Select(c => c.id == 2150 ? (c.id, c.shot, "0", c.user) : c)), "2150").SetName("numeric grade string");
        yield return new TestCaseData(Doc(new[] { Potion(2031) }, Shots.Select(c => c.id == 2150 ? (-5, c.shot, c.grade, c.user) : c)), "skillId=-5").SetName("non-positive charge id");
        yield return new TestCaseData("{\"potion\":[],\"charge\":[]}", "no potion or charge rows").SetName("empty catalog");
        yield return new TestCaseData("{not json", "cannot be parsed").SetName("unparsable catalog");
    }

    [TestCase("1")] // Enum.TryParse read "1" as LevelUpCelebration
    [TestCase("levelupcelebration")] // the name must match exactly
    public void A_presentation_catalog_with_a_numeric_or_inexact_presentation_throws_naming_the_file_and_the_row(string presentation)
    {
        string json = "{\"magicSkillUse\":[{\"skillId\":5103,\"presentation\":\"" + presentation + "\"}],\"socialAction\":[]}";
        var ex = Assert.Throws<InvalidOperationException>(() => InterludePacketPresentationCatalog.Parse(
            json, "broken-presentations.json", new Dictionary<int, InterludePresentationKind>(), new Dictionary<int, InterludePresentationKind>()));
        StringAssert.Contains("broken-presentations.json", ex.Message);
        StringAssert.Contains("MagicSkillUse skillId=5103", ex.Message);
    }

    [Test]
    public void The_shipped_presentation_catalog_parses_with_exact_names()
    {
        string path = System.IO.Path.Combine(Application.streamingAssetsPath, InterludePacketPresentationCatalog.RelativePath);
        var magic = new Dictionary<int, InterludePresentationKind>();
        InterludePacketPresentationCatalog.Parse(System.IO.File.ReadAllText(path), path, magic, new Dictionary<int, InterludePresentationKind>());
        Assert.AreEqual(InterludePresentationKind.LevelUpCelebration, magic[5103]);
        Assert.AreEqual(InterludePresentationKind.LevelUpCelebration, magic[2527]);
    }

    [TestCaseSource(nameof(BrokenCatalogs))]
    public void A_broken_catalog_throws_naming_the_file_and_the_id(string json, string expected)
    {
        var ex = Assert.Throws<InvalidOperationException>(() => MagicSkillUseKindCatalog.Parse(json, "broken-catalog.json"));
        StringAssert.Contains("broken-catalog.json", ex.Message);
        StringAssert.Contains(expected, ex.Message);
    }

    // --- one decision: IL guards over every game assembly -----------------------------------------------------------------

    static string[] CallersOf(Func<MethodInfo, bool> target) =>
        CastDataSingleWriterEditModeTests.Refs()
            .Where(r => (r.op == OpCodes.Call || r.op == OpCodes.Callvirt || r.op == OpCodes.Ldftn || r.op == OpCodes.Ldvirtftn)
                        && r.target is MethodInfo m
                        && target(m))
            .Select(r => CastDataSingleWriterEditModeTests.OwnerOf(r.method))
            .Distinct()
            .OrderBy(x => x, StringComparer.Ordinal)
            .ToArray();

    [Test]
    public void Classify_has_one_game_caller_MagicSkillUseDto_InitFromNet()
    {
        string[] callers = CallersOf(m => m.DeclaringType == typeof(MagicSkillPresentation) && m.Name == nameof(MagicSkillPresentation.Classify));
        CollectionAssert.AreEqual(new[] { "MagicSkillUseDto.InitFromNet" }, callers,
            "MagicSkillPresentation.Classify decides once, in MagicSkillUseDto.InitFromNet; read dto.Kind / ChargeShot / PresentationKind instead:\n  "
            + string.Join("\n  ", callers));
    }

    [Test]
    public void Only_Classify_reads_the_kind_catalogs_by_skillId()
    {
        string[] kindReaders = CallersOf(m => m.DeclaringType == typeof(MagicSkillUseKindCatalog)
                                              && (m.Name == nameof(MagicSkillUseKindCatalog.IsPotion) || m.Name == nameof(MagicSkillUseKindCatalog.TryGetCharge)));
        string[] presentationReaders = CallersOf(m => m.DeclaringType == typeof(InterludePacketPresentationCatalog)
                                                      && m.Name == nameof(InterludePacketPresentationCatalog.TryResolveMagicSkillUse));
        CollectionAssert.AreEqual(new[] { "MagicSkillPresentation.Classify" }, kindReaders,
            "only MagicSkillPresentation.Classify may read MagicSkillUseKindCatalog by skillId:\n  " + string.Join("\n  ", kindReaders));
        CollectionAssert.AreEqual(new[] { "MagicSkillPresentation.Classify" }, presentationReaders,
            "only MagicSkillPresentation.Classify may resolve a MagicSkillUse presentation by skillId:\n  " + string.Join("\n  ", presentationReaders));
    }
}
