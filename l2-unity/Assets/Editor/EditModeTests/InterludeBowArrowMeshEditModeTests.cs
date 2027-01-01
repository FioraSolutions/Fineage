using System.Collections.Generic;
using System.IO;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;

/// <summary>#3275 — etcitemgrp arrow mesh/tex keys and Resources prefabs for the bow nock pipeline.</summary>
public sealed class InterludeBowArrowMeshEditModeTests
{
    const BindingFlags StaticPrivate = BindingFlags.Static | BindingFlags.NonPublic;

    static readonly (int Id, string ModelStem, string TexStem)[] Rows =
    {
        (InterludeBowArrowIds.Wooden, "wooden_arrow_m00_et", "wooden_arrow_t00_et"),
        (InterludeBowArrowIds.Bone, "wooden_arrow_m00_et", "bone_arrow_t00_et"),
        (InterludeBowArrowIds.FineSteel, "fine_steel_arrow_m00_et", "fine_steel_arrow_t00_et"),
        (InterludeBowArrowIds.Silver, "fine_steel_arrow_m00_et", "silver_arrow_t00_et"),
        (InterludeBowArrowIds.Mithril, "fine_steel_arrow_m00_et", "mithril_arrow_t00_et"),
        (InterludeBowArrowIds.Shining, "shining_arrow_m00_et", "shining_arrow_t00_et"),
    };

    SavedTableBindings _saved;

    [SetUp]
    public void SetUp()
    {
        _saved = SavedTableBindings.Capture();
        BootstrapItemTables();
    }

    [TearDown]
    public void TearDown() => _saved.Restore();

    [Test]
    public void EtcItemgrp_rows_for_all_interlude_arrows_have_mesh_and_texture_keys()
    {
        foreach ((int id, string modelStem, string texStem) in Rows)
        {
            EtcItem etc = TablePacketServices.Items.GetEtcItem(id);
            Assert.IsNotNull(etc, "item table missing etc arrow " + id);
            Assert.IsNotNull(etc.EtcItemgrp, "etcitemgrp missing arrow " + id);
            Assert.AreEqual("LineageWeapons." + modelStem, etc.EtcItemgrp.Model, "model itemId=" + id);
            Assert.AreEqual("LineageWeaponsTex." + texStem, etc.EtcItemgrp.Texture, "texture itemId=" + id);
        }
    }

    [Test]
    public void Resources_prefab_exists_for_every_interlude_arrow_item_id()
    {
        var stems = new HashSet<string>();
        foreach ((int id, string modelStem, _) in Rows)
        {
            Assert.IsTrue(BowArrowEtcItemMeshes.TryResolvePrefab(id, out GameObject prefab, out string modelKey),
                "TryResolvePrefab failed for itemId=" + id);
            Assert.IsNotNull(prefab, "Resources prefab missing for itemId=" + id + " model=" + modelKey);
            Assert.IsFalse(string.IsNullOrEmpty(modelKey));
            Assert.IsNotNull(prefab.GetComponentInChildren<Renderer>(),
                "arrow prefab has no mesh Renderer itemId=" + id);
            stems.Add(modelStem);
        }

        Assert.AreEqual(3, stems.Count, "Interlude arrows use three equip mesh stems");
    }

    [Test]
    public void Resources_equip_material_exists_for_every_interlude_arrow_texture()
    {
        const string matRoot = "Data/SysTextures/LineageWeaponsTex/Materials/";
        foreach ((int id, _, string texStem) in Rows)
        {
            Material mat = Resources.Load<Material>(matRoot + texStem);
            Assert.IsNotNull(mat, "equip material missing for arrow itemId=" + id + " stem=" + texStem);
        }
    }

    [Test]
    public void Bow_arrow_mesh_stems_listed_in_streaming_table_guard_data()
    {
        string path = Path.Combine(Application.streamingAssetsPath, "Data/Meta/EtcItemgrp_interlude.txt");
        Assert.IsTrue(File.Exists(path), "streaming etcitemgrp missing");
        var fromHelper = new HashSet<string>(BowArrowEtcItemMeshes.RequiredMeshStemsFromStreamingTable());
        Assert.AreEqual(3, fromHelper.Count);
        Assert.IsTrue(fromHelper.Contains("wooden_arrow_m00_et"));
        Assert.IsTrue(fromHelper.Contains("fine_steel_arrow_m00_et"));
        Assert.IsTrue(fromHelper.Contains("shining_arrow_m00_et"));
    }

    static void BootstrapItemTables()
    {
        var armorGrps = new ArmorgrpTable();
        armorGrps.Initialize();
        var weaponGrps = new WeapongrpTable();
        weaponGrps.Initialize();
        var etcItemGrps = new EtcItemgrpTable();
        etcItemGrps.Initialize();
        var itemNames = new ItemNameTable();
        itemNames.Initialize();
        var items = new ItemTable();
        items.Initialize();
        TablePacketServices.Bind(
            items: items,
            etcItemGrps: etcItemGrps,
            itemNames: itemNames,
            armorGrps: armorGrps,
            weaponGrps: weaponGrps);
        items.CacheItems();
    }

    readonly struct SavedTableBindings
    {
        public readonly ItemTable Items;
        public readonly ItemNameTable ItemNames;
        public readonly ArmorgrpTable ArmorGrps;
        public readonly WeapongrpTable WeaponGrps;
        public readonly EtcItemgrpTable EtcItemGrps;
        public readonly bool ItemsEditModeOverride;

        SavedTableBindings(
            ItemTable items,
            ItemNameTable itemNames,
            ArmorgrpTable armorGrps,
            WeapongrpTable weaponGrps,
            EtcItemgrpTable etcItemGrps,
            bool itemsEditModeOverride)
        {
            Items = items;
            ItemNames = itemNames;
            ArmorGrps = armorGrps;
            WeaponGrps = weaponGrps;
            EtcItemGrps = etcItemGrps;
            ItemsEditModeOverride = itemsEditModeOverride;
        }

        public static SavedTableBindings Capture()
        {
            System.Type services = typeof(TablePacketServices);
            return new SavedTableBindings(
                (ItemTable)services.GetField("_items", StaticPrivate).GetValue(null),
                (ItemNameTable)services.GetField("_itemNames", StaticPrivate).GetValue(null),
                (ArmorgrpTable)services.GetField("_armorGrps", StaticPrivate).GetValue(null),
                (WeapongrpTable)services.GetField("_weaponGrps", StaticPrivate).GetValue(null),
                (EtcItemgrpTable)services.GetField("_etcItemGrps", StaticPrivate).GetValue(null),
                (bool)services.GetField("_itemsEditModeOverride", StaticPrivate).GetValue(null));
        }

        public void Restore()
        {
            System.Type services = typeof(TablePacketServices);
            services.GetField("_items", StaticPrivate).SetValue(null, Items);
            services.GetField("_itemNames", StaticPrivate).SetValue(null, ItemNames);
            services.GetField("_armorGrps", StaticPrivate).SetValue(null, ArmorGrps);
            services.GetField("_weaponGrps", StaticPrivate).SetValue(null, WeaponGrps);
            services.GetField("_etcItemGrps", StaticPrivate).SetValue(null, EtcItemGrps);
            services.GetField("_itemsEditModeOverride", StaticPrivate).SetValue(null, ItemsEditModeOverride);
        }
    }
}