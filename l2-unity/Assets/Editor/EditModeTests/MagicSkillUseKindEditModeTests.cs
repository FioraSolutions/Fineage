using System.Linq;
using System.Reflection.Emit;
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
        Assert.AreEqual(shot, Use(skillId).ChargeShot, "the shot family is resolved with the kind, skillId=" + skillId);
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

    [Test]
    public void Only_Classify_reads_the_charge_and_potion_catalog_by_skillId()
    {
        // Skill-flow step 6: MagicSkillPresentation.Classify is the only place that decides what a MagicSkillUse is.
        // Any other game code that looks the catalog up by skillId (IsPotion / TryGetCharge) is a second classification path.
        string[] readers = CastDataSingleWriterEditModeTests.Refs()
            .Where(r => (r.op == OpCodes.Call || r.op == OpCodes.Callvirt)
                        && r.target is System.Reflection.MethodInfo m
                        && m.DeclaringType == typeof(MagicSkillUseKindCatalog)
                        && (m.Name == nameof(MagicSkillUseKindCatalog.IsPotion) || m.Name == nameof(MagicSkillUseKindCatalog.TryGetCharge)))
            .Select(r => CastDataSingleWriterEditModeTests.OwnerOf(r.method))
            .Distinct()
            .OrderBy(x => x, System.StringComparer.Ordinal)
            .ToArray();

        string[] foreign = readers.Where(w => !w.StartsWith("MagicSkillPresentation.Classify", System.StringComparison.Ordinal)).ToArray();
        Assert.That(foreign, Is.Empty,
            "only MagicSkillPresentation.Classify may read MagicSkillUseKindCatalog by skillId; pass dto.Kind / dto.ChargeShot instead:\n  "
            + string.Join("\n  ", foreign));
        Assert.That(readers.Length, Is.GreaterThanOrEqualTo(1), "the guard must see Classify reading the catalog (else it scans nothing)");
    }
}
