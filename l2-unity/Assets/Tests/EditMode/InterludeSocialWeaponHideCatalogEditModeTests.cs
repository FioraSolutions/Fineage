using NUnit.Framework;

public sealed class InterludeSocialWeaponHideCatalogEditModeTests
{
    [TestCase(2, true, false)]
    [TestCase(3, false, false)]
    [TestCase(4, false, false)]
    [TestCase(11, true, true)]
    [TestCase(12, true, true)]
    [TestCase(14, false, false)]
    [TestCase(15, false, false)]
    public void Player_hide_flags_match_LineageWarrior_int(int wireId, bool hideRight, bool hideLeft)
    {
        Assert.IsTrue(
            InterludeSocialWeaponHideCatalog.TryGetPlayerHideFlags(wireId, out bool right, out bool left)
            == (hideRight || hideLeft));
        Assert.AreEqual(hideRight, right);
        Assert.AreEqual(hideLeft, left);
    }
}