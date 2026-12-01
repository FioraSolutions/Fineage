using System;
using NUnit.Framework;

/// <summary>
/// [agent 1] A player's voice bank is the race of its anim mesh set and nothing else. Every body maps to the ChrSound
/// bank of the same race and sex (never the other sex): a male human mage once spoke with FDElf.
/// </summary>
public sealed class CharacterRaceSoundMappingEditModeTests
{
    [TestCase(CharacterRaceAnimation.FElf, CharacterRaceSound.FElf)]
    [TestCase(CharacterRaceAnimation.MElf, CharacterRaceSound.MElf)]
    [TestCase(CharacterRaceAnimation.MDarkElf, CharacterRaceSound.MDElf)]
    [TestCase(CharacterRaceAnimation.FDarkElf, CharacterRaceSound.FDElf)]
    [TestCase(CharacterRaceAnimation.FDwarf, CharacterRaceSound.FDwarf)]
    [TestCase(CharacterRaceAnimation.MDwarf, CharacterRaceSound.MDwarf)]
    [TestCase(CharacterRaceAnimation.MShaman, CharacterRaceSound.MOMagician)]
    [TestCase(CharacterRaceAnimation.FShaman, CharacterRaceSound.FOMagician)]
    [TestCase(CharacterRaceAnimation.MOrc, CharacterRaceSound.MOFighter)]
    [TestCase(CharacterRaceAnimation.FOrc, CharacterRaceSound.FOFighter)]
    [TestCase(CharacterRaceAnimation.FMagic, CharacterRaceSound.FHMagician)]
    [TestCase(CharacterRaceAnimation.MMagic, CharacterRaceSound.MHMagician)]
    [TestCase(CharacterRaceAnimation.FFighter, CharacterRaceSound.FHFighter)]
    [TestCase(CharacterRaceAnimation.MFighter, CharacterRaceSound.MHFighter)]
    public void Player_body_maps_to_the_voice_bank_of_its_own_race_and_sex(
        CharacterRaceAnimation body, CharacterRaceSound expected)
    {
        Assert.IsTrue(CharacterRaceSoundParser.TryFromAnimation(body, out CharacterRaceSound actual));
        Assert.AreEqual(expected, actual);
        Assert.AreEqual(body.ToString().StartsWith("F") ? 'F' : 'M', actual.ToString()[0], "sex prefix of " + body);
    }

    [Test]
    public void Every_player_body_has_a_voice_bank()
    {
        foreach (CharacterRaceAnimation body in Enum.GetValues(typeof(CharacterRaceAnimation)))
            Assert.IsTrue(CharacterRaceSoundParser.TryFromAnimation(body, out _), "no voice bank for " + body);
    }

    [Test]
    public void Unknown_body_has_no_voice_bank_instead_of_a_default_voice()
    {
        Assert.IsFalse(CharacterRaceSoundParser.TryFromAnimation((CharacterRaceAnimation)200, out CharacterRaceSound race));
        Assert.AreEqual(CharacterRaceSound.Default, race);
    }
}
