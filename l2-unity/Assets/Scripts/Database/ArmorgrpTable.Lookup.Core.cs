using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

public partial class ArmorgrpTable
{
    public void ReadArmorInterlude()
    {
        _armorgrps = new Dictionary<int, Armorgrp>();
        string dataPath = Path.Combine(Application.streamingAssetsPath, "Data/Meta/Armorgrp_interlude.txt");
        if (!File.Exists(dataPath))
        {
            MetaTableBootstrapLog.LogMissingDatFile(nameof(ArmorgrpTable), dataPath);
            return;
        }

        using (StreamReader reader = new StreamReader(dataPath))
        {
            string line;
            int index = 0;
            string[] header = null;
            while ((line = reader.ReadLine()) != null)
            {
                if (index == 0)
                {
                    header = line.Split('\t');
                    index++;
                    continue;
                }

                string[] ids = line.Split('\t');
                if (!IsIndexValid(ids, 1) || !int.TryParse(ids[1], out int id))
                {
                    index++;
                    continue;
                }

                if (_armorgrps.TryGetValue(id, out Armorgrp existing))
                {
                    ApplyInterludeIdentity(existing, ids, header, id);
                }
                else
                {
                    Armorgrp grp = CreateArmorgrp();
                    ApplyInterludeIdentity(grp, ids, header, id);
                    _armorgrps.Add(id, grp);
                }

                index++;
            }
        }
    }

    /// <summary>
    /// Icon, body, grade, defense, armor type and the per-race model/texture slots from an
    /// Interlude armorgrp row, the only source: <c>armor_type</c> and the race meshes are
    /// read here as plain columns.
    /// </summary>
    void ApplyInterludeIdentity(Armorgrp grp, string[] ids, string[] header, int id)
    {
        if (grp == null || ids == null)
            return;

        grp.ObjectId = id;

        if (IsIndexValid(ids, indexIcon))
        {
            string icon = FirstArmorToken(ids[indexIcon]);
            if (!string.IsNullOrEmpty(icon))
                grp.Icon = icon;
        }
        ApplyInterludeOtherIcons(grp, ids);

        if (IsIndexValid(ids, indexWeight) && int.TryParse(ids[indexWeight], out int weight))
            grp.Weight = weight;

        if (IsIndexValid(ids, indexBody) && int.TryParse(ids[indexBody], out int body))
            grp.BodyPart = ItemSlotParser.FromInterludeArmor(body);

        if (IsIndexValid(ids, indexCrystal) && int.TryParse(ids[indexCrystal], out int crystal) &&
            crystal >= 0 && crystal <= 5)
            grp.Grade = (ItemGrade)crystal;

        if (IsIndexValid(ids, indexPdef) && int.TryParse(ids[indexPdef], out int pdef))
            grp.PDef = pdef;
        if (IsIndexValid(ids, indexMdef) && int.TryParse(ids[indexMdef], out int mdef))
            grp.MDef = mdef;
        if (IsIndexValid(ids, indexMpBouns) && int.TryParse(ids[indexMpBouns], out int mp))
            grp.MpBonus = mp;

        // Interlude armor_type: 0 none, 1 light, 2 heavy, 3 magic (the ArmorType enum, confirmed
        // against Mobius CT 0 ArmorType.NONE/LIGHT/HEAVY/MAGIC). Item 6408 is the one row where
        // Mobius disagrees with this column; the client follows the client table.
        if (IsIndexValid(ids, indexArmorType) && int.TryParse(ids[indexArmorType], out int armorType))
        {
            if (armorType >= (int)ArmorType.none && armorType <= (int)ArmorType.magic)
                grp.ArmorType = (ArmorType)armorType;
            else
                Debug.LogError("[Armorgrp] item " + id + ": Interlude armor_type " + armorType
                    + " is outside none/light/heavy/magic; armor kind left unset.");
        }

        ApplyInterludeRaceMeshes(grp, ids, header, id);

        // [agent 1] The wearer's hit sound. Empty columns stay empty; the resolver logs an armor with none.
        if (IsIndexValid(ids, indexItemSound + ItemSoundColumns - 1))
        {
            var sounds = new List<string>(ItemSoundColumns);
            for (int i = 0; i < ItemSoundColumns; i++)
            {
                string token = ids[indexItemSound + i];
                if (!string.IsNullOrWhiteSpace(token))
                    sounds.Add(token.Trim());
            }
            grp.ItemSounds = sounds.ToArray();
        }
    }

    /// <summary>
    /// Interlude race columns, one group per race animation: <c>{race}_m[0..3]</c> plus
    /// <c>{race}_t[0..3]</c>. The group name is the client's own race key, so the mapping is a
    /// rename only (Dorf = dwarf, HumnMyst = human mystic, …).
    /// </summary>
    static readonly (string Column, CharacterRaceAnimation Race)[] InterludeRaceColumns =
    {
        ("m_HumnFigh", CharacterRaceAnimation.MFighter),
        ("f_HumnFigh", CharacterRaceAnimation.FFighter),
        ("m_DarkElf", CharacterRaceAnimation.MDarkElf),
        ("f_DarkElf", CharacterRaceAnimation.FDarkElf),
        ("m_Dorf", CharacterRaceAnimation.MDwarf),
        ("f_Dorf", CharacterRaceAnimation.FDwarf),
        ("m_Elf", CharacterRaceAnimation.MElf),
        ("f_Elf", CharacterRaceAnimation.FElf),
        ("m_HumnMyst", CharacterRaceAnimation.MMagic),
        ("f_HumnMyst", CharacterRaceAnimation.FMagic),
        ("m_OrcFigh", CharacterRaceAnimation.MOrc),
        ("f_OrcFigh", CharacterRaceAnimation.FOrc),
        ("m_OrcMage", CharacterRaceAnimation.MShaman),
        ("f_OrcMage", CharacterRaceAnimation.FShaman),
    };

    /// <summary>Model slots per race in the Interlude table (m[0..3] / t[0..3]).</summary>
    const int InterludeRaceSlots = 4;

    /// <summary>Column index of every race group's <c>_m[0]</c>, resolved from the header once.</summary>
    Dictionary<string, int> _raceMeshColumn;

    Dictionary<string, int> ResolveRaceColumns(string[] header)
    {
        if (_raceMeshColumn != null)
            return _raceMeshColumn;

        var map = new Dictionary<string, int>(InterludeRaceColumns.Length);
        for (int i = 0; i < InterludeRaceColumns.Length; i++)
        {
            string column = InterludeRaceColumns[i].Column + "_m[0]";
            int index = Array.IndexOf(header, column);
            if (index >= 0)
                map[InterludeRaceColumns[i].Column] = index;
            else
                Debug.LogError("[Armorgrp] Interlude armorgrp header has no " + column
                    + "; that race gets no armor meshes. The column layout changed — update"
                    + " InterludeRaceColumns rather than letting the race render unarmored.");
        }
        _raceMeshColumn = map;
        return map;
    }

    void ApplyInterludeRaceMeshes(Armorgrp grp, string[] ids, string[] header, int id)
    {
        if (header == null)
        {
            Debug.LogError("[Armorgrp] item " + id + ": Interlude armorgrp header was not read, so no"
                + " race mesh column can be resolved; the item would render unarmored.");
            return;
        }

        Dictionary<string, int> columns = ResolveRaceColumns(header);
        for (int i = 0; i < InterludeRaceColumns.Length; i++)
        {
            string column = InterludeRaceColumns[i].Column;
            if (!columns.TryGetValue(column, out int meshStart))
                continue;

            var models = new List<string>(InterludeRaceSlots);
            var textures = new List<string>(InterludeRaceSlots);
            for (int slot = 0; slot < InterludeRaceSlots; slot++)
            {
                // Layout: _m[0..3] then (count marker) _t[0..3]. Texture slots start 5 columns
                // after the model slots (m0..m3, cntt, t0..t3).
                models.Add(ReadRaceCell(ids, meshStart + slot));
                textures.Add(ReadRaceCell(ids, meshStart + 5 + slot));
            }

            ApplyRaceMeshTextureLists(grp, InterludeRaceColumns[i].Race, models, textures);
        }
    }

    static string ReadRaceCell(string[] ids, int index)
    {
        if (index < 0 || index >= ids.Length)
            return null;
        string value = ids[index].Trim();
        return value.Length == 0 ? null : value;
    }

    static string FirstArmorToken(string value)
    {
        if (string.IsNullOrEmpty(value))
            return value;
        if (value.IndexOf('[') < 0 && value.IndexOf('{') < 0)
            return value;
        string[] parts = DatUtils.ParseArray(value);
        return parts != null && parts.Length > 0 ? parts[0] : value;
    }

    /// <summary>
    /// Interlude armorgrp icon[0..4]: keep empty middle slots so paperdoll index 2 (legs) does not shift.
    /// </summary>
    void ApplyInterludeOtherIcons(Armorgrp grp, string[] ids)
    {
        var icons = new string[ItemIconColumns];
        bool hasAlternate = false;
        for (int i = 0; i < ItemIconColumns; i++)
        {
            if (!IsIndexValid(ids, indexIcon + i))
                continue;
            string value = ReadArmorIconCell(ids[indexIcon + i]);
            if (string.IsNullOrEmpty(value))
                continue;
            icons[i] = DatUtils.CleanupString(value);
            if (i >= 1)
                hasAlternate = true;
        }
        if (hasAlternate)
            grp.SetOtherIcon(icons);
    }

    static string ReadArmorIconCell(string cell)
    {
        if (string.IsNullOrWhiteSpace(cell))
            return null;
        return FirstArmorToken(cell.Trim());
    }

    /// <summary>
    /// Every armorgrp row gets per-race model/texture slots, including Interlude-only
    /// rows that have no mesh entry (ModelTable iterates them all).
    /// </summary>
    private Armorgrp CreateArmorgrp()
    {
        Armorgrp grp = new Armorgrp();
        grp.FirstModel = new string[ModelTable.RACE_COUNT];
        grp.FirstTexture = new string[ModelTable.RACE_COUNT];
        grp.AllModels = new List<List<string>>(ModelTable.RACE_COUNT);
        InitializeList(grp.AllModels);
        grp.AllTextures = new List<List<string>>(ModelTable.RACE_COUNT);
        InitializeList(grp.AllTextures);
        return grp;
    }

    private void InitializeList(List<List<string>> multilist)
    {
        for (int i = 0; i < ModelTable.RACE_COUNT; i++)
        {
            multilist.Add(null);
        }
    }
}
