using System.Collections.Generic;
using System.IO;
using NUnit.Framework;
using UnityEngine;

/// <summary>
/// The client tables must be self-sufficient: every item comes from the Interlude file, with no
/// hidden Classic base. Loading the table must produce exactly the Interlude rows and must not
/// invent an item the Interlude file does not describe.
/// </summary>
public sealed class InterludeItemTablesSelfSufficientEditModeTests
{
    static string MetaPath(string file)
        => Path.Combine(Application.streamingAssetsPath, "Data/Meta", file);

    static HashSet<int> InterludeIds(string file)
    {
        var ids = new HashSet<int>();
        string[] lines = File.ReadAllLines(MetaPath(file));
        for (int i = 1; i < lines.Length; i++)
        {
            string[] cells = lines[i].Split('\t');
            if (cells.Length > 1 && int.TryParse(cells[1], out int id))
                ids.Add(id);
        }
        return ids;
    }

    [Test]
    public void Armorgrp_ServesOnlyInterludeRows()
    {
        var table = new ArmorgrpTable();
        table.Initialize();

        HashSet<int> interlude = InterludeIds("Armorgrp_interlude.txt");
        Assert.Greater(interlude.Count, 0, "Armorgrp_interlude.txt is missing its rows");
        Assert.AreEqual(interlude.Count, table.ArmorGrps.Count,
            "armorgrp must hold exactly the Interlude rows");
        foreach (int id in table.ArmorGrps.Keys)
            Assert.IsTrue(interlude.Contains(id), "armorgrp invented item " + id);
    }

    [Test]
    public void EtcItemgrp_ServesOnlyInterludeRows()
    {
        var table = new EtcItemgrpTable();
        table.Initialize();

        HashSet<int> interlude = InterludeIds("EtcItemgrp_interlude.txt");
        Assert.Greater(interlude.Count, 0);
        foreach (int id in table.EtcItemGrps.Keys)
            Assert.IsTrue(interlude.Contains(id), "etcitemgrp invented item " + id);
    }

    [Test]
    public void Weapongrp_ServesOnlyInterludeRows()
    {
        var table = new WeapongrpTable();
        table.Initialize();

        HashSet<int> interlude = InterludeIds("Weapongrp_interlude.txt");
        Assert.Greater(interlude.Count, 0);
        foreach (int id in table.WeaponGrps.Keys)
            Assert.IsTrue(interlude.Contains(id), "weapongrp invented item " + id);
    }

    [Test]
    public void Armorgrp_ReadsArmorTypeAndRaceMeshesFromInterlude()
    {
        var table = new ArmorgrpTable();
        table.Initialize();

        // The armorgrp_interlude armor_type column is the only source now: every row in range
        // must land on a real kind (the old Classic path left Interlude-only rows at none).
        int typed = 0;
        foreach (Armorgrp grp in table.ArmorGrps.Values)
            if (grp.ArmorType != ArmorType.none)
                typed++;
        Assert.Greater(typed, 0, "no Interlude armor row produced an armor type");

        // Item 55 is a body armour with a two-slot mesh, so both slots must be populated from
        // the Interlude race columns rather than a Classic mesh list.
        Armorgrp body = table.GetArmor(55);
        Assert.IsNotNull(body, "armor 55 missing from the Interlude table");
        List<string> slots = body.AllModels[(byte)CharacterRaceAnimation.MFighter];
        Assert.IsNotNull(slots);
        Assert.GreaterOrEqual(slots.Count, 2);
        Assert.IsFalse(string.IsNullOrEmpty(slots[0]));
        Assert.IsFalse(string.IsNullOrEmpty(slots[1]));
    }

    [Test]
    public void EtcItemgrp_ClassifiesKindsFromInterludeColumnsOnly()
    {
        var table = new EtcItemgrpTable();
        table.Initialize();

        Assert.AreEqual("soul_shot", table.GetEtcItem(1463).EtcItemType);
        Assert.AreEqual("soul_shot", table.GetEtcItem(5789).EtcItemType);
        Assert.AreEqual("scrl_enchant_wp", table.GetEtcItem(729).EtcItemType);
        Assert.AreEqual("scrl_enchant_wp", table.GetEtcItem(731).EtcItemType);
        Assert.AreEqual("scrl_enchant_am", table.GetEtcItem(730).EtcItemType);
        // Classic labelled these as scroll / soul_shot; Mobius CT 0 has no such kind.
        Assert.AreEqual(InterludeEtcItemType.None, table.GetEtcItem(1496).EtcItemType);
        Assert.AreEqual(InterludeEtcItemType.None, table.GetEtcItem(2631).EtcItemType);
        Assert.AreEqual(InterludeEtcItemType.None, table.GetEtcItem(4336).EtcItemType);

        // Elixirs are ELIXIR in Mobius CT 0 but family 0 here: the kind comes from the server
        // template by id, so an elixir is never told apart from a potion by its drop art.
        Assert.AreEqual("elixir", table.GetEtcItem(8622).EtcItemType);
        Assert.AreEqual("elixir", table.GetEtcItem(8639).EtcItemType);
        // family 3 is a real potion kind and must not be re-read as an elixir.
        Assert.AreEqual("potion", table.GetEtcItem(1060).EtcItemType);
        // Blood Mark is family 0 with the potion sound and drop art; the server does not type it.
        Assert.AreEqual(InterludeEtcItemType.None, table.GetEtcItem(1419).EtcItemType);
        // A blessed scroll is not a plain enchant scroll: its client-row duplicate (6569) is
        // typed BLESS_SCRL_ENCHANT_WP by the datapack.
        Assert.AreEqual("bless_scrl_enchant_wp", table.GetEtcItem(10021).EtcItemType);
        Assert.AreEqual("scrl_enchant_wp", table.GetEtcItem(10001).EtcItemType);
    }

    static HashSet<int> InterludeItemNameIds()
    {
        var ids = new HashSet<int>();
        string[] lines = File.ReadAllLines(MetaPath("Itemname-e_interlude.txt"));
        for (int i = 1; i < lines.Length; i++)
        {
            string[] cells = lines[i].Split('\t');
            if (cells.Length > 1 && int.TryParse(cells[0], out int id))
                ids.Add(id);
        }
        return ids;
    }

    [Test]
    public void ItemName_ServesOnlyInterludeRows()
    {
        var table = new ItemNameTable();
        table.Initialize();

        HashSet<int> interlude = InterludeItemNameIds();
        Assert.Greater(interlude.Count, 0, "Itemname-e_interlude.txt is missing its rows");
        Assert.Greater(table.ItemNames.Count, 0, "itemname table stayed empty: the reader did not run");
        foreach (int id in table.ItemNames.Keys)
            Assert.IsTrue(interlude.Contains(id), "itemname invented item " + id);
    }

    [Test]
    public void ItemName_ReadsNameDescriptionAndSetsFromInterludeColumns()
    {
        var table = new ItemNameTable();
        table.Initialize();

        ItemName arrow = table.GetItemName(17);
        Assert.IsNotNull(arrow, "item 17 missing from the Interlude itemname table");
        Assert.AreEqual("Wooden Arrow", arrow.Name);
        Assert.IsTrue(arrow.Description.Contains("An arrow made of wood"), arrow.Description);

        // 23 Wooden Breastplate carries a set on cols 5/6 and a second set on cols 7/8.
        ItemName breastplate = table.GetItemName(23);
        Assert.IsNotNull(breastplate);
        ItemSets[] sets = breastplate.GetSetsEffect();
        Assert.IsNotNull(sets, "item 23 lost its set data");
        Assert.GreaterOrEqual(sets.Length, 1);
        CollectionAssert.Contains(sets[0].GetArrayId(), 2386);
        Assert.IsTrue(sets[0].GetDescription().Contains("P. Def."), sets[0].GetDescription());
    }
}
