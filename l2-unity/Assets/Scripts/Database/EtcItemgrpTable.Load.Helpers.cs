using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

public partial class EtcItemgrpTable
{
    public void Initialize() {
        // Interlude is the only etcitemgrp source. It carries the drop art, icon, weight, grade,
        // stackability and family; the item kind is derived from those columns by
        // InterludeEtcItemType. The Classic table used to seed the dictionary and supply
        // consume_type / etcitem_type strings from a later chronicle.
        ReadEtcItemInterlude();
        ApplyServerStackableOverrides();
    }

    void ReadEtcItemInterlude()
    {
        _etcItemGrps = new Dictionary<int, EtcItemgrp>();
        string dataPath = Path.Combine(Application.streamingAssetsPath, "Data/Meta/EtcItemgrp_interlude.txt");
        if (!File.Exists(dataPath))
        {
            MetaTableBootstrapLog.LogMissingDatFile(nameof(EtcItemgrpTable), dataPath);
            return;
        }

        string line;
        int index = 0;
        using (StreamReader reader = new StreamReader(dataPath))
        {
            while ((line = reader.ReadLine()) != null)
            {
                if (index == 0)
                {
                    // Header names the columns; the indices are pinned in EtcItemgrpTable.Lookup.cs.
                    index++;
                    continue;
                }
                index++;

                string[] ids = line.Split('\t');
                if (!IsIndexValid(ids, InterludeId) || !int.TryParse(ids[InterludeId], out int id))
                    continue;

                EtcItemgrp grp = new EtcItemgrp();
                grp.ObjectId = id;
                ApplyInterludeRow(grp, ids, id);

                if (!TablePacketServices.Items.ShouldLoadItem(id))
                    continue;

                _etcItemGrps.TryAdd(id, grp);
            }
        }
    }

    /// <summary>
    /// Every field an Interlude etcitemgrp row carries. The kind is not one of them: it is the
    /// server rule read from the generated Mobius CT 0 table by id
    /// (<see cref="InterludeEtcItemType.Classify"/>). Nothing here falls back to a Classic row:
    /// an item Interlude does not describe is not in the table at all.
    /// </summary>
    void ApplyInterludeRow(EtcItemgrp grp, string[] ids, int id)
    {
        if (grp == null || ids == null)
            return;

        grp.DropModel = ReadCell(ids, InterludeDropMesh1);
        grp.DropTexture = ReadCell(ids, InterludeDropTex1);

        string icon = ReadCell(ids, InterludeIcon);
        if (!string.IsNullOrEmpty(icon))
            grp.Icon = icon;
        ApplyOtherIcons(grp, ids);

        grp.Model = FirstToken(ReadCell(ids, InterludeEquipMesh));
        grp.Texture = FirstToken(ReadCell(ids, InterludeEquipTexture));

        if (TryReadInt(ids, InterludeWeight, out int weight))
            grp.Weight = weight;
        if (TryReadInt(ids, InterludeMaterial, out int material))
            grp.Material = InterludeItemMaterial.FromCode(material, nameof(EtcItemgrpTable), id);
        if (TryReadInt(ids, InterludeCrystallizable, out int crystallizable))
            grp.Crystallizable = crystallizable != 0;
        if (TryReadInt(ids, InterludeGrade, out int grade) && grade >= 0 && grade <= 5)
            grp.Grade = (ItemGrade)grade;

        if (TryReadInt(ids, InterludeDropType, out int dropType))
            grp.DropType = dropType;
        if (TryReadInt(ids, InterludeDropAnimType, out int dropAnim))
            grp.DropAnimType = dropAnim;
        if (TryReadInt(ids, InterludeDropRadius, out int dropRadius))
            grp.DropRadius = dropRadius;
        if (TryReadInt(ids, InterludeDropHeight, out int dropHeight))
            grp.DropHeight = dropHeight;

        string dropSound = ReadCell(ids, InterludeDropSound);
        if (!string.IsNullOrEmpty(dropSound))
            grp.DropSound = DatUtils.CleanupString(dropSound);
        string equipSound = ReadCell(ids, InterludeEquipSound);
        if (!string.IsNullOrEmpty(equipSound))
            grp.EquipSound = DatUtils.CleanupString(equipSound);

        int stackable = TryReadInt(ids, InterludeStackable, out int stackValue) ? stackValue : 0;
        grp.ConsumeType = ConsumeType.FromInterludeStackable(stackable);

        // The kind is a server rule, not a client derivation: read it from the generated Mobius
        // CT 0 table by id. Nothing here looks at the row's drop art, sound or icon.
        grp.EtcItemType = InterludeEtcItemType.Classify(id);
    }

    static void ApplyOtherIcons(EtcItemgrp grp, string[] ids)
    {
        var icons = new List<string>(ItemIconColumns);
        for (int i = 0; i < ItemIconColumns; i++)
        {
            string value = ReadCell(ids, InterludeIcon + i);
            if (!string.IsNullOrEmpty(value))
                icons.Add(DatUtils.CleanupString(value));
        }
        if (icons.Count > 1)
            grp.SetOtherIcon(icons.ToArray());
    }

    static string ReadCell(string[] ids, int index)
    {
        if (ids == null || index < 0 || index >= ids.Length)
            return null;
        string value = ids[index];
        if (string.IsNullOrWhiteSpace(value))
            return null;
        return value.Trim();
    }

    static bool TryReadInt(string[] ids, int index, out int value)
    {
        value = 0;
        string cell = ReadCell(ids, index);
        return !string.IsNullOrEmpty(cell) && int.TryParse(cell, out value);
    }

    static string FirstToken(string value)
    {
        if (string.IsNullOrEmpty(value))
            return value;
        if (value.IndexOf('[') < 0 && value.IndexOf('{') < 0)
            return value;
        string[] parts = DatUtils.ParseArray(value);
        return parts != null && parts.Length > 0 ? parts[0] : value;
    }

    bool IsIndexValid<T>(T[] array, int index)
    {
        return index >= 0 && index < array.Length;
    }

    /// <summary>
    /// Official client tables mark some Fineage-stackable items as Normal
    /// (stackable column 0 / consume_type_normal). Promote those ids after load; leave Asset
    /// alone.
    /// </summary>
    void ApplyServerStackableOverrides()
    {
        if (_etcItemGrps == null)
            return;
        string dataPath = Path.Combine(Application.streamingAssetsPath, "Data/Meta/ItemStackable_override.txt");
        if (!File.Exists(dataPath))
        {
            MetaTableBootstrapLog.LogMissingDatFile(nameof(EtcItemgrpTable), dataPath);
            return;
        }
        foreach (int id in ConsumeType.ReadStackableOverrideIds(File.ReadAllLines(dataPath)))
        {
            if (_etcItemGrps.TryGetValue(id, out EtcItemgrp grp))
                grp.ConsumeType = ConsumeType.PromoteServerStackable(grp.ConsumeType);
        }
    }
}
