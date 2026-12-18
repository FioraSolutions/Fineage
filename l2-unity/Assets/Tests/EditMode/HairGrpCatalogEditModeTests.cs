using System;
using System.Collections.Generic;
using NUnit.Framework;

/// <summary>
/// Parity and strict-validation tests for <see cref="HairGrpCatalog"/> (raw binary <c>hairgrp.dat</c>
/// 15x30 int32 parser and unshifted TSV resource <c>Data/Animations/hairgrp</c>).
/// </summary>
public class HairGrpCatalogEditModeTests
{
    [TearDown]
    public void TearDown()
    {
        HairGrpCatalog.ClearTestOverride();
        HairGrpCatalog.ResetCache();
    }

    [Test]
    public void ParseBinary_decodes_15x30_int32_table_without_shift()
    {
        byte[] raw = new byte[HairGrpCatalog.ExpectedDatRows * HairGrpCatalog.RowBytes + 13];
        for (int i = 0; i < HairGrpCatalog.ExpectedDatRows * HairGrpCatalog.IntsPerRow; i++)
            WriteInt32(raw, i * 4, -1);

        WritePair(raw, 0, 1, 1, 1);
        WritePair(raw, 0, 3, -1, 3);
        WritePair(raw, 10, 0, -1, 0);

        Dictionary<CharacterRaceAnimation, HairGrpCatalog.HairSlotPair[]> parsed = HairGrpCatalog.ParseBinary(raw);
        Assert.AreEqual(1, parsed[CharacterRaceAnimation.MFighter][1].FrontAhIndex);
        Assert.AreEqual(1, parsed[CharacterRaceAnimation.MFighter][1].BackBhIndex);
        Assert.AreEqual(-1, parsed[CharacterRaceAnimation.MFighter][3].FrontAhIndex);
        Assert.AreEqual(3, parsed[CharacterRaceAnimation.MFighter][3].BackBhIndex);
        Assert.AreEqual(-1, parsed[CharacterRaceAnimation.MOrc][0].FrontAhIndex);
        Assert.AreEqual(0, parsed[CharacterRaceAnimation.MOrc][0].BackBhIndex);
    }

    [Test]
    public void ParseTsv_rejects_empty_or_malformed_input()
    {
        Assert.Throws<InvalidOperationException>(() => HairGrpCatalog.ParseTsv(string.Empty));
        Assert.Throws<InvalidOperationException>(() => HairGrpCatalog.ParseTsv("race\ts0_ah\ts0_bh\nMFighter\t0\t0\n"));
    }

    [TestCase(CharacterRaceAnimation.MOrc, 5)]
    [TestCase(CharacterRaceAnimation.FOrc, 7)]
    [TestCase(CharacterRaceAnimation.MShaman, 5)]
    [TestCase(CharacterRaceAnimation.FShaman, 7)]
    public void Orc_and_Shaman_races_never_equip_front_ah_hair_in_retail_hairgrp(
        CharacterRaceAnimation race,
        int styleCount)
    {
        for (byte style = 0; style < styleCount; style++)
        {
            Assert.IsFalse(
                HairGrpCatalog.AllowsSlot(race, style, backHair: false),
                race + " style " + style + " must have ah == -1");
            Assert.IsTrue(
                HairGrpCatalog.AllowsSlot(race, style, backHair: true),
                race + " style " + style + " must have valid bh");
        }
    }

    [Test]
    public void All_14_playable_races_have_consistent_index_equals_style_for_every_non_negative_slot()
    {
        CharacterRaceAnimation[] playable =
        {
            CharacterRaceAnimation.MFighter, CharacterRaceAnimation.FFighter,
            CharacterRaceAnimation.MDarkElf, CharacterRaceAnimation.FDarkElf,
            CharacterRaceAnimation.MDwarf, CharacterRaceAnimation.FDwarf,
            CharacterRaceAnimation.MElf, CharacterRaceAnimation.FElf,
            CharacterRaceAnimation.MMagic, CharacterRaceAnimation.FMagic,
            CharacterRaceAnimation.MOrc, CharacterRaceAnimation.FOrc,
            CharacterRaceAnimation.MShaman, CharacterRaceAnimation.FShaman,
        };

        foreach (CharacterRaceAnimation race in playable)
        {
            for (byte style = 0; style < HairGrpCatalog.StylesPerRace; style++)
            {
                Assert.IsTrue(HairGrpCatalog.TryGetSlot(race, style, out HairGrpCatalog.HairSlotPair slot),
                    "Missing hairgrp entry for " + race + " style " + style);
                if (slot.HasFront)
                    Assert.AreEqual(style, slot.FrontAhIndex, race + " style " + style + " ah index mismatch");
                if (slot.HasBack)
                    Assert.AreEqual(style, slot.BackBhIndex, race + " style " + style + " bh index mismatch");
            }
        }
    }

    [Test]
    public void Key_human_elf_darkelf_dwarf_styles_match_retail_hairgrp_dat()
    {
        Assert.IsTrue(HairGrpCatalog.AllowsSlot(CharacterRaceAnimation.MFighter, 1, backHair: false));
        Assert.IsTrue(HairGrpCatalog.AllowsSlot(CharacterRaceAnimation.MFighter, 1, backHair: true));
        Assert.IsFalse(HairGrpCatalog.AllowsSlot(CharacterRaceAnimation.MFighter, 3, backHair: false));
        Assert.IsTrue(HairGrpCatalog.AllowsSlot(CharacterRaceAnimation.MFighter, 3, backHair: true));

        Assert.IsTrue(HairGrpCatalog.AllowsSlot(CharacterRaceAnimation.FElf, 0, backHair: false));
        Assert.IsTrue(HairGrpCatalog.AllowsSlot(CharacterRaceAnimation.FElf, 0, backHair: true));

        Assert.IsFalse(HairGrpCatalog.AllowsSlot(CharacterRaceAnimation.MDarkElf, 0, backHair: false));
        Assert.IsTrue(HairGrpCatalog.AllowsSlot(CharacterRaceAnimation.MDarkElf, 0, backHair: true));
        Assert.IsTrue(HairGrpCatalog.AllowsSlot(CharacterRaceAnimation.MDarkElf, 1, backHair: false));

        Assert.IsFalse(HairGrpCatalog.AllowsSlot(CharacterRaceAnimation.MDwarf, 0, backHair: false));
        Assert.IsTrue(HairGrpCatalog.AllowsSlot(CharacterRaceAnimation.MDwarf, 4, backHair: false));
    }

    static void WritePair(byte[] buf, int raceRow, int style, int ah, int bh)
    {
        int baseIdx = (raceRow * HairGrpCatalog.StylesPerRace + style) * 2;
        WriteInt32(buf, baseIdx * 4, ah);
        WriteInt32(buf, (baseIdx + 1) * 4, bh);
    }

    static void WriteInt32(byte[] buf, int offset, int value)
    {
        buf[offset] = (byte)(value & 0xFF);
        buf[offset + 1] = (byte)((value >> 8) & 0xFF);
        buf[offset + 2] = (byte)((value >> 16) & 0xFF);
        buf[offset + 3] = (byte)((value >> 24) & 0xFF);
    }
}
