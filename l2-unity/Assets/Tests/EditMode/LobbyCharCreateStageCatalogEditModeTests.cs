using NUnit.Framework;

/// <summary>Refs #933 — Interlude char-create logongrp indices 8–25 (18 race×class×sex selections, 14 body profiles).</summary>
public sealed class LobbyCharCreateStageCatalogEditModeTests
{
    [TestCase("Human", "Fighter", "Male", 8)]
    [TestCase("Human", "Fighter", "Female", 9)]
    [TestCase("Human", "Mystic", "Male", 10)]
    [TestCase("Human", "Mystic", "Female", 11)]
    [TestCase("Elf", "Fighter", "Male", 12)]
    [TestCase("Elf", "Fighter", "Female", 13)]
    [TestCase("Elf", "Mystic", "Male", 14)]
    [TestCase("Elf", "Mystic", "Female", 15)]
    [TestCase("Dark Elf", "Fighter", "Male", 16)]
    [TestCase("Dark Elf", "Fighter", "Female", 17)]
    [TestCase("Dark Elf", "Mystic", "Male", 18)]
    [TestCase("Dark Elf", "Mystic", "Female", 19)]
    [TestCase("Orc", "Fighter", "Male", 20)]
    [TestCase("Orc", "Fighter", "Female", 21)]
    [TestCase("Orc", "Mystic", "Male", 22)]
    [TestCase("Orc", "Mystic", "Female", 23)]
    [TestCase("Dwarf", "Fighter", "Male", 24)]
    [TestCase("Dwarf", "Fighter", "Female", 25)]
    public void TryPawnIndex_maps_every_valid_race_class_sex(string race, string pawnClass, string gender, int expected)
    {
        Assert.IsTrue(LobbyCharCreateStageCatalog.TryPawnIndex(race, pawnClass, gender, out int index));
        Assert.AreEqual(expected, index);
    }

    [TestCase("Dwarf", "Mystic", "Male")]
    [TestCase("Dwarf", "Mystic", "Female")]
    public void TryPawnIndex_rejects_dwarf_mystic(string race, string pawnClass, string gender)
    {
        Assert.IsFalse(LobbyCharCreateStageCatalog.TryPawnIndex(race, pawnClass, gender, out _));
    }

    [Test]
    public void Elf_fighter_female_is_logongrp_index_13()
    {
        Assert.IsTrue(LobbyCharCreateStageCatalog.TryPawnIndex("Elf", "Fighter", "Female", out int index));
        Assert.AreEqual(13, index);
    }

    [Test]
    public void Dwarf_race_gallery_has_two_slots()
    {
        Assert.AreEqual(2, LobbyCharCreateStageCatalog.RaceGalleryCount("Dwarf"));
        Assert.IsTrue(LobbyCharCreateStageCatalog.TryRaceBaseIndex("Dwarf", out int baseIndex));
        Assert.AreEqual(24, baseIndex);
    }

    [Test]
    public void Human_race_gallery_has_four_slots()
    {
        Assert.AreEqual(4, LobbyCharCreateStageCatalog.RaceGalleryCount("Human"));
        Assert.AreEqual(8, LobbyCharCreateStageCatalog.ClassGalleryBase("Human", "Fighter"));
        Assert.AreEqual(10, LobbyCharCreateStageCatalog.ClassGalleryBase("Human", "Mystic"));
    }
}