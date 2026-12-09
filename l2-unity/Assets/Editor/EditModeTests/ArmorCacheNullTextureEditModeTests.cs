using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

/// <summary>
/// ModelTable.CacheArmors over the real Interlude armorgrp must not throw. Quest items 990-1000
/// name a glove mesh per race but leave that race's texture columns empty; the Interlude table
/// stores those cells as null (Classic wrote "None"), and the cache used them as a Dictionary key.
/// Missing materials are reported once, by ArmorMaterialSlots.
/// </summary>
public sealed class ArmorCacheNullTextureEditModeTests
{
    const BindingFlags Hidden = BindingFlags.NonPublic | BindingFlags.Instance;

    static readonly int[] TexturelessQuestItems = { 990, 991, 992, 993, 994, 995, 996, 997, 998, 999, 1000 };

    ArmorgrpTable _armorgrp;
    ItemNameTable _itemNames;
    ItemTable _items;

    [SetUp]
    public void SetUp()
    {
        _armorgrp = new ArmorgrpTable();
        _armorgrp.Initialize();
        _itemNames = new ItemNameTable();
        _itemNames.Initialize();
        TablePacketServices.Bind(armorGrps: _armorgrp, itemNames: _itemNames);

        // ItemTable.CacheArmors shape: one Armor per armorgrp row. Built directly so the test
        // does not depend on the weapon/etc tables being loaded.
        _items = new ItemTable();
        var armors = (Dictionary<int, Armor>)typeof(ItemTable)
            .GetField("_armors", BindingFlags.NonPublic | BindingFlags.Instance).GetValue(_items);
        foreach (KeyValuePair<int, Armorgrp> kvp in _armorgrp.ArmorGrps)
            armors[kvp.Key] = new Armor(kvp.Key, _itemNames.GetItemName(kvp.Key), kvp.Value);
        TablePacketServices.Bind(items: _items);
    }

    static MethodInfo Method(string name)
    {
        MethodInfo method = typeof(ModelTable).GetMethod(name, Hidden);
        Assert.IsNotNull(method, "ModelTable." + name + " not found");
        return method;
    }

    static Type L2ArmorType
    {
        get
        {
            Type type = typeof(AbstractGetCache).GetNestedType("L2Armor", BindingFlags.NonPublic);
            Assert.IsNotNull(type, "AbstractGetCache.L2Armor not found");
            return type;
        }
    }

    static object NewArmorEntry()
    {
        object entry = Activator.CreateInstance(L2ArmorType, true);
        L2ArmorType.GetField("materials").SetValue(entry, new Dictionary<string, Material>());
        L2ArmorType.GetField("allMaterials").SetValue(entry, new Dictionary<string, Material[]>());
        return entry;
    }

    static Dictionary<string, Material> MaterialsOf(object entry)
    {
        return (Dictionary<string, Material>)L2ArmorType.GetField("materials").GetValue(entry);
    }

    static void AddArmorMaterials(ModelTable table, Armorgrp grp, int race, object entry, ref int count)
    {
        object[] args = { grp, race, entry, count };
        try
        {
            Method("AddArmorMaterials").Invoke(table, args);
        }
        catch (TargetInvocationException e)
        {
            throw e.InnerException ?? e;
        }
        count = (int)args[3];
    }

    [Test]
    public void Quest_items_990_1000_have_a_mesh_but_no_texture_in_the_Interlude_armorgrp()
    {
        int slots = 0;
        foreach (int id in TexturelessQuestItems)
        {
            Armorgrp grp = _armorgrp.GetArmor(id);
            Assert.IsNotNull(grp, "armorgrp row " + id + " missing from Armorgrp_interlude.txt");
            for (int race = 0; race < ModelTable.RACE_COUNT; race++)
            {
                if (string.IsNullOrEmpty(grp.FirstModel[race]))
                    continue;
                slots++;
                Assert.IsTrue(ArmorMaterialSlots.IsEmpty(grp.FirstTexture[race]),
                    "item " + id + " race slot " + race + " (" + (CharacterRaceAnimation)race
                    + ") unexpectedly names texture '" + grp.FirstTexture[race] + "'");
            }
        }
        Assert.AreEqual(122, slots, "race slots with a glove mesh and no texture on items 990-1000");
    }

    [Test]
    public void AddArmorMaterials_skips_a_race_slot_without_texture_instead_of_throwing()
    {
        var table = new ModelTable();
        var entry = NewArmorEntry();
        int count = 0;
        foreach (int id in TexturelessQuestItems)
        {
            Armorgrp grp = _armorgrp.GetArmor(id);
            for (int race = 0; race < ModelTable.RACE_COUNT; race++)
            {
                if (string.IsNullOrEmpty(grp.FirstModel[race]))
                    continue;
                Assert.DoesNotThrow(() =>
                {
                    int c = 0;
                    AddArmorMaterials(table, grp, race, entry, ref c);
                }, "item " + id + " race slot " + race);
            }
        }
        Assert.AreEqual(0, count);
        Assert.AreEqual(0, MaterialsOf(entry).Count, "a slot without texture must not be cached under any key");
    }

    [Test]
    public void Every_Interlude_armorgrp_row_and_race_slot_goes_through_AddArmorMaterials_without_throwing()
    {
        var table = new ModelTable();
        // One entry per (model, texture) exactly like CacheArmors' _armors cache, but without
        // loading the mesh prefabs, so a sparse checkout exercises every row too.
        var entries = new Dictionary<string, object>(StringComparer.OrdinalIgnoreCase);
        int rows = 0;
        int slots = 0;
        int textureless = 0;
        var failures = new List<string>();

        LogAssert.ignoreFailingMessages = true;
        try
        {
            foreach (KeyValuePair<int, Armor> pair in TablePacketServices.Items.Armors)
            {
                Armorgrp grp = pair.Value.Armorgrp;
                if (grp == null || grp.BodyPart == ItemSlot.alldress)
                    continue;
                rows++;

                for (int race = 0; race < ModelTable.RACE_COUNT; race++)
                {
                    string model = grp.FirstModel[race];
                    if (string.IsNullOrEmpty(model))
                        continue;
                    slots++;
                    if (ArmorMaterialSlots.IsEmpty(grp.FirstTexture[race]))
                        textureless++;

                    if (!entries.TryGetValue(model, out object entry))
                    {
                        entry = NewArmorEntry();
                        entries[model] = entry;
                    }

                    try
                    {
                        int count = 0;
                        AddArmorMaterials(table, grp, race, entry, ref count);
                    }
                    catch (Exception e)
                    {
                        failures.Add("item " + grp.ObjectId + " race slot " + race + " ("
                            + (CharacterRaceAnimation)race + ") model '" + model + "': "
                            + e.GetType().Name + " " + e.Message);
                    }
                }
            }
        }
        finally
        {
            LogAssert.ignoreFailingMessages = false;
        }

        Assert.Greater(rows, 1000, "ItemTable holds too few armorgrp rows; the tables did not load");
        Assert.AreEqual(122, textureless,
            "race slots with a mesh but no texture (quest items 990-1000) changed");
        Assert.IsEmpty(failures, slots + " race slots processed, " + failures.Count + " threw:\n"
            + string.Join("\n", failures));
    }

    /// <summary>
    /// The .mat files LoadArmorMaterial probes, as files on disk: a checkout that does not carry
    /// SysTextures (sparse) cannot answer, and the test says so instead of guessing.
    /// </summary>
    static bool? MaterialShipped(string texture)
    {
        if (!SysTextureKey.TrySplit(texture, out string folder, out string file))
            return false;
        string root = Path.Combine(Application.dataPath, "Resources/Data/SysTextures");
        if (!Directory.Exists(root))
            return null;
        string[] candidates =
        {
            Path.Combine(root, folder, "Materials", file + ".mat"),
            Path.Combine(root, folder, "Materials", folder + "." + file + ".mat"),
            Path.Combine(root, folder, "Materials", texture + ".mat"),
            Path.Combine(root, folder, file + ".mat"),
            Path.Combine(root, folder, texture + ".mat"),
        };
        foreach (string candidate in candidates)
            if (File.Exists(candidate))
                return true;
        return false;
    }

    [TestCase(23, CharacterRaceAnimation.FDwarf, "FDwarf.FDwarf_m005_t06_u")]
    [TestCase(37, CharacterRaceAnimation.MDwarf, "MDwarf.MDwarf_m005_t05_b")]
    [TestCase(612, CharacterRaceAnimation.FShaman, "FShaman.FShaman_m005_t56_g")]
    public void Known_missing_material_rows_resolve_iff_the_material_is_shipped(
        int id, CharacterRaceAnimation race, string expectedTexture)
    {
        Armorgrp grp = _armorgrp.GetArmor(id);
        Assert.IsNotNull(grp, "armorgrp row " + id + " missing");
        int raceIndex = (byte)race;
        Assert.AreEqual(expectedTexture, grp.FirstTexture[raceIndex],
            "item " + id + " race slot " + race + ": the Interlude texture column changed");

        bool? shipped = MaterialShipped(expectedTexture);
        if (shipped == null)
            Assert.Ignore("Assets/Resources/Data/SysTextures is not in this checkout; cannot tell whether '"
                + expectedTexture + "' ships");

        var table = new ModelTable();
        var entry = NewArmorEntry();
        int count = 0;
        LogAssert.ignoreFailingMessages = true;
        try
        {
            AddArmorMaterials(table, grp, raceIndex, entry, ref count);
        }
        finally
        {
            LogAssert.ignoreFailingMessages = false;
        }

        bool resolved = MaterialsOf(entry).TryGetValue(expectedTexture, out Material material) && material != null;
        Assert.AreEqual(shipped.Value, resolved,
            "item " + id + " race slot " + raceIndex + " texture '" + expectedTexture + "': shipped="
            + shipped.Value + " but resolved=" + resolved);
    }
}
