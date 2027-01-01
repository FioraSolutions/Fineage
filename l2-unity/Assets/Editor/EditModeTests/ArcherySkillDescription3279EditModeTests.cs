using NUnit.Framework;

/// <summary>
/// #3279: Archery (431) client skill description must say bow (matches backend BOW weapon condition), not retail spear typo.
/// </summary>
public sealed class ArcherySkillDescription3279EditModeTests
{
    [Test]
    public void Skill_431_level_1_description_uses_bow_not_spear()
    {
        var table = new SkillNameTable();
        table.Initialize();

        SkillNameData row = table.GetName(431, 1);
        Assert.IsNotNull(row, "skillname-e must define skill 431 level 1");
        Assert.AreEqual("Archery", row.Name);
        Assert.That(row.Desc, Does.Contain("while using a bow."));
        Assert.That(row.Desc, Does.Not.Contain("spear"));
    }
}