using NUnit.Framework;
using UnityEngine;
using UnityEngine.UIElements;

/// <summary>
/// #2625: Clan/Ally (txtPledge/txtAlliance + names) must never leak below the collapsed
/// TargetStatusWnd plate on an NPC target — on first bind and after switching from an
/// expanded clanned player. Complements <see cref="TargetWindowLayoutEditModeTests"/>.
/// </summary>
public sealed class TargetWindowClanAllyLeak2625EditModeTests
{
    const int LocalObjectId = 42_001;

    [SetUp]
    public void SetUp()
    {
        InterludeWindowLayout.ResetForEditModeTests();
        TargetKindResolver.ResolveLocalPlayerObjectId = () => LocalObjectId;
    }

    [Test]
    public void FirstBindCollapsedNpc_ClanAllyHiddenEmptyAndPlateCompact()
    {
        using (Harness h = Harness.Create())
        {
            h.Bind(Npc());
            AssertNoClanAllyLeak(h, "first NPC bind");
        }
    }

    [Test]
    public void ExpandedClannedPlayerThenNpc_ClanAllyHiddenAndCleared()
    {
        using (Harness h = Harness.Create())
        {
            h.Bind(Player());
            h.Invoke("SetExpanded", true);
            h.Invoke("ReapplyTargetPresentation");
            Assert.AreEqual(DisplayStyle.Flex, h.Ele.Q("txtPledge").style.display.value, "precondition: expanded player shows Clan");
            Assert.IsTrue(h.Ele.ClassListContains("expanded"), "precondition: expanded plate");

            h.Bind(Npc());
            AssertNoClanAllyLeak(h, "expanded player -> NPC", plateStaysExpanded: true);

            // Re-binding the same NPC every FixedUpdate must stay stable.
            h.Bind(Npc());
            AssertNoClanAllyLeak(h, "NPC rebind", plateStaysExpanded: true);
        }
    }

    [Test]
    public void CollapsedPlayerThenNpcThenPlayer_ClanAllyNeverVisibleWhileCollapsed()
    {
        using (Harness h = Harness.Create())
        {
            h.Bind(Player());
            AssertClanAllyHidden(h, "collapsed player");
            h.Bind(Npc());
            AssertNoClanAllyLeak(h, "collapsed player -> NPC");
            h.Bind(Player());
            AssertClanAllyHidden(h, "NPC -> collapsed player");
        }
    }

    static void AssertClanAllyHidden(Harness h, string context)
    {
        foreach (string name in TargetWindow.PledgeAllianceControlNames)
        {
            VisualElement e = h.Ele.Q(name);
            Assert.IsNotNull(e, context + ": missing " + name);
            Assert.AreEqual(DisplayStyle.None, e.style.display.value, context + ": " + name + " visible");
        }
    }

    static void AssertNoClanAllyLeak(Harness h, string context, bool plateStaysExpanded = false)
    {
        AssertClanAllyHidden(h, context);
        foreach (string name in new[] { "txtPledgeName", "txtPledgeAllianceName" })
        {
            Label label = h.Ele.Q<Label>(name);
            Assert.IsNotNull(label, context + ": missing " + name);
            Assert.IsTrue(string.IsNullOrEmpty(label.text), context + ": " + name + " keeps stale text '" + label.text + "'");
        }
        if (plateStaysExpanded)
        {
            // Retail keeps m_bExpand across target changes and the expanded frame is expandExpHeight (76)
            // for every target (#2889), so the plate stays expanded; only clan/ally content must not leak.
            Assert.IsTrue(h.Ele.ClassListContains("expanded"), context + ": expanded frame stays expanded (retail m_bExpand)");
        }
        else
        {
            Assert.IsFalse(h.Ele.ClassListContains("expanded"), context + ": plate stayed expanded");
        }
        Assert.AreEqual(DisplayStyle.None, h.Ele.Q("NpcInfo").style.display.value, context + ": NpcInfo row visible");
    }

    static TargetData Player()
    {
        var identity = new EntityIdentity
        {
            Id = LocalObjectId + 99,
            EntityType = EntityType.Player,
            Name = "ClannedPlayer",
            ClanId = 7001,
        };
        return Wrap(identity);
    }

    static TargetData Npc()
    {
        var identity = new EntityIdentity
        {
            Id = 501,
            EntityType = EntityType.NPC,
            NpcId = 30001,
            Name = "Auctioneer",
        };
        return Wrap(identity);
    }

    static TargetData Wrap(EntityIdentity identity)
    {
        var data = new TargetData(null);
        SetField(data, "_identity", identity);
        return data;
    }

    static void SetField(object target, string field, object value)
    {
        System.Type t = target.GetType();
        while (t != null)
        {
            var fi = t.GetField(field, System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
            if (fi != null) { fi.SetValue(target, value); return; }
            t = t.BaseType;
        }
        Assert.Fail("Field '" + field + "' not found on " + target.GetType().Name);
    }

    sealed class Harness : System.IDisposable
    {
        GameObject _go;
        public TargetWindow Window;
        public VisualElement Ele;

        public static Harness Create()
        {
            var template = Resources.Load<VisualTreeAsset>("Data/UI/_Elements/Game/TargetWindow");
            Assert.IsNotNull(template);
            VisualElement ele = template.Instantiate().Q("TargetStatusWnd");
            Assert.IsNotNull(ele);
            var h = new Harness();
            h._go = new GameObject("TargetWindowClanAllyLeak2625");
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

        public void Bind(TargetData data)
        {
            var mi = typeof(TargetWindow).GetMethod("BindTarget",
                System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic,
                null, new[] { typeof(TargetData) }, null);
            Assert.IsNotNull(mi);
            mi.Invoke(Window, new object[] { data });
        }

        public void Invoke(string method, params object[] args)
        {
            var mi = typeof(TargetWindow).GetMethod(method,
                System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
            Assert.IsNotNull(mi, method);
            mi.Invoke(Window, args);
        }

        public void Dispose()
        {
            if (_go != null)
                Object.DestroyImmediate(_go);
        }
    }
}
