using System.IO;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.UIElements;

/// <summary>
/// #2495 TargetWindow: Clan / Ally rows overflow below the bottom border when expanded.
/// Sources:
/// - Interlude TargetStatusWnd.uc HandleTargetUpdate (txtPledge y=43, txtAlliance y=59, no-crest x=45,
///   SetExpandMode toggles BackTex / BackExpTex).
/// - interface.xdat TargetStatusWnd (WindowLayouts.json): BackTex 46 px, BackExpTex using
///   Status_Interlude_Smallwindow2_Back1/2 + Target_Interlude_SmallWindow2_Back3_ex (opaque rows 0..75 = 76 px),
///   txtPledge/txtPledgeName/txtAlliance/txtPledgeAllianceName are autosize=1 TextBoxes with height=0.
/// </summary>
public sealed class TargetWindowClanAllyExpanded2495EditModeTests
{
    static readonly string[] PledgeControlNames =
    {
        "txtPledge", "txtPledgeName", "txtAlliance", "txtPledgeAllianceName",
    };

    [SetUp]
    public void SetUp()
    {
        InterludeWindowLayout.ResetForEditModeTests();
    }

    [Test]
    public void AutosizeZeroHeightPledgeLabelsUseAutoHeightAnd9PxFont()
    {
        var host = new VisualElement { name = "TargetStatusWnd" };
        Assert.IsTrue(InterludeWindowLayout.Apply(host, "TargetStatusWnd"));

        foreach (string name in PledgeControlNames)
        {
            var label = host.Q<Label>(name);
            Assert.IsNotNull(label, "missing xdat TextBox " + name);
            Assert.AreEqual(
                StyleKeyword.Auto,
                label.style.height.keyword,
                name + " has autosize=1 height=0 in xdat; stretching to parent height with MiddleLeft pushes text below the 76 px border");
            Assert.AreEqual(9f, label.style.fontSize.value.value, 0.01f,
                name + " must use Interlude 9 px Tahoma face");
        }

        Assert.AreEqual(43f, host.Q<Label>("txtPledge").style.top.value.value, 0.01f);
        Assert.AreEqual(43f, host.Q<Label>("txtPledgeName").style.top.value.value, 0.01f);
        Assert.AreEqual(59f, host.Q<Label>("txtAlliance").style.top.value.value, 0.01f);
        Assert.AreEqual(59f, host.Q<Label>("txtPledgeAllianceName").style.top.value.value, 0.01f);

        Assert.AreEqual(StyleKeyword.Auto, host.Q<Label>("txtPledgeName").style.width.keyword);
        Assert.AreEqual(StyleKeyword.Auto, host.Q<Label>("txtPledgeAllianceName").style.width.keyword);
    }

    [Test]
    public void TargetWindowExpandedAndCollapsedPlayerPledgeStaysInsideFrame()
    {
        var template = Resources.Load<VisualTreeAsset>("Data/UI/_Elements/Game/TargetWindow");
        Assert.IsNotNull(template, "TargetWindow.uxml missing");

        VisualElement windowEle = template.Instantiate()[0];
        Assert.IsTrue(InterludeWindowLayout.Apply(windowEle, "TargetStatusWnd"));

        var go = new GameObject("TargetWindow2495Test");
        try
        {
            TargetWindow tw = go.AddComponent<TargetWindow>();
            SetPrivateField(tw, "_windowEle", windowEle);
            SetPrivateField(tw, "_expandButton", windowEle.Q<Button>("ExpandBtn"));
            SetPrivateField(tw, "_propertiesRow", windowEle.Q<VisualElement>("NpcInfo"));

            var targetData = new TargetData(null);
            SetPrivateField(targetData, "_identity", new EntityIdentity
            {
                Id = 1001,
                EntityType = EntityType.User,
                Owned = true,
                Name = "TestPlayer",
                ClanId = 0,
            });

            InvokePrivate(tw, "BindPledge", targetData);

            // Collapsed state: 46 px plate, BackTex visible, BackExpTex + pledge controls hidden.
            Assert.IsFalse(windowEle.ClassListContains("expanded"), "collapsed TargetWindow must not have .expanded");
            Assert.AreEqual(46f, windowEle.style.height.value.value, 0.01f, "collapsed height must be 46 px");
            Assert.AreEqual(DisplayStyle.Flex, windowEle.Q("BackTex").style.display.value);
            Assert.AreEqual(DisplayStyle.None, windowEle.Q("BackExpTex").style.display.value);
            foreach (string name in PledgeControlNames)
                Assert.AreEqual(DisplayStyle.None, windowEle.Q(name).style.display.value, name + " must stay hidden when collapsed");

            // Expand player target: 76 px Smallwindow2 plate, BackExpTex visible & sized to 76 px, Clan/Ally visible inside bounds.
            InvokePrivate(tw, "SetExpanded", true);
            InvokePrivate(tw, "RefreshPledgeControls");
            InvokePrivate(tw, "RefreshPlateHeight");

            Assert.IsTrue(windowEle.ClassListContains("expanded"), "expanded TargetWindow must have .expanded");
            Assert.AreEqual(TargetWindow.ExpandedPlateHeightPx, windowEle.style.height.value.value, 0.01f,
                "expanded height must match 76 px Smallwindow2 plate");
            Assert.AreEqual(DisplayStyle.None, windowEle.Q("BackTex").style.display.value);

            VisualElement backExp = windowEle.Q("BackExpTex");
            Assert.AreEqual(DisplayStyle.Flex, backExp.style.display.value);
            Assert.AreEqual(TargetWindow.ExpandedPlateHeightPx, backExp.style.height.value.value, 0.01f,
                "BackExpTex must grow to 76 px immediately on expand");
            Assert.AreEqual(TargetWindow.ExpandedPlateHeightPx, backExp.Q("BackExpTex2").style.height.value.value, 0.01f,
                "BackExpTex2 middle strip must grow to 76 px immediately on expand");

            const float MaxLineHeightPx = 14f; // 9 px Tahoma line fits well within 16 px row pitch.
            foreach (string name in PledgeControlNames)
            {
                var label = windowEle.Q<Label>(name);
                Assert.IsNotNull(label, "missing " + name);
                Assert.AreEqual(DisplayStyle.Flex, label.style.display.value, name + " must be visible when expanded");
                Assert.AreEqual(StyleKeyword.Auto, label.style.height.keyword, name + " must use auto height");
                float top = label.style.top.value.value;
                Assert.LessOrEqual(top + MaxLineHeightPx, TargetWindow.ExpandedPlateHeightPx,
                    name + " (top=" + top + ") must stay inside the 76 px expanded frame");
            }

            Label pledgeName = windowEle.Q<Label>("txtPledgeName");
            Label allyName = windowEle.Q<Label>("txtPledgeAllianceName");
            Assert.AreEqual(TargetWindow.NoClanText, pledgeName.text);
            Assert.AreEqual(TargetWindow.NoAllianceText, allyName.text);
            Assert.AreEqual(TargetWindow.PledgeNameNoCrestLeftPx, pledgeName.style.left.value.value, 0.01f);
            Assert.AreEqual(TargetWindow.PledgeNameNoCrestLeftPx, allyName.style.left.value.value, 0.01f);

            // Collapse back: returns to 46 px plate and hides pledge controls.
            InvokePrivate(tw, "SetExpanded", false);
            InvokePrivate(tw, "RefreshPledgeControls");
            InvokePrivate(tw, "RefreshPlateHeight");

            Assert.IsFalse(windowEle.ClassListContains("expanded"));
            Assert.AreEqual(46f, windowEle.style.height.value.value, 0.01f);
            Assert.AreEqual(DisplayStyle.Flex, windowEle.Q("BackTex").style.display.value);
            Assert.AreEqual(DisplayStyle.None, windowEle.Q("BackExpTex").style.display.value);
            foreach (string name in PledgeControlNames)
                Assert.AreEqual(DisplayStyle.None, windowEle.Q(name).style.display.value);
        }
        finally
        {
            Object.DestroyImmediate(go);
        }
    }

    [Test]
    public void ExpandedPlateHeightMatchesUssRule()
    {
        string ussPath = Path.Combine(Application.dataPath, "Resources/Data/UI/_Elements/L2StyleSheet.uss");
        string uss = File.ReadAllText(ussPath);
        int start = uss.IndexOf(".target-window.expanded {", System.StringComparison.Ordinal);
        Assert.GreaterOrEqual(start, 0);
        int end = uss.IndexOf('}', start);
        string rule = uss.Substring(start, end - start);
        StringAssert.Contains("height: 76px", rule);
        Assert.AreEqual(76f, TargetWindow.ExpandedPlateHeightPx, 0.01f);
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
