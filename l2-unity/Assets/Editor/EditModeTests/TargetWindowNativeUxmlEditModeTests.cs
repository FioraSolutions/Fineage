using System.Collections.Generic;
using System.IO;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.UIElements;

/// <summary>
/// Native TargetWindow.uxml contract (FIN-478): authored plates, flex pledge rows, USS-driven expand state,
/// shared left frame rail, and NpcInfo hover geometry.
/// </summary>
public sealed class TargetWindowNativeUxmlEditModeTests
{
    const string UiCorePath = "Assets/Scripts/UI/Game/TargetWindow.Ui.Core.cs";
    const string StyleSheetAssetPath = "Assets/Resources/Data/UI/_Elements/L2StyleSheet.uss";

    static VisualElement LoadTargetWnd()
    {
        VisualTreeAsset uxml = Resources.Load<VisualTreeAsset>("Data/UI/_Elements/Game/TargetWindow");
        Assert.IsNotNull(uxml, "TargetWindow.uxml must load from Resources");
        VisualElement root = uxml.Instantiate().Q("TargetStatusWnd");
        Assert.IsNotNull(root, "TargetStatusWnd root element");
        return root;
    }

    [Test]
    public void Native_TargetStatusWnd_root_carries_expected_classes()
    {
        VisualElement root = LoadTargetWnd();
        Assert.IsTrue(root.ClassListContains("target-window"));
        Assert.IsTrue(root.ClassListContains("il-native-target-window"));
    }

    [Test]
    public void Native_TargetStatusWnd_binds_all_authored_elements()
    {
        VisualElement root = LoadTargetWnd();

        Assert.IsNotNull(root.Q<Label>("UserName"));
        Assert.IsNotNull(root.Q<VisualElement>("barHP"));
        Assert.IsNotNull(root.Q<VisualElement>("barHP__fill"));
        Assert.IsNotNull(root.Q<Button>("btnClose"));
        Assert.IsNotNull(root.Q<Button>("ExpandBtn"));
        Assert.IsNotNull(root.Q<VisualElement>("NpcInfo"));
        Assert.IsNotNull(root.Q<VisualElement>("EffectsRow"));
        Assert.IsNotNull(root.Q<VisualElement>("BackTex"));
        Assert.IsNotNull(root.Q<VisualElement>("BackTex1"));
        Assert.IsNotNull(root.Q<VisualElement>("BackTex2"));
        Assert.IsNotNull(root.Q<VisualElement>("BackTex3"));
        Assert.IsNotNull(root.Q<VisualElement>("BackExpTex"));
        Assert.IsNotNull(root.Q<VisualElement>("BackExpTex1"));
        Assert.IsNotNull(root.Q<VisualElement>("BackExpTex2"));
        Assert.IsNotNull(root.Q<VisualElement>("BackExpTex3"));
        Assert.IsNotNull(root.Q<Label>("txtPledge"));
        Assert.IsNotNull(root.Q<Label>("txtPledgeName"));
        Assert.IsNotNull(root.Q<Label>("txtAlliance"));
        Assert.IsNotNull(root.Q<Label>("txtPledgeAllianceName"));
        Assert.IsNotNull(root.Q<VisualElement>("texPledgeCrest"));
        Assert.IsNotNull(root.Q<VisualElement>("texPledgeAllianceCrest"));
        Assert.IsTrue(root.Q<VisualElement>("barHP__fill").ClassListContains("l2-bar-percent-fill"));
    }

    [Test]
    public void Native_TargetWindow_Ui_Core_has_no_layout_apply_or_bring_to_front()
    {
        string source = File.ReadAllText(Path.Combine(Application.dataPath, "Scripts/UI/Game/TargetWindow.Ui.Core.cs"));
        StringAssert.DoesNotContain("InterludeWindowLayout.", source);
        StringAssert.DoesNotContain("BringToFront", source);
    }

    [Test]
    public void Native_TargetStatusWnd_paint_root_gutter_attaches_twelve_px_rail()
    {
        VisualElement root = LoadTargetWnd();
        root.style.width = 176f;
        root.style.height = 46f;
        VisualElement rail = InterludeHudLeftFrameRail.PaintRootGutter(root, "TargetStatusWnd");
        Assert.IsNotNull(rail);
        Assert.AreEqual(0f, rail.style.left.value.value, 0.01f);
        Assert.AreEqual(12f, rail.style.width.value.value, 0.01f);
    }

    [Test]
    public void Native_Uss_declares_compact_and_expanded_heights_and_plate_swap_without_inline_display()
    {
        string uss = File.ReadAllText(StyleSheetAssetPath);
        StringAssert.Contains(".target-window.expanded {", uss);
        StringAssert.Contains("height: 76px", uss);
        StringAssert.Contains(".il-native-target-window .il-native-target-plate-compact", uss);
        StringAssert.Contains(".il-native-target-window.expanded .il-native-target-plate-expanded", uss);
        StringAssert.Contains("left: 50%", uss);
        StringAssert.Contains("translate: -50% 0", uss);

        StringAssert.DoesNotContain("style=\"display: none\"", File.ReadAllText(
            Path.Combine(Application.dataPath, "Resources/Data/UI/_Elements/Game/TargetWindow.uxml")));
        VisualElement root = LoadTargetWnd();
        Assert.IsFalse(root.ClassListContains("expanded"));
        root.AddToClassList("expanded");
        Assert.IsTrue(root.ClassListContains("expanded"));
    }

    [Test]
    public void Native_Uss_authors_hp_bar_textures_and_six_px_height()
    {
        string uss = File.ReadAllText(StyleSheetAssetPath);
        StringAssert.Contains(".il-native-target-hp {", uss);
        StringAssert.Contains("Target_Interlude_SmallWnd_HpBar_Back", uss);
        StringAssert.Contains("Target_Interlude_SmallWnd_HpBar", uss);
        StringAssert.Contains("height: 6px", Rule(uss, ".il-native-target-hp"));
    }

    [Test]
    public void Expanded_player_with_hidden_hp_bar_keeps_clan_rows_at_authored_offsets()
    {
        using NativeHarness h = NativeHarness.Create();
        TargetData self = NativeHarness.TargetFor(TargetKind.Self);
        h.Bind(self);
        h.Invoke("SetExpanded", true);
        h.Invoke("ReapplyTargetPresentation");
        Assert.IsTrue(h.Ele.ClassListContains("expanded"));

        h.Invoke("TooogleHide", true);
        VisualElement hpSlot = h.Ele.Q("barHP_slot");
        Assert.IsNotNull(hpSlot);
        Assert.AreEqual(DisplayStyle.Flex, hpSlot.resolvedStyle.display, "HP slot must stay in layout when gauge hidden");
        Assert.AreEqual(DisplayStyle.None, h.Ele.Q("barHP").style.display.value);

        string uss = File.ReadAllText(StyleSheetAssetPath);
        AssertCssPx(uss, ".il-native-target-expanded-body", "top", 40f);
        AssertCssPx(uss, ".il-native-target-clan-row-pledge", "top", 0f);
        AssertCssPx(uss, ".il-native-target-clan-row-ally", "top", 16f);
        AssertCssPx(uss, ".il-native-target-clan-rows", "left", 2f);
        const float labelX = 12f + 6f + 2f;
        Assert.AreEqual(20f, labelX);
        Assert.AreEqual(TargetWindow.PledgeNameNoCrestLeftPx, labelX + 25f);
    }

    [Test]
    public void Native_plates_and_labels_ignore_pointer_while_controls_pick()
    {
        VisualElement root = LoadTargetWnd();
        InterludeHudLeftFrameRail.PaintRootGutter(root, "TargetStatusWnd");
        Assert.AreEqual(PickingMode.Position, root.Q<Button>("btnClose").pickingMode);
        Assert.AreEqual(PickingMode.Position, root.Q<Button>("ExpandBtn").pickingMode);
        Assert.AreEqual(PickingMode.Ignore, root.Q("BackTex").pickingMode);
        Assert.AreEqual(PickingMode.Ignore, root.Q<Label>("UserName").pickingMode);
        Assert.AreEqual(PickingMode.Ignore, root.Q("barHP__fill").pickingMode);
        Assert.AreEqual(PickingMode.Position, root.Q("NpcInfo").pickingMode);
    }

    [Test]
    public void BuildPropertyTooltip_missing_skillname_logs_and_returns_empty()
    {
        LogAssert.Expect(LogType.Error, "[TargetWindow] skillname missing for npc property skillId=9999 level=2 npcId=20433");
        Assert.AreEqual(string.Empty, TargetWindow.BuildPropertyTooltip(null, 9999, 2, 20433));

        var empty = new SkillNameData { Id = 1, Level = 1, Name = " ", Desc = "none" };
        LogAssert.Expect(LogType.Error, "[TargetWindow] skillname missing for npc property skillId=1 level=1 npcId=0");
        Assert.AreEqual(string.Empty, TargetWindow.BuildPropertyTooltip(empty, 1, 1, 0));
    }

    static string Rule(string uss, string selector)
    {
        int start = uss.IndexOf(selector + " {", System.StringComparison.Ordinal);
        Assert.GreaterOrEqual(start, 0, "missing USS rule " + selector);
        int end = uss.IndexOf('}', start);
        return uss.Substring(start, end - start);
    }

    static void AssertCssPx(string uss, string selector, string property, float expectedPx)
    {
        string block = Rule(uss, selector);
        int idx = block.IndexOf(property + ":", System.StringComparison.Ordinal);
        Assert.GreaterOrEqual(idx, 0, "Missing " + property + " in " + selector);
        string tail = block.Substring(idx);
        var match = System.Text.RegularExpressions.Regex.Match(tail, property + @"\s*:\s*([0-9.]+)(?:px)?\s*;");
        Assert.IsTrue(match.Success);
        float actual = float.Parse(match.Groups[1].Value, System.Globalization.CultureInfo.InvariantCulture);
        Assert.AreEqual(expectedPx, actual, 0.01f);
    }

    sealed class NativeHarness : System.IDisposable
    {
        GameObject _go;
        public TargetWindow Window;
        public VisualElement Ele;

        public static NativeHarness Create()
        {
            VisualElement ele = LoadTargetWnd();
            var h = new NativeHarness();
            h._go = new GameObject("TargetWindowNativeHarness");
            h.Window = h._go.AddComponent<TargetWindow>();
            h.Ele = ele;
            SetField(h.Window, "_windowEle", ele);
            SetField(h.Window, "_expandButton", ele.Q<Button>("ExpandBtn"));
            SetField(h.Window, "_propertiesRow", ele.Q<VisualElement>("NpcInfo"));
            SetField(h.Window, "_effectsRow", ele.Q<VisualElement>("EffectsRow"));
            SetField(h.Window, "_HPBarBG", ele.Q<VisualElement>("barHP"));
            SetField(h.Window, "_HPBar", ele.Q<VisualElement>("barHP__fill"));
            SetField(h.Window, "_clanRows", ele.Q<VisualElement>("ClanRows"));
            h.Bind(null);
            return h;
        }

        public static TargetData TargetFor(TargetKind kind)
        {
            if (kind == TargetKind.None)
                return null;
            var identity = new EntityIdentity
            {
                Id = 42_001,
                EntityType = EntityType.User,
                Owned = true,
                Name = "Self",
                ClanId = 0,
            };
            var data = new TargetData(null);
            SetField(data, "_identity", identity);
            return data;
        }

        public void Bind(TargetData data)
        {
            MethodInfo mi = typeof(TargetWindow).GetMethod("BindTarget",
                BindingFlags.Instance | BindingFlags.NonPublic);
            mi.Invoke(Window, new object[] { data });
        }

        public void Invoke(string method, params object[] args)
        {
            MethodInfo mi = typeof(TargetWindow).GetMethod(method,
                BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.IsNotNull(mi, method);
            mi.Invoke(Window, args);
        }

        public void Dispose()
        {
            if (_go != null)
                Object.DestroyImmediate(_go);
        }

        static void SetField(object target, string field, object value)
        {
            System.Type t = target.GetType();
            while (t != null)
            {
                FieldInfo fi = t.GetField(field, BindingFlags.Instance | BindingFlags.NonPublic);
                if (fi != null)
                {
                    fi.SetValue(target, value);
                    return;
                }
                t = t.BaseType;
            }
            Assert.Fail("Field '" + field + "' not found on " + target.GetType().Name);
        }
    }
}