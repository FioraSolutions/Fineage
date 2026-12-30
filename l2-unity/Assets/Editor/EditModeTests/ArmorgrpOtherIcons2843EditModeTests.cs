using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

/// <summary>
/// #2843 — armorgrp must populate alternate icon slots (index positions preserved) so full-body
/// robes open the inventory paperdoll and 3D equip is not blocked by UI rebind failures.
/// </summary>
public sealed class ArmorgrpOtherIcons2843EditModeTests
{
    const int DarkCrystalRobeId = 2407;
    const int BodyPieceChestId = 55;

    SavedTableBindings _savedTables;
    UnityMainThreadDispatcher _savedDispatcher;

    [SetUp]
    public void SetUp()
    {
        _savedTables = SavedTableBindings.Capture();
        _savedDispatcher = DispatcherBinding.Capture();
    }

    [TearDown]
    public void TearDown()
    {
        _savedTables.Restore();
        DispatcherBinding.Restore(_savedDispatcher);
        GamePacketServices.Bind(bus: null);
        InventoryPacketServices.Bind(inventory: null, window: null);
        IconPacketServices.Bind(icons: null);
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
            armorGrps: armorGrps,
            weaponGrps: weaponGrps,
            etcItemGrps: etcItemGrps,
            itemNames: itemNames);
        items.CacheItems();
    }

    /// <summary>Read/restore injected slots without <see cref="ArmorgrpTable.Instance"/> fallback logs.</summary>
    readonly struct SavedTableBindings
    {
        const BindingFlags StaticPrivate = BindingFlags.Static | BindingFlags.NonPublic;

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

    static class DispatcherBinding
    {
        const BindingFlags StaticPrivate = BindingFlags.Static | BindingFlags.NonPublic;

        public static UnityMainThreadDispatcher Capture() =>
            (UnityMainThreadDispatcher)typeof(DispatcherPacketServices)
                .GetField("_dispatcher", StaticPrivate)
                .GetValue(null);

        public static void Restore(UnityMainThreadDispatcher previous) =>
            typeof(DispatcherPacketServices)
                .GetField("_dispatcher", StaticPrivate)
                .SetValue(null, previous);
    }

    static string MetaPath(string file)
        => Path.Combine(Application.streamingAssetsPath, "Data/Meta", file);

    [Test]
    public void Fullarmor_rows_have_icons_at_indices_zero_and_two()
    {
        var table = new ArmorgrpTable();
        table.Initialize();

        string[] header = File.ReadAllLines(MetaPath("Armorgrp_interlude.txt"))[0].Split('\t');
        int icon0 = System.Array.IndexOf(header, "icon[0]");
        int bodyPart = System.Array.IndexOf(header, "body_part");
        var exceptions = new List<string>();

        foreach (string line in File.ReadAllLines(MetaPath("Armorgrp_interlude.txt")))
        {
            if (line.StartsWith("tag\t"))
                continue;
            string[] cells = line.Split('\t');
            if (cells.Length <= bodyPart || !int.TryParse(cells[bodyPart], out int body) || body != 15)
                continue;
            if (!int.TryParse(cells[1], out int id))
                continue;
            string chestIcon = icon0 < cells.Length ? cells[icon0 + 0].Trim() : "";
            string legsIcon = icon0 + 2 < cells.Length ? cells[icon0 + 2].Trim() : "";
            if (string.IsNullOrEmpty(chestIcon) || string.IsNullOrEmpty(legsIcon))
                exceptions.Add(id + " icon[0]='" + chestIcon + "' icon[2]='" + legsIcon + "'");
        }

        CollectionAssert.IsEmpty(
            exceptions,
            "full-body armor must name paperdoll icons at index 0 (chest) and 2 (legs)");
    }

    [Test]
    public void DarkCrystalRobe_populates_all_three_paperdoll_icons()
    {
        var table = new ArmorgrpTable();
        table.Initialize();
        Armorgrp robe = table.GetArmor(DarkCrystalRobeId);
        Assert.IsNotNull(robe, "armor 2407 must exist in Interlude armorgrp");
        string[] other = robe.OtherIcon;
        Assert.IsNotNull(other, "2407 must populate OtherIcon from icon[0..4]");
        Assert.GreaterOrEqual(other.Length, 3);
        Assert.AreEqual("icon.armor_t76_ul_i00", other[0]);
        Assert.AreEqual("icon.armor_t76_u_i00", other[1]);
        Assert.AreEqual("icon.armor_t76_l_i00", other[2]);
        Assert.AreEqual(ItemSlot.fullarmor, robe.BodyPart);
    }

    [Test]
    public void ApplyInterludeOtherIcons_keeps_legs_icon_at_index_two_when_middle_slot_empty()
    {
        var table = new ArmorgrpTable();
        var grp = new Armorgrp();
        var ids = new string[18];
        ids[13] = "icon.armor_t76_ul_i00";
        ids[14] = "";
        ids[15] = "icon.armor_t76_l_i00";

        MethodInfo apply = typeof(ArmorgrpTable).GetMethod(
            "ApplyInterludeOtherIcons",
            BindingFlags.Instance | BindingFlags.NonPublic);
        Assert.IsNotNull(apply);
        apply.Invoke(table, new object[] { grp, ids });

        Assert.IsNotNull(grp.OtherIcon);
        Assert.GreaterOrEqual(grp.OtherIcon.Length, 3);
        Assert.IsNull(grp.OtherIcon[1], "empty icon[1] must stay at index 1 so index 2 remains legs");
        Assert.AreEqual("icon.armor_t76_l_i00", grp.OtherIcon[2]);
    }

    [Test]
    public void Non_fullbody_armor_other_icon_population_is_unchanged_for_single_icon_rows()
    {
        var table = new ArmorgrpTable();
        table.Initialize();
        Armorgrp chest = table.GetArmor(BodyPieceChestId);
        Assert.IsNotNull(chest);
        Assert.AreNotEqual(ItemSlot.fullarmor, chest.BodyPart);
        Assert.IsNull(chest.OtherIcon, "single-icon body pieces should not invent alternate arrays");
    }

    [Test]
    public void SetOtherIcon_preserves_index_positions()
    {
        var grp = new Armorgrp();
        grp.SetOtherIcon(new[] { "icon.a", null, "icon.c", null, null });
        Assert.AreEqual(5, grp.OtherIcon.Length);
        Assert.AreEqual("icon.a", grp.OtherIcon[0]);
        Assert.IsNull(grp.OtherIcon[1]);
        Assert.AreEqual("icon.c", grp.OtherIcon[2]);
    }

    [Test]
    public void LoadAllOther_caches_DarkCrystalRobe_alternate_icons()
    {
        BootstrapItemTables();
        var icons = new IconManager();
        IconPacketServices.Bind(icons: icons);
        icons.Initialize();
        icons.CacheIcons();

        Assert.DoesNotThrow(() => icons.CacheOtherIcons());
        Texture2D legs = icons.GetOtherIcon(DarkCrystalRobeId, 2);
        Assert.IsNotNull(legs, "icon.armor_t76_l_i00 must resolve for paperdoll legs slot");
    }

    [UnityTest]
    public IEnumerator Publish_dispatches_Equipped_before_failing_ui_rebind()
    {
        BootstrapItemTables();
        var icons = new IconManager();
        IconPacketServices.Bind(icons: icons);
        icons.Initialize();
        icons.CacheIcons();
        icons.CacheOtherIcons();

        var busGo = new GameObject("bus");
        var bus = busGo.AddComponent<EventBus>();
        GamePacketServices.Bind(bus: bus);

        var dispatcherGo = new GameObject("dispatcher");
        var dispatcher = dispatcherGo.AddComponent<UnityMainThreadDispatcher>();
        DispatcherPacketServices.Bind(dispatcher: dispatcher);

        var invGo = new GameObject("inventory");
        var inventory = invGo.AddComponent<PlayerInventory>();
        InventoryPacketServices.Bind(inventory: inventory);

        var windowGo = new GameObject("inventory-window");
        var window = windowGo.AddComponent<ThrowingInventoryWindowForTests>();
        SetItemSurfaceReady(window, true);
        InventoryPacketServices.Bind(inventory: inventory, window: window);

        int equipped = 0;
        bus.OnEquipped += (_, __) => equipped++;

        var rows = new List<CharacterInventory.Row>
        {
            new CharacterInventory.Row
            {
                ObjectId = 90001,
                ItemId = DarkCrystalRobeId,
                Count = 1,
                EnchantLevel = 0,
                EquippedSlot = NetPaperdoll.Chest,
                BodySlot = "fullarmor",
                Kind = "armor"
            }
        };

        ExpectPublishEnchantGlowWithoutAppearanceLog();
        LogAssert.Expect(LogType.Error, new System.Text.RegularExpressions.Regex("paperdoll UI rebind failed"));
        Assert.DoesNotThrow(() => inventory.ReplaceFromServer(rows, 1));
        DrainMainThreadDispatcher(dispatcher);
        yield return null;

        Assert.AreEqual(1, equipped, "Bus.Equipped must run even when inventory UI rebind throws");

        Object.DestroyImmediate(windowGo);
        Object.DestroyImmediate(invGo);
        Object.DestroyImmediate(dispatcherGo);
        Object.DestroyImmediate(busGo);
    }

    [UnityTest]
    public IEnumerator Publish_with_DarkCrystalRobe_equipped_does_not_throw_and_equips()
    {
        BootstrapItemTables();
        var icons = new IconManager();
        IconPacketServices.Bind(icons: icons);
        icons.Initialize();
        icons.CacheIcons();
        icons.CacheOtherIcons();

        var busGo = new GameObject("bus");
        var bus = busGo.AddComponent<EventBus>();
        GamePacketServices.Bind(bus: bus);

        var dispatcherGo = new GameObject("dispatcher");
        var dispatcher = dispatcherGo.AddComponent<UnityMainThreadDispatcher>();
        DispatcherPacketServices.Bind(dispatcher: dispatcher);

        var invGo = new GameObject("inventory");
        var inventory = invGo.AddComponent<PlayerInventory>();
        InventoryPacketServices.Bind(inventory: inventory);

        int equipped = 0;
        ItemInstance equippedItem = null;
        bus.OnEquipped += (item, _) =>
        {
            equipped++;
            equippedItem = item;
        };

        var rows = new List<CharacterInventory.Row>
        {
            new CharacterInventory.Row
            {
                ObjectId = 90002,
                ItemId = DarkCrystalRobeId,
                Count = 1,
                EnchantLevel = 0,
                EquippedSlot = NetPaperdoll.Chest,
                BodySlot = "fullarmor",
                Kind = "armor"
            }
        };

        ExpectPublishEnchantGlowWithoutAppearanceLog();
        Assert.DoesNotThrow(() => inventory.ReplaceFromServer(rows, 1));
        DrainMainThreadDispatcher(dispatcher);
        yield return null;

        Assert.AreEqual(1, equipped);
        Assert.IsNotNull(equippedItem);
        Assert.AreEqual(DarkCrystalRobeId, equippedItem.ItemId);

        Object.DestroyImmediate(invGo);
        Object.DestroyImmediate(dispatcherGo);
        Object.DestroyImmediate(busGo);
    }

    /// <summary>EditMode does not tick <see cref="UnityMainThreadDispatcher.Update"/>; drain the queue after Enqueue.</summary>
    static void DrainMainThreadDispatcher(UnityMainThreadDispatcher dispatcher)
    {
        MethodInfo update = typeof(UnityMainThreadDispatcher).GetMethod(
            "Update",
            BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
        Assert.IsNotNull(update);
        update.Invoke(dispatcher, null);
    }

    static void ExpectPublishEnchantGlowWithoutAppearanceLog()
    {
        LogAssert.Expect(
            LogType.Error,
            new System.Text.RegularExpressions.Regex(
                "equipped items have no local appearance; enchant glow was not applied"));
    }

    static void SetItemSurfaceReady(InventoryWindow window, bool ready)
    {
        FieldInfo field = typeof(InventoryWindow).GetField(
            "_itemSurfaceReady",
            BindingFlags.Instance | BindingFlags.NonPublic);
        Assert.IsNotNull(field);
        field.SetValue(window, ready);
    }

    sealed class ThrowingInventoryWindowForTests : InventoryWindow
    {
        public override void RebindFromModel()
        {
            throw new System.InvalidOperationException("test rebind failure");
        }
    }
}