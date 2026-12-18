using NUnit.Framework;

/// <summary>
/// Locomotion/attack slot lookup against the real AnimTween.txt: atk01 resolves like every other slot,
/// an unarmed lookup never picks a weapon-stance row, and a mesh that has no unarmed stance at all is
/// told apart from a missing slot (one error per mesh instead of one per slot).
/// </summary>
public sealed class AnimTweenLocomotionEditModeTests
{
    static AnimTweenTable Table()
    {
        var table = new AnimTweenTable();
        table.Initialize();
        return table;
    }

    [TestCase("Fox_anim", "atk01", null, "atk01")]
    [TestCase("gremlin_anim", "atk01", null, "atk01")]
    [TestCase("Fox_anim", "Wait", null, "Wait")]
    [TestCase("Fox_anim", "atkwait", null, "atkwait")]
    [TestCase("a_guard_MHuman_anim", "atk01", "bow", "atk01_bow")]
    [TestCase("a_guard_MHuman_anim", "atkwait", "bow", "atkwait_bow")]
    [TestCase("a_fighterguild_master_MHuman_anim", "wait", "1HS", "wait_1HS")]
    public void SlotResolvesToTheOriginalSequence(string meshAnim, string slot, string weapon, string expected)
    {
        Assert.IsTrue(Table().TryResolveLocomotionSequence(meshAnim, slot, weapon, out string seq),
            meshAnim + " " + slot + " " + weapon);
        Assert.AreEqual(expected.ToLowerInvariant(), seq.ToLowerInvariant());
    }

    [TestCase("atk01", "atk01")]
    [TestCase("Atk01_1HS", "atk01")]
    [TestCase("atkwait_bow", "atkwait")]
    [TestCase("wait_1HS", "wait")]
    [TestCase("death", null)]
    public void SlotOfNamesTheSlot(string sequence, string expected)
    {
        Assert.AreEqual(expected, AnimTweenTable.SlotOf(sequence));
    }

    [Test]
    public void FamilyOfStaysTheTweenFamilyAndDoesNotKnowAtk01()
    {
        Assert.IsNull(AnimTweenTable.FamilyOf("atk01"));
    }

    [Test]
    public void UnarmedNeverPicksAWeaponStanceRow()
    {
        AnimTweenTable table = Table();
        // The guild master has only 1HS/bow/Pole stances in the original table.
        Assert.IsFalse(table.TryResolveLocomotionSequence("a_fighterguild_master_MHuman_anim", "atk01", null, out _));
        Assert.IsFalse(table.TryResolveLocomotionSequence("a_fighterguild_master_MHuman_anim", "wait", null, out _));
        Assert.IsFalse(table.HasLocomotionForWeapon("a_fighterguild_master_MHuman_anim", null));
        Assert.IsTrue(table.HasLocomotionForWeapon("a_fighterguild_master_MHuman_anim", "1HS"));
        CollectionAssert.AreEqual(new[] { "1hs", "bow", "pole" },
            table.LocomotionWeaponSuffixes("a_fighterguild_master_MHuman_anim"));
        Assert.IsTrue(table.HasLocomotionForWeapon("Fox_anim", null));
    }

    [TestCase("e_trader_MOrc_anim")]
    [TestCase("e_Teleporter_FOrc_anim")]
    [TestCase("e_Common_people_MOrc_anim")]
    public void UnarmedFallsBackToHandStanceWhenPlainRowIsAbsent(string meshAnim)
    {
        AnimTweenTable table = Table();
        Assert.IsTrue(table.TryResolveLocomotionSequence(meshAnim, "wait", null, out string seq), meshAnim);
        Assert.AreEqual("wait_hand", seq.ToLowerInvariant());
    }
}
