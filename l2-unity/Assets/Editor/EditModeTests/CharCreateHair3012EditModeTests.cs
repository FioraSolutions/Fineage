using NUnit.Framework;
public sealed class CharCreateHair3012EditModeTests
{
    [Test] public void Style_counts_from_hairgrp() {
        Assert.AreEqual(5, HairGrpCatalog.CharCreateStyleCount(CharacterRaceAnimation.MFighter));
        Assert.AreEqual(7, HairGrpCatalog.CharCreateStyleCount(CharacterRaceAnimation.FFighter));
    }
    [Test] public void Rebuild_MFighter_succeeds() {
        Assert.DoesNotThrow(() => L2CharCreateHairPrefabBuilder.RebuildRace(CharacterRaceAnimation.MFighter));
    }
}
