using NUnit.Framework;

/// <summary>
/// Skill-flow step 6: what a MagicSkillUse is comes from data, classified once into <see cref="MagicSkillUseDto.Kind"/>.
/// Potions are the skills of Mobius POTION etcitems and herbs (ItemTemplate.isPotion ItemTemplate.java:600-602,
/// Player.java:3383-3389, simultaneous casts Creature.java:1836-1847); the old client id list knew 2 of 16 potion skills,
/// so Greater Healing Potion (2032), Mana Potion (10001), Antidote (2042) ran the full cast path with a cast bar.
/// </summary>
public sealed class MagicSkillUseKindEditModeTests
{
    static MagicSkillUseDto Use(int skillId)
    {
        var dto = new MagicSkillUseDto();
        dto.InitFromNet(268_435_501, 268_435_501, skillId, 1, 500, 500, 0, 0, 0, 0, 0, 0, 0);
        return dto;
    }

    [TestCase(2031)] // Lesser Healing Potion, item 1060
    [TestCase(2032)] // Greater Healing Potion, item 1061
    [TestCase(2037)] // Greater Healing Potion, item 1539
    [TestCase(10001)] // Mana Potion, item 728
    [TestCase(2042)] // Antidote, item 1831
    [TestCase(2278)] // Superior Herb of Life, herb item 8600
    public void Every_Mobius_potion_and_herb_skill_is_a_potion_and_opens_no_cast(int skillId)
    {
        MagicSkillUseDto dto = Use(skillId);
        Assert.AreEqual(MagicSkillUseKind.Potion, dto.Kind, "skillId=" + skillId);
        Assert.IsFalse(MagicSkillPresentation.OpensCast(dto), "a potion holds no cast lease, skillId=" + skillId);
    }

    [TestCase(2039, WeaponChargeShot.Soulshot, ItemGrade.none)]
    [TestCase(2154, WeaponChargeShot.Soulshot, ItemGrade.s)]
    [TestCase(2156, WeaponChargeShot.Spiritshot, ItemGrade.c)]
    [TestCase(2164, WeaponChargeShot.BlessedSpiritshot, ItemGrade.s)]
    public void Shot_skills_are_charges_from_the_catalog(int skillId, WeaponChargeShot shot, ItemGrade grade)
    {
        Assert.AreEqual(MagicSkillUseKind.Charge, Use(skillId).Kind);
        Assert.IsTrue(MagicSkillUseKindCatalog.TryGetCharge(skillId, out WeaponChargeShot s, out ItemGrade gr));
        Assert.AreEqual((shot, grade), (s, gr));
        Assert.AreEqual(skillId == 2039 || skillId == 2154, WeaponChargeSkill.IsSoul(skillId));
    }

    [Test]
    public void Soulshot_skill_for_grade_comes_from_the_catalog()
    {
        Assert.AreEqual(2039, WeaponChargeSkill.SoulshotSkillIdForGrade(ItemGrade.none));
        Assert.AreEqual(2152, WeaponChargeSkill.SoulshotSkillIdForGrade(ItemGrade.b));
    }

    [Test]
    public void Celebration_toggle_and_plain_cast_classify_from_their_data()
    {
        Assert.AreEqual(MagicSkillUseKind.Presentation, Use(5103).Kind, "class change celebration");
        var toggle = new Skillgrp { Id = 312, Level = 1, OperateType = SkillToggleRules.ToggleOperateType };
        Assert.AreEqual(MagicSkillUseKind.Toggle, MagicSkillPresentation.Classify(312, 1, toggle), "Vicious Stance");
        var active = new Skillgrp { Id = 1177, Level = 1, OperateType = 0 };
        Assert.AreEqual(MagicSkillUseKind.Cast, MagicSkillPresentation.Classify(1177, 1, active), "Wind Strike");
        Assert.IsTrue(MagicSkillPresentation.OpensCast(Use(1177)));
    }
}
