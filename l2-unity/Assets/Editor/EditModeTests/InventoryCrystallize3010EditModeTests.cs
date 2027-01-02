using System.Collections.Generic;
using System.Reflection;
using Fineage.Net.Contract;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.UIElements;

/// <summary>#3010 inventory crystallize: eligibility, preview, sysmsg confirm text, zone packet.</summary>
public sealed class InventoryCrystallize3010EditModeTests
{
    const int BoneHelmetItemId = 45;
    const int BoneHelmetCrystalCount = 56;
    /// <summary>C-grade breastplate; Crystallize skill 1 covers D only (Interlude client still opens confirm).</summary>
    const int CGradeCrystallizableItemId = 357;

    static readonly BindingFlags AnyStatic = BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic;
    static readonly BindingFlags AnyInstance = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;

    SavedTableBindings _savedTables;
    SystemMessageTable _savedSystemMessages;

    sealed class RecordingZoneTransport : IZoneTransport
    {
        public readonly List<INetworkCommand> Commands = new List<INetworkCommand>();

        public bool Connected => true;
        public bool HasSession => true;
        public ZoneConnectionState ConnectionState => ZoneConnectionState.Connected;
        public int SessionObjectId => 0;
        public bool IsZoneLobbyActive => false;
        public PlayerInfoInterlude PlayerInfo { get; set; }

#pragma warning disable 0067
        public event System.Action OnDisconnected;
#pragma warning restore 0067

        public void BeginSession(string account, string password) { }
        public void BeginZoneLobbyRestartToCharacterSelect() { }
        public void NotifyZoneLobbyFrontEndReady() { }
        public void CloseZoneLobbyForRelogin() { }
        public void Disconnect() { }
        public void NotifyDisconnected() { }
        public void ReleaseSessionHost() { }
        public void SendMove(Vector3 fromUnity, Vector3 toUnity) { }

        public bool TrySendGameCommand(INetworkCommand command)
        {
            if (command == null)
                return false;
            Commands.Add(command);
            return true;
        }
    }

    [SetUp]
    public void SetUp()
    {
        _savedTables = SavedTableBindings.Capture();
        _savedSystemMessages = TablePacketServices.SystemMessages;
        BootstrapItemTables();
        BootstrapSystemMessages();
    }

    [TearDown]
    public void TearDown()
    {
        ZoneCommands.Unbind();
        SkillListWindow.EditModeResetSingletonForTests();
        _savedTables.Restore();
        if (_savedSystemMessages != null)
            TablePacketServices.Bind(systemMessages: _savedSystemMessages);
    }

    [Test]
    public void Native_InventoryWnd_uxml_authors_CrystallizeButton()
    {
        VisualTreeAsset uxml = Resources.Load<VisualTreeAsset>("Data/UI/_Elements/Game/Inventory/InventoryWindow");
        Assert.IsNotNull(uxml);
        VisualElement root = uxml.Instantiate().Q("InventoryWnd");
        Assert.IsNotNull(root.Q<UnityEngine.UIElements.Button>("CrystallizeButton"));
        Assert.IsNotNull(root.Q("CrystallizeButton").Q("ButtonBg"));
    }

    [Test]
    public void Skill_gate_follows_item_grade()
    {
        Assert.False(InterludeCrystallizeRules.SkillAllowsGrade(ItemGrade.none, 5));
        Assert.True(InterludeCrystallizeRules.SkillAllowsGrade(ItemGrade.d, 1));
        Assert.False(InterludeCrystallizeRules.SkillAllowsGrade(ItemGrade.c, 1));
        Assert.True(InterludeCrystallizeRules.SkillAllowsGrade(ItemGrade.s, 5));
    }

    [Test]
    public void Bone_helmet_preview_matches_Interlude_export()
    {
        Assert.True(InterludeCrystallizeRules.IsCrystallizableItem(BoneHelmetItemId));
        Assert.True(
            InterludeCrystallizeRules.TryBuildCrystalPreview(
                BoneHelmetItemId,
                0,
                out int crystalItemId,
                out int crystalCount));
        Assert.AreEqual(1458, crystalItemId);
        Assert.AreEqual(BoneHelmetCrystalCount, crystalCount);
    }

    [Test]
    public void Confirmation_sysmsg_336_fills_item_name()
    {
        string filled = InterludeSystemMsgFormat.Format(336, "Bone Helmet");
        StringAssert.Contains("Bone Helmet", filled);
        StringAssert.Contains("crystalize", filled.ToLowerInvariant());
    }

    [Test]
    public void CrystallizeItem_sends_RequestCrystallizeItemCommand_on_wire()
    {
        var transport = new RecordingZoneTransport();
        ZoneCommands.Bind(transport);

        GameObject go = new GameObject("inv3010");
        PlayerInventory inventory = go.AddComponent<PlayerInventory>();

        const int objectId = 9001;
        inventory.ReplaceFromServer(
            new List<CharacterInventory.Row>
            {
                new CharacterInventory.Row
                {
                    ObjectId = objectId,
                    ItemId = BoneHelmetItemId,
                    Count = 1,
                    EnchantLevel = 0,
                    EquippedSlot = -1,
                    Kind = "armor"
                }
            },
            1);

        inventory.CrystallizeItem(objectId, 1);

        Assert.AreEqual(1, transport.Commands.Count);
        RequestCrystallizeItemCommand cmd = transport.Commands[0] as RequestCrystallizeItemCommand;
        Assert.IsNotNull(cmd);
        Assert.AreEqual(objectId, cmd.ObjectId);
        Assert.AreEqual(1, cmd.Count);

        byte[] payload = NetCodec.EncodeCrystallizeItemRequest(
            new CrystallizeItemRequestMsg { ObjectId = objectId, Count = 1 });
        CrystallizeItemRequestMsg decoded = NetCodec.DecodeCrystallizeItemRequest(payload);
        Assert.AreEqual(objectId, decoded.ObjectId);
        Assert.AreEqual(1, decoded.Count);
        Assert.AreEqual(NetOpcode.RequestCrystallizeItem, 0x03E5);

        Object.DestroyImmediate(go);
    }

    [Test]
    public void Without_crystallize_skill_eligibility_fails_for_armor()
    {
        BindSkillList(skill248Level: 0);
        InventorySlot slot = MakeSlot(BoneHelmetItemId);
        Assert.False(InterludeCrystallizeRules.CanCrystallizeSlot(slot));
    }

    [Test]
    public void D_grade_armor_with_skill_level_1_is_eligible()
    {
        BindSkillList(skill248Level: 1);
        InventorySlot slot = MakeSlot(BoneHelmetItemId);
        Assert.True(InterludeCrystallizeRules.CanCrystallizeSlot(slot));
    }

    [Test]
    public void Interlude_drop_gate_accepts_c_grade_before_zone_grade_check()
    {
        BindSkillList(skill248Level: 1);
        Assert.True(InterludeCrystallizeRules.IsCrystallizableItem(CGradeCrystallizableItemId));
        InventorySlot slot = MakeSlot(CGradeCrystallizableItemId);
        Assert.True(InterludeCrystallizeRules.AcceptsCrystallizeDrop(slot));
        Assert.False(InterludeCrystallizeRules.CanCrystallizeSlot(slot));
    }

    [Test]
    public void Quest_items_are_rejected_for_crystallize_drop()
    {
        BindSkillList(skill248Level: 5);
        InventorySlot slot = MakeSlot(BoneHelmetItemId, ItemCategory.Quest);
        Assert.False(InterludeCrystallizeRules.AcceptsCrystallizeDrop(slot));
    }

    static InventorySlot MakeSlot(int itemId, ItemCategory category = ItemCategory.Item)
    {
        var host = new UnityEngine.UIElements.VisualElement();
        var slot = new InventorySlot(0, host, SlotType.Inventory);
        ItemInstance item = new ItemInstance(42, itemId, ItemLocation.Inventory,
            0, 1, category, false, ItemSlot.none, 0, -1);
        slot.AssignItemAtIndexImage(item, 0);
        return slot;
    }

    static void BindSkillList(int skill248Level)
    {
        var listGo = new GameObject("SkillList3010");
        SkillListWindow list = listGo.AddComponent<SkillListWindow>();
        SkillListWindow.EditModeAdoptSingletonForTests(list);
        SkillLearnPacketServices.Bind(skillList: list);
        list.EditorTestClaimSingletonForTests();
        var dict = new Dictionary<int, SkillInstance>();
        if (skill248Level > 0)
        {
            dict[InterludeCrystallizeRules.CrystallizeSkillId] = new SkillInstance(
                InterludeCrystallizeRules.CrystallizeSkillId,
                skill248Level,
                pPassive: true,
                pDisabled: false);
        }

        FieldInfo allSkillsField = typeof(SkillListWindow).GetField("_allSkills", AnyInstance);
        Assert.IsNotNull(allSkillsField);
        allSkillsField.SetValue(list, dict);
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

    static void BootstrapSystemMessages()
    {
        var table = new SystemMessageTable();
        table.Initialize();
        TablePacketServices.Bind(systemMessages: table);
    }

    /// <summary>Read/restore injected slots without <see cref="ItemTable.Instance"/> fallback logs.</summary>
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
}