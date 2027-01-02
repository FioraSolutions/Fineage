using System.IO;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.UIElements;

/// <summary>
/// #2495 TargetWindow: Clan / Ally rows stay inside the expanded 76 px plate (native UXML + USS).
/// </summary>
public sealed class TargetWindowClanAllyExpanded2495EditModeTests
{
    static readonly string[] PledgeControlNames =
    {
        "txtPledge", "txtPledgeName", "txtAlliance", "txtPledgeAllianceName",
    };

    const string StyleSheetAssetPath = "Assets/Resources/Data/UI/_Elements/L2StyleSheet.uss";

    const int LocalObjectId = 42_501;

    [SetUp]
    public void SetUp()
    {
        InterludeWindowLayout.ResetForEditModeTests();
        TargetKindResolver.ResolveLocalPlayerObjectId = () => LocalObjectId;
        var table = new SysStringTable();
        TablePacketServices.Bind(sysStrings: table);
        table.Initialize();
        FineageLocalization.EnsureLoaded();
    }

    [TearDown]
    public void TearDown()
    {
        TargetKindResolver.ResolveLocalPlayerObjectId = null;
        TablePacketServices.Bind(sysStrings: null);
    }

    static VisualElement LoadTargetWnd()
    {
        VisualTreeAsset template = Resources.Load<VisualTreeAsset>("Data/UI/_Elements/Game/TargetWindow");
        Assert.IsNotNull(template);
        VisualElement root = template.Instantiate().Q("TargetStatusWnd");
        Assert.IsNotNull(root);
        return root;
    }

    [Test]
    public void Native_pledge_labels_use_nine_px_font_and_flex_row_layout()
    {
        VisualElement root = LoadTargetWnd();
        string uss = File.ReadAllText(StyleSheetAssetPath);

        foreach (string name in PledgeControlNames)
        {
            Label label = root.Q<Label>(name);
            Assert.IsNotNull(label, "missing " + name);
            Assert.AreEqual(StyleKeyword.Null, label.style.height.keyword,
                name + " height comes from USS, not inline (xdat autosize)");
        }

        StringAssert.Contains("font-size: 9px", Rule(uss, ".il-native-target-clan-label"));
        StringAssert.Contains("width: 25px", Rule(uss, ".il-native-target-clan-label"));
        AssertClanRowHorizontalOffsets(uss);
        StringAssert.Contains("top: 0", Rule(uss, ".il-native-target-clan-row-pledge"));
        StringAssert.Contains("top: 16px", Rule(uss, ".il-native-target-clan-row-ally"));
        AssertCssPx(uss, ".il-native-target-expanded-body", "top", 40f);
    }

    [Test]
    public void TargetWindowExpandedAndCollapsedPlayerPledgeStaysInsideFrame()
    {
        var host = new VisualElement();
        host.style.width = 1920f;
        host.style.height = 1080f;
        var go = new GameObject("TargetWindow2495Test");
        try
        {
            TargetWindow tw = go.AddComponent<TargetWindow>();
            tw.BuildForEditModeTests(host);
            VisualElement windowEle = (VisualElement)typeof(TargetWindow)
                .GetField("_windowEle", BindingFlags.Instance | BindingFlags.NonPublic)
                .GetValue(tw);
            Assert.IsNotNull(windowEle);

            var targetData = new TargetData(null);
            SetPrivateField(targetData, "_identity", new EntityIdentity
            {
                Id = LocalObjectId,
                EntityType = EntityType.User,
                Owned = true,
                Name = "TestPlayer",
                ClanId = 0,
            });

            InvokePrivate(tw, "BindTarget", targetData);

            Assert.IsFalse(windowEle.ClassListContains("expanded"), "collapsed TargetWindow must not have .expanded");
            foreach (string name in PledgeControlNames)
                Assert.AreEqual(DisplayStyle.None, windowEle.Q(name).style.display.value, name + " must stay hidden when collapsed");

            InvokePrivate(tw, "SetExpanded", true);
            InvokePrivate(tw, "ReapplyTargetPresentation");

            Assert.IsTrue(windowEle.ClassListContains("expanded"), "expanded TargetWindow must have .expanded");

            const float MaxLineHeightPx = 14f;
            const float ExpandedTopPx = 40f;
            foreach (string name in PledgeControlNames)
            {
                Label label = windowEle.Q<Label>(name);
                Assert.IsNotNull(label, "missing " + name);
                Assert.AreEqual(DisplayStyle.Flex, label.style.display.value, name + " must be visible when expanded");
                Assert.AreEqual(StyleKeyword.Null, label.style.height.keyword, name + " height from USS");
            }

            float pledgeRowTop = ExpandedTopPx + 3f;
            float allyRowTop = pledgeRowTop + 16f;
            Assert.LessOrEqual(pledgeRowTop + MaxLineHeightPx, TargetWindow.ExpandedPlateHeightPx);
            Assert.LessOrEqual(allyRowTop + MaxLineHeightPx, TargetWindow.ExpandedPlateHeightPx);

            Label pledgeName = windowEle.Q<Label>("txtPledgeName");
            Label allyName = windowEle.Q<Label>("txtPledgeAllianceName");
            Assert.AreEqual(TargetWindow.ResolveNoClanPlaceholder(), pledgeName.text);
            Assert.AreEqual(TargetWindow.ResolveNoAlliancePlaceholder(), allyName.text);
            StringAssert.Contains("width: 25px", Rule(File.ReadAllText(StyleSheetAssetPath), ".il-native-target-clan-label"));

            InvokePrivate(tw, "SetExpanded", false);
            InvokePrivate(tw, "ReapplyTargetPresentation");

            Assert.IsFalse(windowEle.ClassListContains("expanded"));
            foreach (string name in PledgeControlNames)
                Assert.AreEqual(DisplayStyle.None, windowEle.Q(name).style.display.value);
        }
        finally
        {
            Object.DestroyImmediate(go);
        }
    }

    [Test]
    public void ExpandedPlateHeightMatchesUssRule_and_plate_swap_is_class_driven()
    {
        string uss = File.ReadAllText(StyleSheetAssetPath);
        int start = uss.IndexOf(".target-window.expanded {", System.StringComparison.Ordinal);
        Assert.GreaterOrEqual(start, 0);
        int end = uss.IndexOf('}', start);
        string rule = uss.Substring(start, end - start);
        StringAssert.Contains("height: 76px", rule);
        Assert.AreEqual(76f, TargetWindow.ExpandedPlateHeightPx, 0.01f);

        StringAssert.Contains(".il-native-target-window.expanded .il-native-target-plate-compact", uss);
        StringAssert.Contains("display: none", Rule(uss, ".il-native-target-window.expanded .il-native-target-plate-compact"));
        StringAssert.Contains("display: flex", Rule(uss, ".il-native-target-window.expanded .il-native-target-plate-expanded"));
    }

    static string Rule(string uss, string selector)
    {
        int start = uss.IndexOf(selector + " {", System.StringComparison.Ordinal);
        Assert.GreaterOrEqual(start, 0, "missing USS rule " + selector);
        int end = uss.IndexOf('}', start);
        return uss.Substring(start, end - start);
    }

    static void AssertClanRowHorizontalOffsets(string uss)
    {
        const float PlateInsetPx = 12f;
        AssertCssPx(uss, ".il-native-target-expanded-body", "left", 6f);
        AssertCssPx(uss, ".il-native-target-clan-rows", "left", 2f);
        AssertCssPx(uss, ".il-native-target-clan-label", "width", 25f);
        float labelX = PlateInsetPx + 6f + 2f;
        Assert.AreEqual(20f, labelX, 0.01f, "Clan/Ally labels at xdat x=20");
        Assert.AreEqual(TargetWindow.PledgeNameNoCrestLeftPx, labelX + 25f, 0.01f, "pledge names at x=45 without crest");
    }

    static void AssertCssPx(string uss, string selector, string property, float expectedPx)
    {
        string block = Rule(uss, selector);
        var match = System.Text.RegularExpressions.Regex.Match(
            block,
            property + @"\s*:\s*([0-9.]+)(?:px)?\s*;");
        Assert.IsTrue(match.Success, "Missing " + property + " in " + selector);
        float actual = float.Parse(match.Groups[1].Value, System.Globalization.CultureInfo.InvariantCulture);
        Assert.AreEqual(expectedPx, actual, 0.01f);
    }

    static void SetPrivateField(object target, string fieldName, object value)
    {
        System.Type type = target.GetType();
        while (type != null)
        {
            FieldInfo fi = type.GetField(fieldName, BindingFlags.Instance | BindingFlags.NonPublic);
            if (fi != null)
            {
                fi.SetValue(target, value);
                return;
            }
            type = type.BaseType;
        }
        Assert.Fail("Field '" + fieldName + "' not found on " + target.GetType().Name);
    }

    static void InvokePrivate(object target, string methodName, params object[] args)
    {
        MethodInfo mi = target.GetType().GetMethod(methodName, BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);
        Assert.IsNotNull(mi, "Method '" + methodName + "' not found on " + target.GetType().Name);
        mi.Invoke(target, args);
    }
}