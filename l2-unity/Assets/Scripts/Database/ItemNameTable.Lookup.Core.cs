using NUnit.Framework.Interfaces;
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;

public partial class ItemNameTable
{
    /// <summary>
    /// Reads the Interlude itemname table, the only item-text source. The header is skipped and
    /// every data row is a real item; <c>id</c>, <c>name</c>, <c>add_name</c>, <c>description</c>
    /// and the two set blocks are taken from their named columns.
    /// </summary>
    public void ReadItemNameInterlude()
    {
        _itemNames = new Dictionary<int, ItemName>();
        string dataPath = Path.Combine(Application.streamingAssetsPath, "Data/Meta/Itemname-e_interlude.txt");
        if (!File.Exists(dataPath))
        {
            MetaTableBootstrapLog.LogMissingDatFile(nameof(ItemNameTable), dataPath);
            return;
        }

        try
        {
            using (StreamReader reader = new StreamReader(dataPath))
            {
                reader.ReadLine(); // header row
                string line;
                while ((line = reader.ReadLine()) != null)
                {
                    if (string.IsNullOrWhiteSpace(line))
                        continue;

                    string[] ids = line.Split('\t');
                    if (ids.Length < 9 || !int.TryParse(ids[0], out int id))
                    {
                        Debug.LogError("[ItemNameTable] " + dataPath + ": cannot read item row '"
                            + line.Substring(0, Math.Min(60, line.Length))
                            + "'; expected id/name/add_name/description and the two set columns.");
                        continue;
                    }

                    ItemSets set1 = CreateItems(GetSetsIds(DatUtils.CleanupStringOldData(ids[5])),
                        DatUtils.CleanupStringOldData(ids[6]));
                    ItemSets set2 = CreateItems(GetSetsIds(DatUtils.CleanupStringOldData(ids[7])),
                        DatUtils.CleanupStringOldData(ids[8]));

                    if (!_itemNames.TryGetValue(id, out ItemName entry))
                    {
                        entry = new ItemName { Id = id };
                        _itemNames.Add(id, entry);
                    }

                    // Col 1 name, col 2 SA / special ability (Focus, Guidance, …), col 3 body text;
                    // the set-bonus text lives in cols 6/8. An empty cell never wipes a row.
                    if (!string.IsNullOrEmpty(ids[1]))
                        entry.Name = ids[1];
                    entry.AdditionalName = (ids[2] ?? string.Empty).Trim();
                    if (!string.IsNullOrEmpty(ids[3]))
                        entry.Description = DatUtils.CleanupStringOldData(ids[3]);
                    AddSets(entry, set1, set2);
                }

            }

            LocalizedMetaTableMerge.ApplyItemNameOverlay(
                _itemNames,
                "Data/Meta/Itemname-e_interlude.txt");
        }
        catch (Exception ex)
        {
            Debug.LogError("[ItemNameTable] " + dataPath + ": reading item names failed: " + ex.Message);
        }
    }

    private static void AddSets(ItemName item, ItemSets set1, ItemSets set2)
    {
        if (set1 != null && set2 != null)
            item.SetSets(new[] { set1, set2 });
        else if (set1 != null)
            item.SetSets(new[] { set1 });
    }
}
