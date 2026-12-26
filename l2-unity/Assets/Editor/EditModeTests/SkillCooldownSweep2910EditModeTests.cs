using System;
using System.Collections.Generic;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.UIElements;

/// <summary>
/// #2910: skill icon cooldown sweep. The sweep frame is derived from the shared clock-driven reuse
/// timeline (SkillCooldownState) and painted by one path (CooldownAnimationService) on both the
/// shortcut bar and the skill list.
/// </summary>
public sealed class SkillCooldownSweep2910EditModeTests
{
    GameObject _barGo;
    GameObject _skillListHost;
    GameObject _tooltipHost;
    SkillbarWindow _window;
    VisualElement _hostRoot;
    float _now;

    [SetUp]
    public void SetUp()
    {
        _now = 100f;
        SkillCooldownState.Clear();
        SkillCooldownState.Clock = () => _now;
        CooldownAnimationService.ResetForTests();

        _barGo = new GameObject("CooldownSweep2910Bar");
        _window = _barGo.AddComponent<SkillbarWindow>();
        SkillbarPacketServices.Bind(skillbar: _window, shortcuts: null, inventory: null);
        _hostRoot = new VisualElement();
        _hostRoot.style.width = 1920f;
        _hostRoot.style.height = 1080f;

        DestroyAllSkillListWindows();
        SkillListWindow.EditModeResetSingletonForTests();
        _tooltipHost = new GameObject("EditMode_ToolTipSimple");
        ToolTipSimplePacketServices.Bind(_tooltipHost.AddComponent<ToolTipSimple>());
    }

    [TearDown]
    public void TearDown()
    {
        SkillCooldownState.Clear();
        SkillCooldownState.Clock = null;
        CooldownAnimationService.ResetForTests();
        SkillbarPacketServices.Bind(skillbar: null, shortcuts: null, inventory: null);
        if (_barGo != null) UnityEngine.Object.DestroyImmediate(_barGo);
        if (_skillListHost != null) UnityEngine.Object.DestroyImmediate(_skillListHost);
        if (_tooltipHost != null) UnityEngine.Object.DestroyImmediate(_tooltipHost);
        ToolTipSimplePacketServices.Bind(window: null);
        DestroyAllSkillListWindows();
        SkillListWindow.EditModeResetSingletonForTests();
    }

    static void DestroyAllSkillListWindows()
    {
        var existing = UnityEngine.Object.FindObjectsByType<SkillListWindow>(FindObjectsInactive.Include, FindObjectsSortMode.None);
        for (int i = 0; i < existing.Length; i++)
            UnityEngine.Object.DestroyImmediate(existing[i].gameObject);
    }

    static Texture2D OverlayTexture(VisualElement reuse)
    {
        return reuse.style.backgroundImage.value.texture;
    }

    static Texture2D Frame(int id)
    {
        Texture2D tex = Resources.Load<Texture2D>("Data/UI/ShortCut/skill_time/cooltime" + id);
        Assert.NotNull(tex, "cooltime" + id + " missing from Resources/Data/UI/ShortCut/skill_time");
        return tex;
    }

    static int ExpectedFrame(float progress)
    {
        return CooldownAnimationService.FrameForProgress(progress, CooldownAnimationService.SweepFrameCount());
    }

    void AssertSweepFrame(VisualElement reuse, float progress, string why)
    {
        Assert.AreEqual(DisplayStyle.Flex, reuse.style.display.value, why + ": overlay must be visible");
        Texture2D tex = OverlayTexture(reuse);
        Assert.NotNull(tex, why + ": overlay must show a cooltime sweep frame, not the flat dark fallback");
        Assert.AreSame(Frame(ExpectedFrame(progress)), tex,
            why + ": expected cooltime" + ExpectedFrame(progress) + " at progress " + progress.ToString("0.###")
            + ", got " + tex.name);
    }

    List<Shortcut> BuildBar(params Shortcut[] shortcuts)
    {
        _window.BuildForEditModeTests(_hostRoot);
        _window.OnPageChanged(1, 0);
        var list = new List<Shortcut>(shortcuts);
        _window.UpdateAllShortcuts(list);
        return list;
    }

    [Test]
    public void Sweep_frames_load_on_demand_and_follow_interlude_clockwise_order()
    {
        int count = CooldownAnimationService.SweepFrameCount();
        Assert.Greater(count, 300, "cooltime frames must be loaded on demand even when startup skipped the preload");
        Assert.AreEqual(1, CooldownAnimationService.FrameForProgress(0f, count));
        Assert.AreEqual(count, CooldownAnimationService.FrameForProgress(1f, count));
        int prev = 0;
        for (int i = 0; i <= 20; i++)
        {
            int f = CooldownAnimationService.FrameForProgress(i / 20f, count);
            Assert.GreaterOrEqual(f, prev, "frame order must increase with elapsed progress");
            prev = f;
        }
    }

    [Test]
    public void Shortcut_bar_sweep_advances_through_distinct_frames_on_both_duplicate_slots()
    {
        BuildBar(
            new Shortcut(0, 0, Shortcut.TYPE_SKILL, 1177, 1),
            new Shortcut(1, 0, Shortcut.TYPE_SKILL, 1177, 1),
            new Shortcut(2, 0, Shortcut.TYPE_SKILL, 3, 1));

        _window.ShowCooldown(1177, Shortcut.TYPE_SKILL, 10000);

        List<SkillbarSlot> slots = _window.GetAllSlotsBySkillId(1177, Shortcut.TYPE_SKILL);
        Assert.GreaterOrEqual(slots.Count, 2, "skill placed in two shortcut slots");

        var seen = new HashSet<Texture2D>();
        foreach (float t in new[] { 0f, 2.5f, 5f, 7.5f, 9.5f })
        {
            _now = 100f + t;
            _window.RefreshCooldownOverlays();
            Texture2D first = null;
            foreach (SkillbarSlot slot in slots)
            {
                AssertSweepFrame(slot.GetReuseElement(), t / 10f, "t=" + t);
                if (first == null) first = OverlayTexture(slot.GetReuseElement());
                Assert.AreSame(first, OverlayTexture(slot.GetReuseElement()), "duplicate slots must show the same frame");
            }
            seen.Add(first);
        }
        Assert.AreEqual(5, seen.Count, "sweep must advance through distinct frames, not stay on one image");

        foreach (SkillbarSlot other in _window.GetAllSlotsBySkillId(3, Shortcut.TYPE_SKILL))
            Assert.AreNotEqual(DisplayStyle.Flex, other.GetReuseElement().style.display.value, "other skill must not show cooldown");

        _now = 110.1f;
        _window.RefreshCooldownOverlays();
        foreach (SkillbarSlot slot in slots)
            Assert.AreEqual(DisplayStyle.None, slot.GetReuseElement().style.display.value, "overlay hidden after reuse ends");
    }

    [Test]
    public void Shortcut_page_switch_preserves_exact_sweep_progress()
    {
        var shortcuts = BuildBar(new Shortcut(0, 0, Shortcut.TYPE_SKILL, 1177, 1));
        _window.ShowCooldown(1177, Shortcut.TYPE_SKILL, 10000);

        // Move every row that shows page 0 (rows 0 and 1, horizontal + vertical) to page 5.
        _now = 104f;
        _window.OnPageChanged(0, 5);
        _window.OnPageChanged(1, 5);
        _window.UpdateAllShortcuts(shortcuts);
        Assert.AreEqual(0, _window.GetAllSlotsBySkillId(1177, Shortcut.TYPE_SKILL).Count, "skill is on page 0");

        _now = 106f;
        _window.OnPageChanged(0, 0);
        _window.OnPageChanged(1, 0);
        _window.UpdateAllShortcuts(shortcuts);
        Assert.GreaterOrEqual(_window.GetAllSlotsBySkillId(1177, Shortcut.TYPE_SKILL).Count, 1);

        foreach (SkillbarSlot slot in _window.GetAllSlotsBySkillId(1177, Shortcut.TYPE_SKILL))
            AssertSweepFrame(slot.GetReuseElement(), 0.6f, "after page switch away and back");
    }

    [Test]
    public void Cancelled_cooldown_clears_shortcut_and_skill_list_overlays()
    {
        BuildBar(new Shortcut(0, 0, Shortcut.TYPE_SKILL, 1177, 1));
        SkillListWindow list = BuildSkillList(out SkillSlot listSlot);

        _window.ShowCooldown(1177, Shortcut.TYPE_SKILL, 10000);
        list.ShowCooldown(1177, 10000);
        _now = 103f;
        _window.RefreshCooldownOverlays();
        list.RefreshCooldownOverlays();
        AssertSweepFrame(_window.GetAllSlotsBySkillId(1177, Shortcut.TYPE_SKILL)[0].GetReuseElement(), 0.3f, "bar before cancel");
        AssertSweepFrame(listSlot.GetReuseElement(), 0.3f, "skill list before cancel");

        _window.CancelCooldown(1177, Shortcut.TYPE_SKILL);
        list.RefreshCooldownOverlays();
        Assert.AreEqual(DisplayStyle.None, _window.GetAllSlotsBySkillId(1177, Shortcut.TYPE_SKILL)[0].GetReuseElement().style.display.value);
        Assert.AreEqual(DisplayStyle.None, listSlot.GetReuseElement().style.display.value, "shared timeline cancel clears skill list too");
    }

    SkillListWindow BuildSkillList(out SkillSlot slot)
    {
        var windowAsset = Resources.Load<VisualTreeAsset>("Data/UI/_Elements/Game/SkillLearn/SkillListWindow");
        Assert.NotNull(windowAsset, "SkillListWindow.uxml missing");
        DestroyAllSkillListWindows();
        SkillListWindow.EditModeResetSingletonForTests();

        _skillListHost = new GameObject("SkillListWindowEditModeHost");
        var window = _skillListHost.AddComponent<SkillListWindow>();
        window.EditorTestClaimSingletonForTests();
        window.EditorTestLoadAssets();
        var visualRoot = windowAsset.Instantiate();
        var host = new VisualElement { name = "UITestRoot" };
        host.style.width = 420;
        host.style.height = 360;
        host.Add(visualRoot);
        window.EditorTestInitWindow(host);
        window.EnsureEditModeSingletonInitializedForTests();

        var content = window.EditorTestQueryContent();
        Assert.NotNull(content, "skill list content missing");
        VisualElement tabView = content.Q("InventoryTabView") ?? content;
        window.EditorFinishTabBuildForTests(tabView);

        window.UpdateSkillList(new List<SkillInstance>
        {
            new SkillInstance(3, 1, false, false),
            new SkillInstance(1177, 1, false, false),
        });
        window.EnsureSkillSlotsVisibleOnOpen("test");

        slot = FindSkillSlot(window, 1177);
        Assert.NotNull(slot, "skill list slot for 1177 missing");
        Assert.NotNull(slot.GetReuseElement(), "skill list slot ReuseBg missing");
        return window;
    }

    static SkillSlot FindSkillSlot(SkillListWindow window, int skillId)
    {
        var field = typeof(SkillListWindow).GetField("_supportActiveSkills",
            System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
        var support = field.GetValue(window) as AbstractSkills;
        return support != null ? support.GetSlot(skillId) : null;
    }

    [Test]
    public void Skill_list_sweep_advances_and_reopen_preserves_exact_progress()
    {
        SkillListWindow list = BuildSkillList(out SkillSlot slot);

        list.ShowCooldown(1177, 10000);
        var seen = new HashSet<Texture2D>();
        foreach (float t in new[] { 0f, 2.5f, 5f, 7.5f, 9.5f })
        {
            _now = 100f + t;
            list.RefreshCooldownOverlays();
            AssertSweepFrame(slot.GetReuseElement(), t / 10f, "skill list t=" + t);
            seen.Add(OverlayTexture(slot.GetReuseElement()));
        }
        Assert.AreEqual(5, seen.Count, "skill list sweep must advance through distinct frames");

        // Close the window, let time pass, reopen: exact progress from the clock.
        _skillListHost.SetActive(false);
        _now = 108f;
        _skillListHost.SetActive(true);
        list.ShowWindow();
        SkillSlot reopened = FindSkillSlot(list, 1177);
        Assert.NotNull(reopened);
        AssertSweepFrame(reopened.GetReuseElement(), 0.8f, "after closing and reopening the skill window");

        _now = 110.5f;
        list.RefreshCooldownOverlays();
        Assert.AreEqual(DisplayStyle.None, reopened.GetReuseElement().style.display.value, "skill list overlay hidden after reuse ends");
    }

    [Test]
    public void Relog_restore_uses_remaining_and_total_reuse()
    {
        // SkillList after relog: 3 s remaining of a 12 s reuse -> progress 0.75.
        SkillCooldownState.Restore(Shortcut.TYPE_SKILL, 1177, 3000, 12000, _now);
        Assert.IsTrue(SkillCooldownState.TryGetProgress(Shortcut.TYPE_SKILL, 1177, _now, out float p));
        Assert.AreEqual(0.75f, p, 0.0001f);

        // A later SkillList refresh keeps the known total.
        _now = 101f;
        SkillCooldownState.Restore(Shortcut.TYPE_SKILL, 1177, 2000, 0, _now);
        Assert.IsTrue(SkillCooldownState.TryGetProgress(Shortcut.TYPE_SKILL, 1177, _now, out p));
        Assert.AreEqual(10f / 12f, p, 0.0001f);

        SkillCooldownState.Restore(Shortcut.TYPE_SKILL, 1177, 0, 0, _now);
        Assert.IsFalse(SkillCooldownState.TryGetProgress(Shortcut.TYPE_SKILL, 1177, _now, out p), "remaining 0 clears reuse");
    }

    [Test]
    public void Expired_reuse_of_skill_not_in_any_visible_slot_is_pruned()
    {
        // Skill 1177 is on cooldown but not placed on the bar and not in the skill list.
        BuildBar(new Shortcut(0, 0, Shortcut.TYPE_SKILL, 3, 1));
        SkillCooldownState.Begin(Shortcut.TYPE_SKILL, 1177, 5000, _now);
        Assert.AreEqual(1, SkillCooldownState.ActiveCount);

        _now = 103f;
        SkillCooldownState.PruneExpired(_now);
        Assert.AreEqual(1, SkillCooldownState.ActiveCount, "still running");

        _now = 105.1f;
        SkillCooldownState.PruneExpiredOncePerFrame();
        Assert.AreEqual(0, SkillCooldownState.ActiveCount, "finished reuse must be pruned even if no slot shows it");
    }

    [Test]
    public void Sweep_loads_only_requested_frames_on_demand()
    {
        var icons = new IconManager();
        IconPacketServices.Bind(icons: icons);
        try
        {
            int before = icons.GetSizeOtherCoolTime();
            BuildBar(new Shortcut(0, 0, Shortcut.TYPE_SKILL, 1177, 1));
            _window.ShowCooldown(1177, Shortcut.TYPE_SKILL, 10000);
            int afterStart = icons.GetSizeOtherCoolTime();
            Assert.LessOrEqual(afterStart - before, 1, "starting a cooldown loads only the current frame");

            _now = 105f;
            _window.RefreshCooldownOverlays();
            int afterMid = icons.GetSizeOtherCoolTime();
            Assert.Less(afterMid, 50, "cooltime frames must not be bulk loaded");
            AssertSweepFrame(_window.GetAllSlotsBySkillId(1177, Shortcut.TYPE_SKILL)[0].GetReuseElement(), 0.5f, "mid cooldown");
        }
        finally
        {
            typeof(IconPacketServices).GetField("_icons", BindingFlags.Static | BindingFlags.NonPublic).SetValue(null, null);
        }
    }

    void BeginSampleCooldown()
    {
        SkillCooldownState.Begin(Shortcut.TYPE_SKILL, 1177, 10000, _now);
        Assert.AreEqual(1, SkillCooldownState.ActiveCount);
    }

    [Test]
    public void Local_session_teardown_clears_cooldown_state()
    {
        BeginSampleCooldown();
        Type sessionType = typeof(NetSession);
        var go = new GameObject("NetSession-2910-teardown-test");
        try
        {
            Component session = go.AddComponent(sessionType);
            var disconnect = sessionType.GetMethod("DisconnectSession", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
            Assert.IsNotNull(disconnect, "NetSession.DisconnectSession");
            disconnect.Invoke(session, new object[] { "test" });
            Assert.AreEqual(0, SkillCooldownState.ActiveCount, "DisconnectSession must clear cooldown sweep timelines");
        }
        finally
        {
            UnityEngine.Object.DestroyImmediate(go);
        }
    }

    [Test]
    public void Zone_socket_close_clears_cooldown_state()
    {
        BeginSampleCooldown();
        Type sessionType = typeof(NetSession);
        var go = new GameObject("NetSession-2910-close-test");
        try
        {
            Component session = go.AddComponent(sessionType);
            object zone = Activator.CreateInstance(typeof(NetTransport), new object[] { new Action<Fineage.Net.Contract.PacketEnvelope>(_ => { }), null });
            var zoneField = sessionType.GetField("_zone", BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.IsNotNull(zoneField, "NetSession._zone");
            zoneField.SetValue(session, zone);

            var closed = sessionType.GetMethod("HandleZoneClosed", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
            Assert.IsNotNull(closed, "NetSession.HandleZoneClosed");
            closed.Invoke(session, new object[] { zone, "closed" });
            Assert.AreEqual(0, SkillCooldownState.ActiveCount, "HandleZoneClosed must clear cooldown sweep timelines");
        }
        finally
        {
            UnityEngine.Object.DestroyImmediate(go);
        }
    }
}
