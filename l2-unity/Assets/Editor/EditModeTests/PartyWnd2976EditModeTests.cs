using System.Collections.Generic;
using System.Reflection;
using Fineage.Net.Contract;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.UIElements;

/// <summary>#2976 — PartyWnd native host, PlayerName placement, roster dynamics, compact form, abnormal trays.</summary>
public sealed class PartyWnd2976EditModeTests
{
    const int FighterClassId = 0;
    const int MageClassId = 10;

    /// <summary>
    /// Interlude buffs (skillgrp <c>debuff=0</c>) whose <c>icon.skillNNNN</c> textures are committed under
    /// <c>Resources/Data/SysTextures/Icon</c> — verified against skillgrp-supplement + on-disk PNGs.
    /// </summary>
    static readonly int[] VerifiedPartyBuffSkillIds =
    {
        2, 3, 4, 5, 7, 8, 9, 10, 11, 12, 13, 15, 16, 17,
    };

    const float NormalTrayIconStepPx = 18f;

    IPanel _panel;
    PanelSettings _panelSettings;
    GameObject _hostGo;
    PartyMemberListWindow _window;

    [SetUp]
    public void SetUp()
    {
        InterludeWindowLayout.ResetForEditModeTests();
        PlayerPrefs.DeleteKey("PartyWnd.ShowSmall");
    }

    [TearDown]
    public void TearDown()
    {
        if (_hostGo != null)
            Object.DestroyImmediate(_hostGo);
        _hostGo = null;
        _window = null;
        if (_panel != null)
        {
            _panel.visualTree.Clear();
            (_panel as System.IDisposable)?.Dispose();
            _panel = null;
        }

        if (_panelSettings != null)
            Object.DestroyImmediate(_panelSettings);
        _panelSettings = null;
    }

    [Test]
    public void Native_PartyWindow_uxml_loads_il_native_host_with_stylesheet()
    {
        VisualTreeAsset uxml = Resources.Load<VisualTreeAsset>("Data/UI/_Elements/Game/PartyWindow");
        Assert.IsNotNull(uxml);
        VisualElement root = uxml.Instantiate().Q("PartyWnd");
        Assert.IsNotNull(root);
        Assert.IsTrue(root.ClassListContains("il-native-party-window"));
        Assert.IsTrue(root.ClassListContains("party-window"));
    }

    [Test]
    public void Live_build_two_members_shows_two_rows_and_name_clears_class_icon()
    {
        BuildLiveWindow();
        Refresh(MakeList(2, leaderObjectId: 1001));

        Assert.AreEqual(DisplayStyle.Flex, Row(0).style.display.value);
        Assert.AreEqual(DisplayStyle.Flex, Row(1).style.display.value);
        Assert.AreEqual(DisplayStyle.None, Row(2).style.display.value);

        Label name = Row(0).Q<Label>("PlayerName");
        Assert.AreEqual(InterludePartyPlayerNameLayout.PlayerNameLeftPx, name.style.left.value.value, 0.01f);
        Assert.IsFalse(string.IsNullOrEmpty(name.text));
        Assert.IsTrue(Row(0).Q("ClassIcon").style.display.value == DisplayStyle.Flex);
    }

    [Test]
    public void Live_build_full_roster_clamps_ninth_member()
    {
        BuildLiveWindow();
        Refresh(MakeList(9, leaderObjectId: 9000));

        Assert.AreEqual(PartyMemberListWindow.MaxMembers, VisibleRowCount());
        Label last = Row(7).Q<Label>("PlayerName");
        Assert.IsTrue(last.text.Contains("member7"));
    }

    [Test]
    public void Live_long_member_name_keeps_layout_inset_and_nowrap()
    {
        BuildLiveWindow();
        var list = MakeList(1, leaderObjectId: 5001);
        list.Members[0].Name = "perf1botr46x0003_long_suffix_should_clip";
        Refresh(list);

        Label name = Row(0).Q<Label>("PlayerName");
        Assert.AreEqual(WhiteSpace.NoWrap, name.style.whiteSpace.value);
        Assert.GreaterOrEqual(name.style.left.value.value, InterludePartyPlayerNameLayout.PlayerNameLeftPx - 0.01f);
    }

    [Test]
    public void Live_leader_plate_shows_leader_icon_after_name()
    {
        BuildLiveWindow();
        Refresh(MakeList(3, leaderObjectId: 1001));

        VisualElement leader = Row(1).Q("LeaderIcon");
        Assert.AreEqual(DisplayStyle.Flex, leader.style.display.value);
        Assert.AreEqual(DisplayStyle.None, Row(0).Q("LeaderIcon").style.display.value);
    }

    [Test]
    public void Live_dead_member_zero_hp_empties_hp_bar()
    {
        BuildLiveWindow();
        var list = MakeList(2, leaderObjectId: 3001);
        list.Members[1].CurHp = 0;
        list.Members[1].MaxHp = 500;
        Refresh(list);

        VisualElement fill = Row(1).Q("barHP__fill");
        Assert.IsNotNull(fill);
        float hpFill = fill.resolvedStyle.width;
        if (hpFill <= 0f || float.IsNaN(hpFill))
            hpFill = fill.style.width.value.value;
        Assert.AreEqual(0f, hpFill, 0.51f);
    }

    [Test]
    public void Live_many_buffs_fill_tray_with_wrapped_columns()
    {
        EditModeSkillgrp.Bind();
        Assert.AreEqual(14, VerifiedPartyBuffSkillIds.Length);

        for (int i = 0; i < VerifiedPartyBuffSkillIds.Length; i++)
        {
            int skillId = VerifiedPartyBuffSkillIds[i];
            Skillgrp row = TablePacketServices.SkillGrps.GetSkill(skillId, 1);
            Assert.IsNotNull(row, "precondition: skillgrp row for buff skill " + skillId);
            Assert.AreEqual(0, row.Debuff, "skill " + skillId + " must be a buff for StatusIconBuff");
            Assert.IsTrue(
                Resources.Load<Texture2D>("Data/SysTextures/Icon/skill" + skillId) != null,
                "precondition: committed icon texture for skill " + skillId);
        }

        BuildLiveWindow();
        Refresh(MakeList(2, leaderObjectId: 1000));
        SetBuffMode(1);

        var effects = new List<EffectHolder>(VerifiedPartyBuffSkillIds.Length);
        for (int i = 0; i < VerifiedPartyBuffSkillIds.Length; i++)
            effects.Add(new EffectHolder(VerifiedPartyBuffSkillIds[i], 0, 60));

        _window.ApplyMemberSpelled(1001, effects);

        VisualElement tray = Row(1).Q("StatusIconBuff");
        Assert.AreEqual(DisplayStyle.Flex, tray.style.display.value);
        Assert.AreEqual(
            VerifiedPartyBuffSkillIds.Length,
            tray.childCount,
            "every listed buff with a real icon must land in the tray (PartyWnd.uc 12-column wrap)");

        bool secondRow = false;
        for (int i = 0; i < tray.childCount; i++)
        {
            float top = tray[i].style.top.value.value;
            if (top >= NormalTrayIconStepPx - 0.01f)
                secondRow = true;
        }

        Assert.IsTrue(secondRow, "14 icons must wrap to a second row (NSTATUSICON_MAXCOL = 12)");
    }

    [Test]
    public void Live_compact_option_shows_compact_host_only()
    {
        BuildLiveWindow();
        Refresh(MakeList(4, leaderObjectId: 5001));
        InvokeSetSmallParty(true);

        VisualElement normal = _panel.visualTree.Q("PartyWnd");
        VisualElement compact = _panel.visualTree.Q("PartyWndCompact");
        Assert.AreEqual(DisplayStyle.None, normal.style.display.value);
        Assert.AreEqual(DisplayStyle.Flex, compact.style.display.value);
    }

    [Test]
    public void Live_join_leave_and_class_change_while_open()
    {
        BuildLiveWindow();
        Refresh(MakeList(2, leaderObjectId: 6001));
        Assert.AreEqual(2, VisibleRowCount());

        Refresh(MakeList(1, leaderObjectId: 6001));
        Assert.AreEqual(1, VisibleRowCount());
        Assert.AreEqual(DisplayStyle.None, Row(1).style.display.value);

        Refresh(MakeList(4, leaderObjectId: 1003));
        Assert.AreEqual(4, VisibleRowCount());

        _window.ApplyMemberUpdate(new PartyMemberUpdateNetMsg
        {
            ObjectId = 1002,
            ClassId = MageClassId,
            Level = 20,
            CurHp = 100,
            MaxHp = 100,
            CurMp = 50,
            MaxMp = 50,
            CurCp = 10,
            MaxCp = 50,
        });

        Assert.AreEqual(DisplayStyle.Flex, Row(2).Q("ClassIcon").style.display.value);
    }

    void BuildLiveWindow()
    {
        (_panel, _panelSettings) = CreatePanel();
        _hostGo = new GameObject("PartyWnd2976");
        _window = _hostGo.AddComponent<PartyMemberListWindow>();
        _window.BuildForTests(_panel.visualTree);
        ValidatePanel(_panel);
    }

    void Refresh(NetPartyMemberList list)
    {
        _window.RefreshFromList(list);
        ValidatePanel(_panel);
    }

    VisualElement Row(int index) => _panel.visualTree.Q("PartyStatusWnd" + index);

    int VisibleRowCount()
    {
        int count = 0;
        for (int i = 0; i < PartyMemberListWindow.MaxMembers; i++)
        {
            if (Row(i).style.display.value == DisplayStyle.Flex)
                count++;
        }

        return count;
    }

    static NetPartyMemberList MakeList(int memberCount, int leaderObjectId)
    {
        var members = new NetPartyMemberEntry[memberCount];
        for (int i = 0; i < memberCount; i++)
        {
            int id = 1000 + i;
            members[i] = new NetPartyMemberEntry
            {
                ObjectId = id,
                Name = "member" + i,
                ClassId = FighterClassId,
                Level = 10 + i,
                CurHp = 200,
                MaxHp = 200,
                CurMp = 100,
                MaxMp = 100,
                CurCp = 40,
                MaxCp = 40,
            };
        }

        if (memberCount > 0 && leaderObjectId <= 0)
            leaderObjectId = members[0].ObjectId;

        return new NetPartyMemberList
        {
            LeaderObjectId = leaderObjectId,
            PartyId = 1,
            Members = members,
        };
    }

    void SetBuffMode(int mode)
    {
        FieldInfo field = typeof(PartyMemberListWindow).GetField(
            "_currentBuffMode",
            BindingFlags.Instance | BindingFlags.NonPublic);
        Assert.IsNotNull(field);
        field.SetValue(_window, mode);
        for (int i = 0; i < PartyMemberListWindow.MaxMembers; i++)
        {
            MethodInfo rebuild = typeof(PartyMemberListWindow).GetMethod(
                "RebuildAbnormalTray",
                BindingFlags.Instance | BindingFlags.NonPublic);
            rebuild?.Invoke(_window, new object[] { i });
        }
    }

    void InvokeSetSmallParty(bool small)
    {
        MethodInfo method = typeof(PartyMemberListWindow).GetMethod(
            "SetSmallPartyWindow",
            BindingFlags.Instance | BindingFlags.NonPublic);
        Assert.IsNotNull(method);
        method.Invoke(_window, new object[] { small });
        ValidatePanel(_panel);
    }

    static (IPanel panel, PanelSettings settings) CreatePanel()
    {
        System.Type panelType = typeof(IPanel).Assembly.GetType("UnityEngine.UIElements.Panel");
        MethodInfo createEditorPanel = panelType.GetMethod(
            "CreateEditorPanel",
            BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic);
        var panelSettings = ScriptableObject.CreateInstance<PanelSettings>();
        panelSettings.themeStyleSheet = AssetDatabase.LoadAssetAtPath<ThemeStyleSheet>(
            "Assets/Resources/Unity/UI Toolkit/UnityDefaultRuntimeTheme.tss");
        IPanel panel = (IPanel)createEditorPanel.Invoke(null, new object[] { panelSettings });
        panel.visualTree.style.width = 1024;
        panel.visualTree.style.height = 768;
        StyleSheet sheet = AssetDatabase.LoadAssetAtPath<StyleSheet>(
            "Assets/Resources/Data/UI/_Elements/L2StyleSheet.uss");
        if (sheet != null && !panel.visualTree.styleSheets.Contains(sheet))
            panel.visualTree.styleSheets.Add(sheet);
        return (panel, panelSettings);
    }

    static void ValidatePanel(IPanel panel)
    {
        const BindingFlags flags = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
        panel.GetType().GetMethod("ApplyStyles", flags)?.Invoke(panel, null);
        panel.GetType().GetMethod("ValidateLayout", flags)?.Invoke(panel, null);
    }
}