using System.Collections.Generic;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.UIElements;

/// <summary>
/// Behavioural regression tests for playtest 2026-12-18 UI & combat fixes:
/// #2462 (InventoryWnd Henna 2 vs 3 slots), #2460 (AbnormalStatusWnd hide when empty),
/// and #2458 (TargetManager.EnsureTarget preserves server level-diff name colour).
/// </summary>
public sealed class PlaytestUiParity2461EditModeTests
{
    [Test]
    public void Henna_slots_show_two_before_second_class_and_three_after()
    {
        Assert.AreEqual(2, InterludeHennaSlots.MaxSlotsForClass((int)ClassId.FIGHTER));
        Assert.AreEqual(2, InterludeHennaSlots.MaxSlotsForClass((int)ClassId.WARRIOR));
        Assert.AreEqual(2, InterludeHennaSlots.MaxSlotsForClass((int)ClassId.ORC_FIGHTER));
        Assert.AreEqual(2, InterludeHennaSlots.MaxSlotsForClass((int)ClassId.ORC_MONK));

        Assert.AreEqual(3, InterludeHennaSlots.MaxSlotsForClass((int)ClassId.GLADIATOR));
        Assert.AreEqual(3, InterludeHennaSlots.MaxSlotsForClass((int)ClassId.TYRANT));
        Assert.AreEqual(3, InterludeHennaSlots.MaxSlotsForClass((int)ClassId.DUELIST));
        Assert.AreEqual(3, InterludeHennaSlots.MaxSlotsForClass((int)ClassId.GRAND_KHAVATARI));

        var root = new VisualElement();
        var h1 = new VisualElement { name = "Henna1" };
        var h2 = new VisualElement { name = "Henna2" };
        var h3 = new VisualElement { name = "Henna3" };
        root.Add(h1);
        root.Add(h2);
        root.Add(h3);

        InterludeHennaSlots.ApplySlotVisibility(root, (int)ClassId.ORC_FIGHTER);
        Assert.AreEqual(DisplayStyle.Flex, h1.style.display.value);
        Assert.AreEqual(DisplayStyle.Flex, h2.style.display.value);
        Assert.AreEqual(DisplayStyle.None, h3.style.display.value);

        InterludeHennaSlots.ApplySlotVisibility(root, (int)ClassId.TYRANT);
        Assert.AreEqual(DisplayStyle.Flex, h3.style.display.value);
    }

    [Test]
    public void BufferPanel_hides_root_and_drag_handle_when_zero_buffs_and_shows_when_non_empty()
    {
        var go = new GameObject("BufferPanelTest");
        try
        {
            var panel = go.AddComponent<BufferPanel>();
            var windowEle = new VisualElement { name = "AbnormalStatusWnd" };
            var content = new VisualElement { name = "content" };
            windowEle.Add(content);

            // Bind the production Interlude skillgrp the same way other EditMode tests do; without it
            // DataCell.SetIcon logs "[Buffer] skillgrp missing" and the test fails on the unhandled error.
            EditModeSkillgrp.Bind();

            // Mirror the original SkillTray.uxml cell: SlotBuffer template (with SlotBg) and
            // TextBuffer template (LabelText / LabelTextShadow), so the tray icon path runs as in game.
            var slotEle = new VisualElement { name = "SlotBuffer1" };
            var bgContainer = new VisualElement { name = "BgContainer" };
            bgContainer.Add(new VisualElement { name = "SlotBg" });
            slotEle.Add(bgContainer);
            var labelEle = new VisualElement { name = "LabelBuffer1" };
            labelEle.Add(new Label { name = "LabelTextShadow" });
            labelEle.Add(new Label { name = "LabelText" });
            var borderEle = new VisualElement { name = "border1" };
            content.Add(borderEle);
            borderEle.Add(slotEle);
            borderEle.Add(labelEle);

            var dict = new Dictionary<int, DataCell>
            {
                [1] = new DataCell(-1, slotEle, labelEle, borderEle, 1)
            };

            SetPrivateField(panel, "_windowEle", windowEle);
            panel._content = content;
            SetPrivateField(panel, "_dictElement", dict);
            SetPrivateField(panel, "_filterData", new FilterData(dict));

            // 0 buffs -> whole window hidden (including left drag handle)
            panel.SyncVisibility();
            Assert.AreEqual(DisplayStyle.None, windowEle.style.display.value);

            // >=1 buff -> window shown
            panel.AddDataCell(1204, 1);
            Assert.AreEqual(DisplayStyle.Flex, windowEle.style.display.value);

            // back to 0 buffs -> whole window hidden again
            panel.DeleteDataCell(1204, 0);
            Assert.AreEqual(DisplayStyle.None, windowEle.style.display.value);
        }
        finally
        {
            Object.DestroyImmediate(go);
        }
    }

    [Test]
    public void EnsureTarget_preserves_existing_server_target_color_on_same_mob()
    {
        var tmGo = new GameObject("TargetManagerTest");
        var mobGo = new GameObject("MobTargetTest");
        var otherMobGo = new GameObject("OtherMobTargetTest");
        var playerGo = new GameObject("LocalPlayerTargetTest");
        try
        {
            var tm = tmGo.AddComponent<TargetManager>();
            var player = playerGo.AddComponent<PlayerEntity>();
            player.Identity = new EntityIdentity { Id = 100 };
            DomainPacketServices.Bind(localPlayer: player);

            var mob = mobGo.AddComponent<MonsterEntity>();
            mob.Identity = new EntityIdentity { Id = 2001, Name = "Keltir" };

            var otherMob = otherMobGo.AddComponent<MonsterEntity>();
            otherMob.Identity = new EntityIdentity { Id = 2002, Name = "Wolf" };

            // Server MyTargetSelected assigns level-diff colour
            tm.SetTarget(new ObjectData(mobGo), "#ff9900");
            Assert.AreEqual("#ff9900", tm.Target.HexColor);

            // Local Attack packet enters NewAttackIntention -> EnsureTarget must NOT reset colour to #ffffff
            tm.EnsureTarget(new ObjectData(mobGo), "#ffffff");
            Assert.AreEqual("#ff9900", tm.Target.HexColor);

            // Selecting a different mob updates target
            tm.EnsureTarget(new ObjectData(otherMobGo), "#ffffff");
            Assert.AreEqual(2002, tm.Target.Identity.Id);
            Assert.AreEqual("#ffffff", tm.Target.HexColor);
        }
        finally
        {
            Object.DestroyImmediate(tmGo);
            Object.DestroyImmediate(mobGo);
            Object.DestroyImmediate(otherMobGo);
            Object.DestroyImmediate(playerGo);
        }
    }

    static void SetPrivateField(object target, string fieldName, object value)
    {
        var type = target.GetType();
        while (type != null)
        {
            var f = type.GetField(fieldName, BindingFlags.Instance | BindingFlags.NonPublic);
            if (f != null)
            {
                f.SetValue(target, value);
                return;
            }
            type = type.BaseType;
        }
        Assert.Fail($"Field '{fieldName}' not found on {target.GetType().Name}");
    }
}
