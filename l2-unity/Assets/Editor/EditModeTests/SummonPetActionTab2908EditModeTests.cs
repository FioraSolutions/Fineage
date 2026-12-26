using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using Fineage.Net.Contract;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.UIElements;

/// <summary>
/// #2908 Part 2: Pet & Servitor Action tab (PetWnd.PetActionWnd / SummonedWnd.SummonedActionWnd).
/// Verifies exact Interlude actionname-e.dat IDs for Pet vs Servitor (including template-bound special actions),
/// icon/tooltip loading from actionname-e (not Skillgrp), real UI panel picking + clicking through DragManipulator,
/// clearing on death/unsummon/character change, restoring on relog, and safe no-op shortcuts with no summon out.
/// </summary>
public sealed class SummonPetActionTab2908EditModeTests
{
    private const int WolfNpcId = 12077;
    private const int WindHatchlingNpcId = 12311;
    private const int ShadowNpcId = 14479;
    private const int SilhouetteNpcId = 14528;
    private const int QueenOfCatNpcId = 14251;

    private IPanel _panel;
    private PanelSettings _panelSettings;
    private GameObject _hostGo;
    private PetWindow _window;
    private InterludeActionAvailabilityService _availability;
    private readonly List<(int actionId, bool ctrl, bool shift)> _sentActions = new();
    private Action<string> _prevUiAudio;
    private SysStringTable _prevSysStrings;
    private bool _sysStringsBound;
    private L2ToolTip _prevToolTip;

    [SetUp]
    public void SetUp()
    {
        InterludeWindowLayout.ResetForEditModeTests();
        _availability = new InterludeActionAvailabilityService();
        ActionAvailabilityPacketServices.Bind(_availability);
        _sentActions.Clear();
        InterludeRequestActionUse.SendTransport = (id, ctrl, shift) =>
        {
            _sentActions.Add((id, ctrl, shift));
            return true;
        };
        System.Runtime.CompilerServices.RuntimeHelpers.RunClassConstructor(typeof(AudioPacketServices).TypeHandle);
        _prevUiAudio = UiAudio.PlayUISound;
        UiAudio.PlayUISound = _ => { };
        LogAssert.ignoreFailingMessages = false;
    }

    [TearDown]
    public void TearDown()
    {
        InterludeRequestActionUse.SendTransport = null;
        UiAudio.PlayUISound = _ => { };
        if (_window != null)
            _window.Reset();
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
        _availability?.Reset();
        ActionAvailabilityPacketServices.Unbind();
        PetWindowPacketServices.Bind(null);
        UiAudio.PlayUISound = _prevUiAudio;
        if (_sysStringsBound)
        {
            SetSysStringsBinding(_prevSysStrings);
            _sysStringsBound = false;
        }
        if (_prevToolTipBound)
        {
            SetToolTipBinding(_prevToolTip);
            _prevToolTipBound = false;
        }
    }

    private bool _prevToolTipBound;

    /// <summary>TablePacketServices.Bind ignores null, so restore the previous SysStringTable binding directly.</summary>
    private static void SetSysStringsBinding(SysStringTable value)
    {
        FieldInfo f = typeof(TablePacketServices).GetField("_sysStrings", BindingFlags.Static | BindingFlags.NonPublic);
        Assert.IsNotNull(f, "TablePacketServices._sysStrings not found");
        f.SetValue(null, value);
    }

    private static void SetToolTipBinding(L2ToolTip value)
    {
        FieldInfo f = typeof(HudCorePacketServices).GetField("_toolTip", BindingFlags.Static | BindingFlags.NonPublic);
        Assert.IsNotNull(f, "HudCorePacketServices._toolTip not found");
        f.SetValue(null, value);
    }

    [Test]
    public void Pet_Wolf_resolves_exact_Interlude_category4_standing_actions()
    {
        SummonInfoNetMsg wolf = MakeSummon(1001, SummonKindNet.Pet, WolfNpcId, "Wolf", 25);
        _availability.NoteSummon((byte)wolf.Kind, wolf.NpcId, wolf.Dead, mountable: false);

        int[] ids = PetWindow.ResolveActions(wolf, _availability).Select(e => e.Id).ToArray();
        CollectionAssert.AreEqual(new[] { 15, 16, 17, 18, 19, 54 }, ids,
            "Pet Wolf must expose exact Interlude category 4 standing actions (Follow/Stay=15, Attack=16, Stop=17, Pickup=18, Unsummon=19, Move=54)");
    }

    [Test]
    public void Pet_WindHatchling_includes_only_its_own_template_special_actions()
    {
        SummonInfoNetMsg hatchling = MakeSummon(1002, SummonKindNet.Pet, WindHatchlingNpcId, "Hatchling of Wind", 35);
        _availability.NoteSummon((byte)hatchling.Kind, hatchling.NpcId, hatchling.Dead, mountable: false);

        List<InterludeActionCatalog.Entry> actions = PetWindow.ResolveActions(hatchling, _availability);
        int[] ids = actions.Select(e => e.Id).ToArray();
        CollectionAssert.AreEqual(new[] { 15, 16, 17, 18, 19, 54, 1003, 1004 }, ids,
            "Hatchling of Wind (12311) must expose standing pet actions + Wild Stun (1003) & Wild Defense (1004)");
        CollectionAssert.DoesNotContain(ids, 1005, "Star Hatchling Bright Burst (1005) must not appear for Wind Hatchling");
        CollectionAssert.DoesNotContain(ids, 1006, "Star Hatchling Bright Heal (1006) must not appear for Wind Hatchling");
        CollectionAssert.DoesNotContain(ids, 21, "Servitor actions must not appear for a Pet");

        foreach (InterludeActionCatalog.Entry entry in actions)
        {
            Assert.IsTrue(InterludeActionIcons.TryResolveResourcesPath(entry.Id, out string resPath),
                "Action " + entry.Id + " icon must resolve from actionname-e stem");
            Assert.IsNotNull(Resources.Load<Texture2D>(resPath),
                "Action " + entry.Id + " texture must exist at " + resPath);
            Assert.IsFalse(string.IsNullOrEmpty(entry.CmdName), "Action " + entry.Id + " must have CmdName from actionname-e");
            Assert.IsFalse(string.IsNullOrEmpty(entry.Description), "Action " + entry.Id + " must have Description from actionname-e");
        }
    }

    [Test]
    public void Servitor_Shadow_resolves_exact_Interlude_category5_actions_without_placeholder_or_other_servitor_skills()
    {
        SummonInfoNetMsg shadow = MakeSummon(2001, SummonKindNet.Servitor, ShadowNpcId, "Shadow", 50);
        _availability.NoteSummon((byte)shadow.Kind, shadow.NpcId, shadow.Dead);

        int[] ids = PetWindow.ResolveActions(shadow, _availability).Select(e => e.Id).ToArray();
        CollectionAssert.AreEqual(new[] { 21, 22, 23, 52, 53 }, ids,
            "Shadow (14479) must expose exact Interlude category 5 actions (Follow/Stay=21, Attack=22, Stop=23, Unsummon=52, Move=53); 1025/1026 are placeholder category2={20001} in retail actionname-e.dat");
        CollectionAssert.DoesNotContain(ids, 15, "Pet action 15 must not appear for Servitor");
        CollectionAssert.DoesNotContain(ids, 47, "Silhouette Steal Blood (47) must not appear for Shadow");
        CollectionAssert.DoesNotContain(ids, 1007, "Queen of Cat Blessing (1007) must not appear for Shadow");
        CollectionAssert.DoesNotContain(ids, 1025, "Placeholder 1025 (category2={20001}) must not appear for Shadow");
        CollectionAssert.DoesNotContain(ids, 1026, "Placeholder 1026 (category2={20001}) must not appear for Shadow");
    }

    [Test]
    public void Other_servitors_expose_only_their_own_template_special_actions()
    {
        SummonInfoNetMsg silhouette = MakeSummon(2002, SummonKindNet.Servitor, SilhouetteNpcId, "Silhouette", 50);
        _availability.NoteSummon((byte)silhouette.Kind, silhouette.NpcId, silhouette.Dead);
        int[] silhouetteIds = PetWindow.ResolveActions(silhouette, _availability).Select(e => e.Id).ToArray();
        CollectionAssert.AreEqual(new[] { 21, 22, 23, 47, 52, 53 }, silhouetteIds,
            "Silhouette (14528) must expose standing servitor actions + Steal Blood (47)");

        SummonInfoNetMsg queen = MakeSummon(2003, SummonKindNet.Servitor, QueenOfCatNpcId, "Queen of Cat", 56);
        _availability.NoteSummon((byte)queen.Kind, queen.NpcId, queen.Dead);
        int[] queenIds = PetWindow.ResolveActions(queen, _availability).Select(e => e.Id).ToArray();
        CollectionAssert.AreEqual(new[] { 21, 22, 23, 52, 53, 1007, 1008, 1009 }, queenIds,
            "Queen of Cat (14251) must expose standing servitor actions + Blessing/Gift/Cure of Queen (1007..1009)");
        CollectionAssert.DoesNotContain(queenIds, 47, "Silhouette Steal Blood (47) must not leak to Queen of Cat");
        CollectionAssert.DoesNotContain(queenIds, 1010, "Seraphim Blessing (1010) must not leak to Queen of Cat");
    }

    [Test]
    public void Servitor_Action_tab_real_UI_pick_and_click_dispatches_RequestActionUse_through_DragManipulator()
    {
        BuildLivePetWindow();

        SummonInfoNetMsg silhouette = MakeSummon(3001, SummonKindNet.Servitor, SilhouetteNpcId, "Silhouette", 50);
        _availability.NoteSummon((byte)silhouette.Kind, silhouette.NpcId, silhouette.Dead);
        _window.ApplyInfo(silhouette);
        _window.ShowForTalk();
        ForceLayout();

        VisualElement servitorPlate = _panel.visualTree.Q<VisualElement>("SummonedWnd");
        Assert.IsNotNull(servitorPlate, "SummonedWnd plate missing");
        Button actionTab = servitorPlate.Q<Button>("TabCtrl_SummonedWnd_Action");
        Assert.IsNotNull(actionTab, "TabCtrl_SummonedWnd_Action missing");

        ClickThroughPanelPick(actionTab, "SummonedWnd Action tab button");
        ForceLayout();

        VisualElement actionPage = servitorPlate.Q<VisualElement>("SummonedWnd_Action");
        Assert.AreEqual(DisplayStyle.Flex, actionPage.style.display.value, "Action tab page must become visible after clicking Action tab");

        VisualElement grid = servitorPlate.Q<VisualElement>("SummonedActionWnd");
        Assert.IsNotNull(grid, "SummonedActionWnd grid missing");
        Assert.AreEqual(12, grid.childCount, "InterludeItemGrid 6x2 (12 cells) must be preserved");

        int[] expected = { 21, 22, 23, 47, 52, 53 };
        for (int i = 0; i < expected.Length; i++)
        {
            VisualElement cell = grid.Q<VisualElement>(InterludeItemGrid.CellName(i));
            Assert.IsNotNull(cell, "il-cell-" + i + " missing");
            Button btn = cell.Q<Button>("pet-action-" + expected[i]);
            Assert.IsNotNull(btn, "Expected action button " + expected[i] + " in il-cell-" + i);
            Assert.IsNotNull(btn.resolvedStyle.backgroundImage.texture,
                "Action button " + expected[i] + " must have a loaded icon texture");
            Assert.IsFalse(string.IsNullOrEmpty(btn.tooltip),
                "Action button " + expected[i] + " must carry tooltip from actionname-e.dat");
        }

        // Remaining cells must be empty
        for (int i = expected.Length; i < 12; i++)
        {
            VisualElement cell = grid.Q<VisualElement>(InterludeItemGrid.CellName(i));
            Assert.AreEqual(0, cell.childCount, "Unused cell il-cell-" + i + " must stay empty");
        }

        // Click Attack (22) and Steal Blood (47) through real panel picking + PointerDown/Up/Click
        Button attackBtn = grid.Q<Button>("pet-action-22");
        Button stealBloodBtn = grid.Q<Button>("pet-action-47");
        ClickThroughPanelPick(attackBtn, "Servitor Attack (22)");
        ClickThroughPanelPick(stealBloodBtn, "Silhouette Steal Blood (47)");

        CollectionAssert.AreEqual(new[] { 22, 47 }, _sentActions.Select(a => a.actionId).ToArray(),
            "Real UI clicks on SummonedActionWnd buttons must dispatch exact Interlude RequestActionUse action IDs");
    }

    [Test]
    public void Pet_Action_tab_real_UI_pick_and_click_dispatches_Pet_and_special_action_IDs()
    {
        BuildLivePetWindow();

        SummonInfoNetMsg hatchling = MakeSummon(3002, SummonKindNet.Pet, WindHatchlingNpcId, "Hatchling of Wind", 35);
        _availability.NoteSummon((byte)hatchling.Kind, hatchling.NpcId, hatchling.Dead, mountable: false);
        _window.ApplyInfo(hatchling);
        _window.ShowForTalk();
        ForceLayout();

        VisualElement petPlate = _panel.visualTree.Q<VisualElement>("PetWnd");
        Button actionTab = petPlate.Q<Button>("TabCtrl_PetWnd_Action");
        ClickThroughPanelPick(actionTab, "PetWnd Action tab button");
        ForceLayout();

        VisualElement grid = petPlate.Q<VisualElement>("PetActionWnd");
        Assert.IsNotNull(grid, "PetActionWnd grid missing");
        Assert.AreEqual(12, grid.childCount, "PetActionWnd 6x2 (12 cells) must be preserved");

        Button petAttack = grid.Q<Button>("pet-action-16");
        Button wildStun = grid.Q<Button>("pet-action-1003");
        Assert.IsNotNull(petAttack, "Pet Attack (16) button missing");
        Assert.IsNotNull(wildStun, "Wind Hatchling Wild Stun (1003) button missing");
        Assert.IsNotNull(petAttack.resolvedStyle.backgroundImage.texture, "Pet Attack icon missing");
        Assert.IsNotNull(wildStun.resolvedStyle.backgroundImage.texture, "Wild Stun icon missing");

        ClickThroughPanelPick(petAttack, "Pet Attack (16)");
        ClickThroughPanelPick(wildStun, "Wind Hatchling Wild Stun (1003)");

        CollectionAssert.AreEqual(new[] { 16, 1003 }, _sentActions.Select(a => a.actionId).ToArray());
    }

    [Test]
    public void Action_slots_clear_on_death_unsummon_and_character_change_and_restore_on_relog()
    {
        BuildLivePetWindow();

        // 1. Active Shadow
        SummonInfoNetMsg shadow = MakeSummon(4001, SummonKindNet.Servitor, ShadowNpcId, "Shadow", 50);
        _availability.NoteSummon((byte)shadow.Kind, shadow.NpcId, dead: false);
        _window.ApplyInfo(shadow);
        _window.ShowForTalk();
        ForceLayout();

        VisualElement grid = _panel.visualTree.Q<VisualElement>("SummonedActionWnd");
        Assert.AreEqual(5, CountPopulatedActionButtons(grid), "Active Shadow must populate 5 action buttons");

        // 2. Death clears slots
        SummonInfoNetMsg deadShadow = MakeSummon(4001, SummonKindNet.Servitor, ShadowNpcId, "Shadow", 50, dead: true);
        _availability.NoteSummon((byte)deadShadow.Kind, deadShadow.NpcId, dead: true);
        _window.ApplyInfo(deadShadow);
        Assert.AreEqual(0, CountPopulatedActionButtons(grid), "Summon death must clear all action slots");

        // 3. Re-summon then Unsummon clears slots and hides window
        _availability.NoteSummon((byte)shadow.Kind, shadow.NpcId, dead: false);
        _window.ApplyInfo(shadow);
        Assert.AreEqual(5, CountPopulatedActionButtons(grid), "Live summon must repopulate 5 action buttons");

        _availability.NoteSummonDismissed((byte)shadow.Kind);
        _window.ApplyGone(new SummonGoneNetMsg { ObjectId = shadow.ObjectId, Kind = shadow.Kind });
        Assert.AreEqual(0, CountPopulatedActionButtons(grid), "Unsummon (ApplyGone) must clear all action slots");
        Assert.IsFalse(_window.IsWindowVisible, "Unsummon must hide the control window");

        // 4. Character change (Reset) clears slots & state; Relog with active summon restores them
        _availability.NoteSummon((byte)shadow.Kind, shadow.NpcId, dead: false);
        _window.ApplyInfo(shadow);
        _window.ShowForTalk();
        Assert.AreEqual(5, CountPopulatedActionButtons(grid));

        _availability.Reset();
        _window.Reset();
        Assert.AreEqual(0, CountPopulatedActionButtons(grid), "Character change Reset() must clear all action slots");
        Assert.IsFalse(_window.IsWindowVisible, "Character change Reset() must hide the control window");

        // Relog: server sends SummonInfo on EnterWorld
        SummonInfoNetMsg relogShadow = MakeSummon(4002, SummonKindNet.Servitor, ShadowNpcId, "Shadow", 50);
        _availability.NoteSummon((byte)relogShadow.Kind, relogShadow.NpcId, dead: false);
        _window.ApplyInfo(relogShadow);
        _window.ShowForTalk();
        ForceLayout();

        Assert.AreEqual(5, CountPopulatedActionButtons(grid), "Relog with active summon must restore all 5 Shadow action slots");
        Button actionTab = _panel.visualTree.Q<Button>("TabCtrl_SummonedWnd_Action");
        ClickThroughPanelPick(actionTab, "Action tab after relog");
        ForceLayout();
        ClickThroughPanelPick(grid.Q<Button>("pet-action-52"), "Servitor Unsummon (52) after relog");
        CollectionAssert.AreEqual(new[] { 52 }, _sentActions.Select(a => a.actionId).ToArray());
    }

    [Test]
    public void Shortcut_trigger_with_no_summon_or_mismatched_summon_is_a_safe_noop()
    {
        var actionsGo = new GameObject("TestPlayerActions");
        try
        {
            PlayerActions playerActions = actionsGo.AddComponent<PlayerActions>();
            int[] petAndServitorIds = { 15, 16, 17, 18, 19, 21, 22, 23, 47, 52, 53, 54, 1003, 1007, 1025, 1026 };

            // No summon/pet out: must not throw, must not log errors, must not send any RequestActionUse
            foreach (int id in petAndServitorIds)
            {
                Assert.IsFalse(InterludeRequestActionUse.TrySend(id), "TrySend(" + id + ") must return false with no summon out");
                Assert.DoesNotThrow(() => playerActions.UseAction((ActionType)id));
            }
            Assert.AreEqual(0, _sentActions.Count, "No packets may be sent when no summon/pet is out");

            // Shadow out: Silhouette's Steal Blood (47) and Pet Attack (16) must still be safe no-ops,
            // while Shadow's own Attack (22) succeeds.
            _availability.NoteSummon((byte)SummonKindNet.Servitor, ShadowNpcId, dead: false);
            Assert.IsFalse(InterludeRequestActionUse.TrySend(47), "Silhouette Steal Blood (47) must no-op when Shadow is out");
            Assert.IsFalse(InterludeRequestActionUse.TrySend(16), "Pet Attack (16) must no-op when only a Servitor is out");
            playerActions.UseAction((ActionType)47);
            playerActions.UseAction((ActionType)16);
            Assert.AreEqual(0, _sentActions.Count);

            playerActions.UseAction((ActionType)22);
            CollectionAssert.AreEqual(new[] { 22 }, _sentActions.Select(a => a.actionId).ToArray());
        }
        finally
        {
            UnityEngine.Object.DestroyImmediate(actionsGo);
        }
    }


    [Test]
    public void SummonInfo_hp_update_between_pointer_down_and_up_keeps_the_attack_click()
    {
        BuildLivePetWindow();
        SummonInfoNetMsg shadow = MakeSummon(5001, SummonKindNet.Servitor, ShadowNpcId, "Shadow", 50);
        _availability.NoteSummon((byte)shadow.Kind, shadow.NpcId, shadow.Dead);
        _window.ApplyInfo(shadow);
        _window.ShowForTalk();
        ForceLayout();

        VisualElement servitorPlate = _panel.visualTree.Q<VisualElement>("SummonedWnd");
        ClickThroughPanelPick(servitorPlate.Q<Button>("TabCtrl_SummonedWnd_Action"), "SummonedWnd Action tab button");
        ForceLayout();

        VisualElement grid = servitorPlate.Q<VisualElement>("SummonedActionWnd");
        Button attack = grid.Q<Button>("pet-action-22");
        Assert.IsNotNull(attack, "Servitor Attack (22) button missing");
        Vector2 center = attack.worldBound.center;
        VisualElement picked = _panel.Pick(center);
        Assert.IsTrue(IsSelfOrDescendant(picked, attack), "panel.Pick did not hit Attack (22)");

        using (var down = PointerDownEvent.GetPooled(new UnityEngine.Event { type = EventType.MouseDown, button = 0, mousePosition = center }))
        {
            down.target = picked;
            SendImmediate(picked, down);
        }

        // Combat HP update for the same summon while the button is held.
        SummonInfoNetMsg hurt = MakeSummon(5001, SummonKindNet.Servitor, ShadowNpcId, "Shadow", 50);
        hurt.Hp = 400;
        _window.ApplyInfo(hurt);
        ForceLayout();
        Assert.AreSame(attack, grid.Q<Button>("pet-action-22"),
            "HP-only SummonInfo must not recreate the Action tab buttons (the pressed button would be lost)");

        using (var up = PointerUpEvent.GetPooled(new UnityEngine.Event { type = EventType.MouseUp, button = 0, mousePosition = center }))
        {
            up.target = picked;
            SendImmediate(picked, up);
        }

        CollectionAssert.AreEqual(new[] { 22 }, _sentActions.Select(a => a.actionId).ToArray(),
            "Attack (22) must be sent exactly once after an HP update between pointer down and pointer up");

        // A real change of the action list (servitor dies) still clears the buttons.
        SummonInfoNetMsg dead = MakeSummon(5001, SummonKindNet.Servitor, ShadowNpcId, "Shadow", 50, dead: true);
        _window.ApplyInfo(dead);
        Assert.AreEqual(0, CountPopulatedActionButtons(grid), "dead summon must still clear the action buttons");
    }

    [Test]
    public void Hover_over_action_button_shows_runtime_tooltip_with_actionname_name_and_description()
    {
        BuildLivePetWindow();

        var tipGo = new GameObject("TestToolTip");
        L2ToolTip tip = tipGo.AddComponent<L2ToolTip>();
        _prevToolTip = HudCorePacketServices.ToolTip;
        _prevToolTipBound = true;
        try
        {
            MethodInfo loadAssets = typeof(L2ToolTip).GetMethod("LoadAssets", BindingFlags.Instance | BindingFlags.NonPublic);
            MethodInfo buildWindow = typeof(L2ToolTip).GetMethod("BuildWindow", BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.IsNotNull(loadAssets, "L2ToolTip.LoadAssets not found");
            Assert.IsNotNull(buildWindow, "L2ToolTip.BuildWindow not found");
            loadAssets.Invoke(tip, null);
            var routine = (IEnumerator)buildWindow.Invoke(tip, new object[] { _panel.visualTree });
            while (routine != null && routine.MoveNext()) { }
            HudCorePacketServices.Bind(toolTip: tip);

            SummonInfoNetMsg silhouette = MakeSummon(5002, SummonKindNet.Servitor, SilhouetteNpcId, "Silhouette", 50);
            _availability.NoteSummon((byte)silhouette.Kind, silhouette.NpcId, silhouette.Dead);
            _window.ApplyInfo(silhouette);
            _window.ShowForTalk();
            ForceLayout();
            VisualElement plate = _panel.visualTree.Q<VisualElement>("SummonedWnd");
            ClickThroughPanelPick(plate.Q<Button>("TabCtrl_SummonedWnd_Action"), "SummonedWnd Action tab button");
            ForceLayout();

            AssertHoverTooltip(plate.Q<Button>("pet-action-22"), 22);
            AssertHoverTooltip(plate.Q<Button>("pet-action-47"), 47);
        }
        finally
        {
            if (_prevToolTipBound)
            {
                SetToolTipBinding(_prevToolTip);
                _prevToolTipBound = false;
            }
            UnityEngine.Object.DestroyImmediate(tipGo);
        }
    }

    private void AssertHoverTooltip(Button btn, int actionId)
    {
        Assert.IsNotNull(btn, "action button " + actionId + " missing");
        Assert.IsTrue(InterludeActionCatalog.TryGet(actionId, out InterludeActionCatalog.Entry entry), "catalog row " + actionId);
        string expected = entry.CmdName + "\n" + entry.Description;

        L2ToolTip tip = HudCorePacketServices.ToolTip;
        VisualElement tipEle = typeof(L2Window).GetField("_windowEle", BindingFlags.Instance | BindingFlags.NonPublic)?.GetValue(tip) as VisualElement;
        Assert.IsNotNull(tipEle, "L2ToolTip window element not built");
        Label title = tipEle.Q<Label>("Title");
        Assert.IsNotNull(title, "L2ToolTip Title label missing");
        tip.ForceHide();

        using (var enter = PointerEnterEvent.GetPooled())
        {
            enter.target = btn;
            SendImmediate(btn, enter);
        }

        Assert.IsTrue(tip.IsWindowVisible, "hovering action " + actionId + " must show the runtime L2ToolTip");
        Assert.AreEqual(expected, title.text, "runtime tooltip for action " + actionId + " must be actionname-e cmd + description");

        using (var leave = PointerOutEvent.GetPooled())
        {
            leave.target = btn;
            SendImmediate(btn, leave);
        }
        Assert.IsFalse(tip.IsWindowVisible, "leaving action " + actionId + " must hide the runtime L2ToolTip");
    }

    [Test]
    public void Non_pet_actions_with_availability_rules_are_not_blocked_by_the_summon_guard()
    {
        Assert.IsTrue(InterludeActionCatalog.TryGet(38, out InterludeActionCatalog.Entry mount), "action 38 missing");
        Assert.AreEqual(InterludeActionAvailabilityKind.MountablePetSummonedOrMounted, mount.Availability);
        Assert.AreNotEqual(InterludeActionSection.Pet, mount.Section);
        Assert.AreNotEqual(InterludeActionSection.Summon, mount.Section);

        // Mounted, no pet out: dismount must still reach the server.
        _availability.NoteMount(1, 12526);
        Assert.IsTrue(InterludeRequestActionUse.TrySend(38), "Mount/Dismount (38) must be sent while mounted");

        // Nothing out at all: the summon guard must not swallow it either (its own handler decides).
        _availability.Reset();
        Assert.IsTrue(InterludeRequestActionUse.TrySend(38), "Mount/Dismount (38) must not be blocked by the pet/servitor guard");

        // Category 0 template rows (Wild Temper 49, Hostile Feeling 1002) are not Pet/Summon section rows.
        foreach (int id in new[] { 49, 1002 })
        {
            Assert.IsTrue(InterludeActionCatalog.TryGet(id, out InterludeActionCatalog.Entry e), "action " + id + " missing");
            if (e.Section != InterludeActionSection.Pet && e.Section != InterludeActionSection.Summon &&
                e.Availability != InterludeActionAvailabilityKind.None)
                Assert.IsTrue(InterludeRequestActionUse.TrySend(id), "non-pet/non-summon action " + id + " must reach the server");
        }

        // Pet/servitor commands without a summon stay a no-op.
        Assert.IsFalse(InterludeRequestActionUse.TrySend(22));
        Assert.IsFalse(InterludeRequestActionUse.TrySend(16));
    }

    private void BuildLivePetWindow()
    {
        Type panelType = typeof(IPanel).Assembly.GetType("UnityEngine.UIElements.Panel");
        Assert.IsNotNull(panelType, "UI Toolkit Panel type not found");
        MethodInfo createEditorPanel = panelType.GetMethod("CreateEditorPanel",
            BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic);
        Assert.IsNotNull(createEditorPanel, "Panel.CreateEditorPanel not found");

        _panelSettings = ScriptableObject.CreateInstance<PanelSettings>();
        ThemeStyleSheet theme = AssetDatabase.LoadAssetAtPath<ThemeStyleSheet>(
            "Assets/Resources/Unity/UI Toolkit/UnityDefaultRuntimeTheme.tss");
        Assert.IsNotNull(theme, "UnityDefaultRuntimeTheme.tss missing");
        _panelSettings.themeStyleSheet = theme;
        _panel = (IPanel)createEditorPanel.Invoke(null, new object[] { _panelSettings });
        _panel.visualTree.style.width = 1024f;
        _panel.visualTree.style.height = 768f;

        StyleSheet sheet = AssetDatabase.LoadAssetAtPath<StyleSheet>("Assets/Resources/Data/UI/_Elements/L2StyleSheet.uss");
        if (sheet != null && !_panel.visualTree.styleSheets.Contains(sheet))
            _panel.visualTree.styleSheets.Add(sheet);

        _hostGo = new GameObject("TestPetWindow");
        _window = _hostGo.AddComponent<PetWindow>();

        // Suppress expected missing-sysstring logs when SysStringTable is not mounted in isolated EditMode
        _prevSysStrings = TablePacketServices.SysStrings;
        _sysStringsBound = true;
        var sysStrings = new SysStringTable();
        sysStrings.Initialize();
        TablePacketServices.Bind(sysStrings: sysStrings);
        try
        {
            MethodInfo loadAssets = typeof(PetWindow).GetMethod("LoadAssets", BindingFlags.Instance | BindingFlags.NonPublic);
            MethodInfo buildWindow = typeof(PetWindow).GetMethod("BuildWindow", BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.IsNotNull(loadAssets, "PetWindow.LoadAssets not found");
            Assert.IsNotNull(buildWindow, "PetWindow.BuildWindow not found");
            loadAssets.Invoke(_window, null);
            var routine = (IEnumerator)buildWindow.Invoke(_window, new object[] { _panel.visualTree });
            while (routine != null && routine.MoveNext()) { }
        }
        finally { }
        FieldInfo moField = typeof(L2Window).GetField("_mouseOverDetection", BindingFlags.Instance | BindingFlags.NonPublic);
        FieldInfo winEleField = typeof(L2Window).GetField("_windowEle", BindingFlags.Instance | BindingFlags.NonPublic);
        if (moField != null && moField.GetValue(_window) is MouseOverDetectionManipulator mo)
        {
            (winEleField?.GetValue(_window) as VisualElement)?.RemoveManipulator(mo);
            moField.SetValue(_window, null);
        }
        ForceLayout();
    }

    private void ForceLayout()
    {
        const BindingFlags flags = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
        _panel.GetType().GetMethod("ApplyStyles", flags)?.Invoke(_panel, null);
        _panel.GetType().GetMethod("ValidateLayout", flags)?.Invoke(_panel, null);
    }

    private void ClickThroughPanelPick(VisualElement target, string context)
    {
        Assert.IsNotNull(target, context + ": target element is null");
        Rect wb = target.worldBound;
        Assert.Greater(wb.width, 0f, context + ": zero width");
        Assert.Greater(wb.height, 0f, context + ": zero height");

        Vector2 center = wb.center;
        VisualElement picked = _panel.Pick(center);
        Assert.IsTrue(IsSelfOrDescendant(picked, target),
            context + ": panel.Pick(" + center + ") hit '" + (picked != null ? picked.name : "<null>") + "' instead of '" + target.name + "'");

        using (var down = PointerDownEvent.GetPooled(new UnityEngine.Event { type = EventType.MouseDown, button = 0, mousePosition = center }))
        {
            down.target = picked;
            SendImmediate(picked, down);
        }
        using (var up = PointerUpEvent.GetPooled(new UnityEngine.Event { type = EventType.MouseUp, button = 0, mousePosition = center }))
        {
            up.target = picked;
            SendImmediate(picked, up);
        }
    }

    private static void SendImmediate(VisualElement target, EventBase evt)
    {
        MethodInfo send = null;
        foreach (MethodInfo mi in typeof(VisualElement).GetMethods(BindingFlags.Instance | BindingFlags.NonPublic))
        {
            ParameterInfo[] ps = mi.GetParameters();
            if (mi.Name == "SendEvent" && ps.Length == 2 && ps[0].ParameterType == typeof(EventBase))
                send = mi;
        }
        Assert.IsNotNull(send, "VisualElement.SendEvent(EventBase, DispatchMode) not found");
        Type modeType = send.GetParameters()[1].ParameterType;
        send.Invoke(target, new object[] { evt, Enum.Parse(modeType, "Immediate") });
    }

    private static bool IsSelfOrDescendant(VisualElement picked, VisualElement expected)
    {
        for (VisualElement v = picked; v != null; v = v.parent)
            if (v == expected)
                return true;
        return false;
    }

    private static int CountPopulatedActionButtons(VisualElement grid)
    {
        int count = 0;
        for (int i = 0; i < grid.childCount; i++)
            count += grid[i].Query<Button>().ToList().Count;
        return count;
    }

    private static SummonInfoNetMsg MakeSummon(
        int objectId,
        SummonKindNet kind,
        int npcId,
        string name,
        int level,
        bool dead = false) =>
        new SummonInfoNetMsg
        {
            ObjectId = objectId,
            Kind = kind,
            NpcId = npcId,
            Name = name,
            Level = level,
            Hp = dead ? 0 : 1000,
            MaxHp = 1000,
            Mp = dead ? 0 : 500,
            MaxMp = 500,
            Dead = dead,
        };
}
