using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using Fineage.Net.Contract;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.UIElements;

/// <summary>
/// #3003: PetWnd inventory tab — grid preservation, pending command gate, drag rules, quantity dialog, codec.
/// </summary>
public sealed class PetWindowInventory3003EditModeTests
{
    IPanel _panel;
    PanelSettings _panelSettings;
    GameObject _hostGo;
    PetWindow _window;

    [SetUp]
    public void SetUp()
    {
        InterludeWindowLayout.ResetForEditModeTests();
        PetWindowPacketServices.SentItemCommands.Clear();
        PetWindowPacketServices.ItemCommandTransport = msg => true;
        PetInventoryCommandGate.ReleaseAll();
        UiAudio.PlayUISound = _ => { };
    }

    [TearDown]
    public void TearDown()
    {
        PetWindowPacketServices.ItemCommandTransport = null;
        PetWindowPacketServices.Bind(null);
        PetWindowPacketServices.SentItemCommands.Clear();
        PetInventoryCommandGate.ReleaseAll();
        if (_hostGo != null)
            UnityEngine.Object.DestroyImmediate(_hostGo);
        _hostGo = null;
        _window = null;
        if (_panel != null)
        {
            _panel.visualTree.Clear();
            (_panel as IDisposable)?.Dispose();
            _panel = null;
        }
        if (_panelSettings != null)
        {
            UnityEngine.Object.DestroyImmediate(_panelSettings);
            _panelSettings = null;
        }
    }

    [Test]
    public void PetInvenWnd_keeps_twelve_il_cells_after_repeated_ApplyInventory()
    {
        BuildLivePetWindow();
        VisualElement grid = _panel.visualTree.Q<VisualElement>("PetInvenWnd");
        Assert.IsNotNull(grid);

        FieldInfo slotsField = typeof(PetWindow).GetField(
            "_inventorySlots", BindingFlags.Instance | BindingFlags.NonPublic);
        Assert.IsNotNull(slotsField);
        PetInventorySlot[] firstSlots = null;

        for (int pass = 0; pass < 2; pass++)
        {
            ApplySampleInventory(2);
            for (int i = 0; i < PetInventoryConstants.VisibleSlotCount; i++)
            {
                Assert.IsNotNull(grid.Q<VisualElement>(InterludeItemGrid.CellName(i)),
                    "il-cell-" + i + " must survive ApplyInventory pass " + pass);
            }

            var slots = (PetInventorySlot[])slotsField.GetValue(_window);
            Assert.IsNotNull(slots);
            Assert.AreEqual(PetInventoryConstants.VisibleSlotCount, slots.Length);
            if (pass == 0)
                firstSlots = slots;
            else
                Assert.AreSame(firstSlots, slots, "slot instances must not be recreated on repaint");
        }
    }

    [Test]
    public void Double_click_use_sends_UseItem_only_once_while_pending()
    {
        BuildLivePetWindow();
        StubActivePetOnWindow();

        Assert.IsTrue(PetWindowPacketServices.TrySendItemCommand(SummonCommandKind.UseItem, 9001, 1));
        Assert.AreEqual(1, PetWindowPacketServices.SentItemCommands.Count);
        Assert.IsFalse(PetWindowPacketServices.TrySendItemCommand(SummonCommandKind.UseItem, 9001, 1));
        Assert.AreEqual(1, PetWindowPacketServices.SentItemCommands.Count);

        PetInventoryCommandGate.Release(9001);
        Assert.IsTrue(PetWindowPacketServices.TrySendItemCommand(SummonCommandKind.UseItem, 9001, 1));
        Assert.AreEqual(2, PetWindowPacketServices.SentItemCommands.Count);
    }

    [Test]
    public void Drag_rules_map_bag_to_pet_and_pet_to_bag()
    {
        Assert.IsTrue(PetInventoryDragRules.TryResolveGiveFromBag(
            SlotType.Inventory, SlotType.PetInventory, out SummonCommandKind give));
        Assert.AreEqual(SummonCommandKind.GiveItem, give);

        Assert.IsFalse(PetInventoryDragRules.TryResolveGiveFromBag(
            SlotType.PetInventory, SlotType.Inventory, out _));

        Assert.IsTrue(PetInventoryDragRules.TryResolveTakeToBag(
            SlotType.PetInventory, SlotType.Inventory, out SummonCommandKind take));
        Assert.AreEqual(SummonCommandKind.TakeItem, take);
    }

    [Test]
    public void SummonCommand_codec_roundtrip_kinds_9_to_11_with_count_gt_one()
    {
        foreach (SummonCommandKind kind in new[]
                 {
                     SummonCommandKind.GiveItem,
                     SummonCommandKind.TakeItem,
                     SummonCommandKind.UseItem
                 })
        {
            var msg = new SummonCommandNetMsg
            {
                Kind = kind,
                ItemObjectId = 4242,
                Count = 17,
                TargetObjectId = 1,
                SkillId = 2,
                X = 3,
                Y = 4,
                Z = 5,
                Forced = true
            };
            byte[] wire = NetCodec.EncodeSummonCommand(msg);
            SummonCommandNetMsg back = NetCodec.DecodeSummonCommand(wire);
            Assert.AreEqual(kind, back.Kind);
            Assert.AreEqual(4242, back.ItemObjectId);
            Assert.AreEqual(17, back.Count);
        }
    }

    [Test]
    public void Quantity_dialog_cancel_sends_nothing()
    {
        BuildLivePetWindow();
        StubActivePetOnWindow();
        int before = PetWindowPacketServices.SentItemCommands.Count;
        InvokePrivate(_window, "OnGiveCountCancelled", DialogBoxIds.PetGiveItemCount);
        Assert.AreEqual(before, PetWindowPacketServices.SentItemCommands.Count);
    }

    [Test]
    public void Zero_or_excess_transfer_counts_are_rejected()
    {
        Assert.IsFalse(PetInventoryGiveValidation.TryValidateTransferCount(0, 10, out _));
        Assert.IsFalse(PetInventoryGiveValidation.TryValidateTransferCount(11, 10, out _));
        Assert.IsTrue(PetInventoryGiveValidation.TryValidateTransferCount(5, 10, out int accepted));
        Assert.AreEqual(5, accepted);
    }

    [Test]
    public void SummonGone_while_quantity_dialog_open_closes_dialog_and_sends_nothing()
    {
        BuildLivePetWindow();
        StubActivePetOnWindow();
        SetPrivate(_window, "_pendingGiveBagObjectId", 12345);

        DialogBoxWindow dialog = DialogBoxPacketServices.Ensure();
        if (!dialog.IsWindowBuilt)
            dialog.AddWindow(_panel.visualTree);

        dialog.ShowNumberPad(
            DialogBoxIds.PetGiveItemCount,
            5,
            "How many?",
            (_, __) => PetWindowPacketServices.TrySendItemCommand(SummonCommandKind.GiveItem, 1, 1),
            _ => { });
        Assert.IsTrue(dialog.IsShowing(DialogBoxIds.PetGiveItemCount));

        int before = PetWindowPacketServices.SentItemCommands.Count;
        PetWindowPacketServices.ApplySummonGone(new SummonGoneNetMsg { ObjectId = 1, Kind = SummonKindNet.Pet });
        Assert.IsFalse(dialog.IsShowing(DialogBoxIds.PetGiveItemCount));
        Assert.AreEqual(before, PetWindowPacketServices.SentItemCommands.Count);
    }

    [Test]
    public void Server_refusal_system_message_unlocks_pending_item()
    {
        PetInventoryCommandGate.TryBegin(7777, 0f);
        Assert.IsTrue(PetInventoryCommandGate.IsPending(7777));
        PetWindowPacketServices.OnSystemMessageDisplayed();
        Assert.IsFalse(PetInventoryCommandGate.IsPending(7777));
    }

    [Test]
    public void Quantity_confirm_with_invalid_count_sends_nothing()
    {
        BuildLivePetWindow();
        StubActivePetOnWindow();
        SetPrivate(_window, "_pendingGiveBagObjectId", 999);
        int before = PetWindowPacketServices.SentItemCommands.Count;
        InvokePrivate(_window, "OnGiveCountConfirmed", DialogBoxIds.PetGiveItemCount, 0);
        InvokePrivate(_window, "OnGiveCountConfirmed", DialogBoxIds.PetGiveItemCount, 100);
        Assert.AreEqual(before, PetWindowPacketServices.SentItemCommands.Count);
    }

    void BuildLivePetWindow()
    {
        Type panelType = typeof(IPanel).Assembly.GetType("UnityEngine.UIElements.Panel");
        MethodInfo createEditorPanel = panelType.GetMethod("CreateEditorPanel",
            BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic);

        _panelSettings = ScriptableObject.CreateInstance<PanelSettings>();
        ThemeStyleSheet theme = AssetDatabase.LoadAssetAtPath<ThemeStyleSheet>(
            "Assets/Resources/Unity/UI Toolkit/UnityDefaultRuntimeTheme.tss");
        _panelSettings.themeStyleSheet = theme;
        _panel = (IPanel)createEditorPanel.Invoke(null, new object[] { _panelSettings });
        _panel.visualTree.style.width = 1024f;
        _panel.visualTree.style.height = 768f;

        StyleSheet sheet = AssetDatabase.LoadAssetAtPath<StyleSheet>("Assets/Resources/Data/UI/_Elements/L2StyleSheet.uss");
        if (sheet != null && !_panel.visualTree.styleSheets.Contains(sheet))
            _panel.visualTree.styleSheets.Add(sheet);

        _hostGo = new GameObject("PetInventory3003Host");
        _window = _hostGo.AddComponent<PetWindow>();
        PetWindowPacketServices.Bind(_window);

        var sysStrings = new SysStringTable();
        sysStrings.Initialize();
        TablePacketServices.Bind(sysStrings: sysStrings);

        MethodInfo loadAssets = typeof(PetWindow).GetMethod("LoadAssets", BindingFlags.Instance | BindingFlags.NonPublic);
        MethodInfo buildWindow = typeof(PetWindow).GetMethod("BuildWindow", BindingFlags.Instance | BindingFlags.NonPublic);
        loadAssets.Invoke(_window, null);
        var routine = (IEnumerator)buildWindow.Invoke(_window, new object[] { _panel.visualTree });
        while (routine != null && routine.MoveNext()) { }
    }

    void StubActivePetOnWindow()
    {
        _window.ApplyInfo(new SummonInfoNetMsg
        {
            ObjectId = 1,
            Kind = SummonKindNet.Pet,
            NpcId = 12077,
            Name = "Wolf",
            Level = 10,
            Hp = 1,
            MaxHp = 1,
            Mp = 1,
            MaxMp = 1
        });
        _window.ShowForTalk();
    }

    void ApplySampleInventory(int itemCount)
    {
        var items = new PetItemNet[itemCount];
        for (int i = 0; i < itemCount; i++)
        {
            items[i] = new PetItemNet
            {
                ObjectId = 5000 + i,
                ItemId = 57,
                Count = 1,
                Equipped = i == 0
            };
        }

        _window.ApplyInventory(new PetInventoryNetMsg { PetObjectId = 1, Items = items });
    }

    static void InvokePrivate(object target, string method, params object[] args)
    {
        MethodInfo m = target.GetType().GetMethod(method, BindingFlags.Instance | BindingFlags.NonPublic);
        Assert.IsNotNull(m, method + " not found");
        m.Invoke(target, args);
    }

    static void SetPrivate(object target, string field, object value)
    {
        FieldInfo f = target.GetType().GetField(field, BindingFlags.Instance | BindingFlags.NonPublic);
        Assert.IsNotNull(f, field + " not found");
        f.SetValue(target, value);
    }
}