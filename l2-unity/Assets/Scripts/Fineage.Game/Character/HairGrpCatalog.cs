using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Retail Interlude <c>hairgrp.dat</c> table: maps each race and hair style (0..14) to its
/// <c>(frontAhMeshIndex, backBhMeshIndex)</c> pair, where <c>-1</c> means that slot is absent
/// (e.g. all Orc/Shaman styles have <c>ah = -1</c>, rendering only <c>_bh</c>).
/// Fails loudly in production if the resource is missing or malformed.
/// </summary>
public static class HairGrpCatalog
{
    public const string ResourcesPath = "Data/Animations/hairgrp";
    public const int ExpectedDatRows = 15;
    public const int StylesPerRace = 15;
    public const int RowBytes = 120;
    public const int IntsPerRow = StylesPerRace * 2;

    public const int CharCreateStyleSlots = 7;

    public static readonly CharacterRaceAnimation[] PlayableRaces =
    {
        CharacterRaceAnimation.MFighter,
        CharacterRaceAnimation.FFighter,
        CharacterRaceAnimation.MDarkElf,
        CharacterRaceAnimation.FDarkElf,
        CharacterRaceAnimation.MDwarf,
        CharacterRaceAnimation.FDwarf,
        CharacterRaceAnimation.MElf,
        CharacterRaceAnimation.FElf,
        CharacterRaceAnimation.MMagic,
        CharacterRaceAnimation.FMagic,
        CharacterRaceAnimation.MOrc,
        CharacterRaceAnimation.FOrc,
        CharacterRaceAnimation.MShaman,
        CharacterRaceAnimation.FShaman,
    };

    static readonly CharacterRaceAnimation[] DatRowOrder =
    {
        CharacterRaceAnimation.MFighter,
        CharacterRaceAnimation.FFighter,
        CharacterRaceAnimation.MDarkElf,
        CharacterRaceAnimation.FDarkElf,
        CharacterRaceAnimation.MDwarf,
        CharacterRaceAnimation.FDwarf,
        CharacterRaceAnimation.MElf,
        CharacterRaceAnimation.FElf,
        CharacterRaceAnimation.MMagic,
        CharacterRaceAnimation.FMagic,
        CharacterRaceAnimation.MOrc,
        CharacterRaceAnimation.FOrc,
        CharacterRaceAnimation.MShaman,
        CharacterRaceAnimation.FShaman,
    };

    public readonly struct HairSlotPair
    {
        public readonly int FrontAhIndex;
        public readonly int BackBhIndex;

        public HairSlotPair(int frontAhIndex, int backBhIndex)
        {
            FrontAhIndex = frontAhIndex;
            BackBhIndex = backBhIndex;
        }

        public bool HasFront => FrontAhIndex >= 0;
        public bool HasBack => BackBhIndex >= 0;
    }

    static Dictionary<CharacterRaceAnimation, HairSlotPair[]> _byRace;
    static Dictionary<CharacterRaceAnimation, HairSlotPair[]> _override;

    public static void SetTestOverride(Dictionary<CharacterRaceAnimation, HairSlotPair[]> table)
    {
        _override = table;
    }

    public static void ClearTestOverride() => _override = null;

    public static void ResetCache() => _byRace = null;

    /// <summary>Parse raw decrypted <c>hairgrp.dat</c> bytes (15 rows x 30 little-endian int32).</summary>
    public static Dictionary<CharacterRaceAnimation, HairSlotPair[]> ParseBinary(byte[] raw)
    {
        if (raw == null || raw.Length < ExpectedDatRows * RowBytes)
        {
            throw new InvalidOperationException(
                "[HairGrpCatalog] raw hairgrp.dat buffer too short (expected >= "
                + (ExpectedDatRows * RowBytes) + " bytes)");
        }

        var map = new Dictionary<CharacterRaceAnimation, HairSlotPair[]>(DatRowOrder.Length);
        for (int r = 0; r < DatRowOrder.Length; r++)
        {
            var pairs = new HairSlotPair[StylesPerRace];
            int rowBase = r * RowBytes;
            for (int s = 0; s < StylesPerRace; s++)
            {
                int ah = BitConverter.ToInt32(raw, rowBase + (s * 2) * 4);
                int bh = BitConverter.ToInt32(raw, rowBase + (s * 2 + 1) * 4);
                ValidateSlotIndex(DatRowOrder[r].ToString(), s, "ah", ah);
                ValidateSlotIndex(DatRowOrder[r].ToString(), s, "bh", bh);
                pairs[s] = new HairSlotPair(ah, bh);
            }
            map[DatRowOrder[r]] = pairs;
        }
        return map;
    }

    /// <summary>Parse the unshifted TSV exported by <c>tools/interlude/export_hairgrp_tsv.py</c>.</summary>
    public static Dictionary<CharacterRaceAnimation, HairSlotPair[]> ParseTsv(string tsv)
    {
        if (string.IsNullOrWhiteSpace(tsv))
            throw new InvalidOperationException("[HairGrpCatalog] hairgrp TSV is empty");

        string[] lines = tsv.Split(new[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries);
        if (lines.Length < 1 + ExpectedDatRows)
        {
            throw new InvalidOperationException(
                "[HairGrpCatalog] expected header + " + ExpectedDatRows + " rows in hairgrp.txt, got "
                + (lines.Length - 1));
        }

        var map = new Dictionary<CharacterRaceAnimation, HairSlotPair[]>(DatRowOrder.Length);
        int dataRows = 0;
        for (int i = 1; i < lines.Length; i++)
        {
            string line = lines[i];
            if (string.IsNullOrWhiteSpace(line))
                continue;
            dataRows++;
            string[] cols = line.Split('\t');
            if (cols.Length != 1 + IntsPerRow)
            {
                throw new InvalidOperationException(
                    "[HairGrpCatalog] malformed row " + i + ": expected " + (1 + IntsPerRow)
                    + " columns, got " + cols.Length);
            }

            string raceCol = cols[0];
            if (string.Equals(raceCol, "Reserved14", StringComparison.OrdinalIgnoreCase))
                continue;

            if (!Enum.TryParse(raceCol, ignoreCase: true, out CharacterRaceAnimation race))
                throw new InvalidOperationException("[HairGrpCatalog] unknown race '" + raceCol + "' at row " + i);
            if (map.ContainsKey(race))
                throw new InvalidOperationException("[HairGrpCatalog] duplicate race '" + race + "' at row " + i);

            var pairs = new HairSlotPair[StylesPerRace];
            for (int s = 0; s < StylesPerRace; s++)
            {
                if (!int.TryParse(cols[1 + s * 2], out int ah)
                    || !int.TryParse(cols[1 + s * 2 + 1], out int bh))
                {
                    throw new InvalidOperationException(
                        "[HairGrpCatalog] non-integer slot at race=" + race + " style=" + s);
                }
                ValidateSlotIndex(raceCol, s, "ah", ah);
                ValidateSlotIndex(raceCol, s, "bh", bh);
                pairs[s] = new HairSlotPair(ah, bh);
            }
            map[race] = pairs;
        }

        if (dataRows != ExpectedDatRows)
        {
            throw new InvalidOperationException(
                "[HairGrpCatalog] expected exactly " + ExpectedDatRows + " data rows, got " + dataRows);
        }

        for (int r = 0; r < DatRowOrder.Length; r++)
        {
            if (!map.ContainsKey(DatRowOrder[r]))
                throw new InvalidOperationException("[HairGrpCatalog] missing required race row: " + DatRowOrder[r]);
        }

        return map;
    }

    static void ValidateSlotIndex(string race, int style, string slot, int value)
    {
        if (value < -1)
        {
            throw new InvalidOperationException(
                "[HairGrpCatalog] invalid " + slot + " index " + value + " for race=" + race + " style=" + style);
        }
    }

    static Dictionary<CharacterRaceAnimation, HairSlotPair[]> Table
    {
        get
        {
            if (_override != null)
                return _override;
            if (_byRace != null)
                return _byRace;

            TextAsset asset = Resources.Load<TextAsset>(ResourcesPath);
            if (asset == null)
            {
                throw new InvalidOperationException(
                    "[HairGrpCatalog] required resource missing at Resources/" + ResourcesPath
                    + ".txt (regenerate with tools/interlude/export_hairgrp_tsv.py)");
            }
            _byRace = ParseTsv(asset.text);
            return _byRace;
        }
    }

    public static bool TryGetSlot(CharacterRaceAnimation race, byte hairStyle, out HairSlotPair slot)
    {
        slot = new HairSlotPair(-1, -1);
        if (hairStyle >= StylesPerRace)
            return false;
        if (!Table.TryGetValue(race, out HairSlotPair[] pairs) || pairs == null)
            return false;
        slot = pairs[hairStyle];
        return true;
    }

    /// <summary>
    /// Returns whether retail <c>hairgrp.dat</c> equips the front (<c>_ah</c>) or back (<c>_bh</c>)
    /// hair mesh for the given race and style.
    /// </summary>
    public static bool AllowsSlot(CharacterRaceAnimation race, byte hairStyle, bool backHair)
    {
        if (!TryGetSlot(race, hairStyle, out HairSlotPair pair))
            return false;
        return backHair ? pair.HasBack : pair.HasFront;
    }

    /// <summary>
    /// Char-creation UI exposes styles <c>0..count-1</c> per body; derived from retail
    /// <c>hairgrp</c> — highest style index in <c>0..CharCreateStyleSlots-1</c> with ah or bh &gt;= 0.
    /// </summary>
    public static int CharCreateStyleCount(CharacterRaceAnimation race)
    {
        int count = 0;
        for (byte style = 0; style < CharCreateStyleSlots; style++)
        {
            if (TryGetSlot(race, style, out HairSlotPair pair) && (pair.HasFront || pair.HasBack))
                count = style + 1;
        }
        return count;
    }

    public static int MeshIndexForSlot(CharacterRaceAnimation race, byte hairStyle, bool backHair)
    {
        if (!TryGetSlot(race, hairStyle, out HairSlotPair pair))
            return -1;
        return backHair ? pair.BackBhIndex : pair.FrontAhIndex;
    }
}
