using System.Collections.Generic;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.UIElements;

/// <summary>
/// TargetWindow layout: <see cref="TargetKind"/> classification and idempotent <see cref="TargetWindow.ApplyLayout"/>.
/// </summary>
public sealed class TargetWindowLayoutEditModeTests
{
    const int LocalObjectId = 42_001;

    [SetUp]
    public void SetUp()
    {
        InterludeWindowLayout.ResetForEditModeTests();
        TargetKindResolver.ResolveLocalPlayerObjectId = () => LocalObjectId;
    }

    [TearDown]
    public void TearDown() { }

    [Test]
    public void TargetKindResolver_ClassifiesFromIdentityData()
    {
        var self = new EntityIdentity { Id = LocalObjectId, EntityType = EntityType.User };
        Assert.AreEqual(TargetKind.Self, TargetKindResolver.Resolve(self));

        var player = new EntityIdentity { Id = LocalObjectId + 1, EntityType = EntityType.Player };
        Assert.AreEqual(TargetKind.Player, TargetKindResolver.Resolve(player));

        var mob = new EntityIdentity { Id = 9, EntityType = EntityType.Monster, NpcId = 20433 };
        Assert.AreEqual(TargetKind.Mob, TargetKindResolver.Resolve(mob));

        var npc = new EntityIdentity { Id = 10, EntityType = EntityType.NPC, NpcId = 30001 };
        Assert.AreEqual(TargetKind.Npc, TargetKindResolver.Resolve(npc));

        var summon = new EntityIdentity
        {
            Id = 11,
            EntityType = EntityType.Monster,
            NpcId = 12077,
            SummonState = 2,
        };
        Assert.AreEqual(TargetKind.Summon, TargetKindResolver.Resolve(summon));

        Assert.AreEqual(TargetKind.None, TargetKindResolver.Resolve(null));
    }

    [Test]
    public void FirstBindDirectlyToMob_HidesAllPledgeAndAllianceControls()
    {
        using TestHarness harness = CreateHarness();
        TargetData mob = TargetDataFor(TargetKind.Mob);
        harness.Bind(mob);
        AssertPledgeAllianceHidden(harness.WindowEle, "first mob bind");
        // The right-cap chevron is drawn for every target, so its hit area is shown for mobs too (#2873).
        AssertExpandButton(harness.WindowEle, DisplayStyle.Flex);
    }

    [Test]
    public void AllTargetKindTransitions_Collapsed_HidePledgeAllianceUnlessNone()
    {
        TargetKind[] kinds = { TargetKind.None, TargetKind.Self, TargetKind.Player, TargetKind.Npc, TargetKind.Mob };
        using TestHarness harness = CreateHarness();

        for (int from = 0; from < kinds.Length; from++)
        {
            for (int to = 0; to < kinds.Length; to++)
            {
                TargetKind fromKind = kinds[from];
                TargetKind toKind = kinds[to];
                harness.Bind(TargetDataFor(fromKind));
                harness.Bind(TargetDataFor(toKind));

                AssertPledgeAllianceHidden(
                    harness.WindowEle,
                    "transition " + fromKind + " -> " + toKind);

                DisplayStyle expandExpected = toKind == TargetKind.None
                    ? DisplayStyle.None
                    : DisplayStyle.Flex;
                AssertExpandButton(harness.WindowEle, expandExpected,
                    "transition " + fromKind + " -> " + toKind);
            }
        }
    }

    [Test]
    public void PlayerExpandedTransition_ShowsPledgeAllianceTextHidesCrests()
    {
        using TestHarness harness = CreateHarness();
        harness.Bind(TargetDataFor(TargetKind.Mob));
        harness.Bind(TargetDataFor(TargetKind.Player));
        InvokePrivate(harness.Window, "SetExpanded", true);
        InvokePrivate(harness.Window, "ReapplyTargetPresentation");

        foreach (string name in new[] { "txtPledge", "txtPledgeName", "txtAlliance", "txtPledgeAllianceName" })
        {
            Assert.AreEqual(
                DisplayStyle.Flex,
                harness.WindowEle.Q(name).style.display.value,
                name + " visible on expanded player after mob");
        }

        foreach (string name in new[] { "texPledgeCrest", "texPledgeAllianceCrest" })
        {
            Assert.AreEqual(
                DisplayStyle.None,
                harness.WindowEle.Q(name).style.display.value,
                name + " stays hidden until crest pipeline exists");
        }
    }

    [Test]
    public void NoPledgeOrAllianceNamedControlLeaksVisibleOnNonPlayerKinds()
    {
        TargetKind[] collapsedNonPlayerPledge = { TargetKind.None, TargetKind.Self, TargetKind.Npc, TargetKind.Mob };
        using TestHarness harness = CreateHarness();

        List<VisualElement> discovered = new List<VisualElement>();
        CollectPledgeAllianceNamed(harness.WindowEle, discovered);
        Assert.GreaterOrEqual(discovered.Count, TargetWindow.PledgeAllianceControlNames.Length,
            "layout extract must expose pledge/alliance controls for governance");

        foreach (TargetKind kind in collapsedNonPlayerPledge)
        {
            harness.Bind(TargetDataFor(kind));
            foreach (VisualElement element in discovered)
            {
                Assert.AreEqual(
                    DisplayStyle.None,
                    element.style.display.value,
                    element.name + " must stay hidden for " + kind + " while collapsed");
            }
        }
    }

    static void CollectPledgeAllianceNamed(VisualElement root, List<VisualElement> into)
    {
        if (root == null)
            return;
        string name = root.name;
        if (!string.IsNullOrEmpty(name) &&
            (name.Contains("Pledge") || name.Contains("Alliance")))
            into.Add(root);
        int count = root.hierarchy.childCount;
        for (int i = 0; i < count; i++)
            CollectPledgeAllianceNamed(root.hierarchy[i], into);
    }

    sealed class TestHarness : System.IDisposable
    {
        readonly GameObject _go;
        public TargetWindow Window { get; }
        public VisualElement WindowEle { get; }

        public TestHarness(TargetWindow window, VisualElement windowEle, GameObject go)
        {
            Window = window;
            WindowEle = windowEle;
            _go = go;
        }

        public void Bind(TargetData data) => InvokePrivate(Window, "BindTarget", data);

        public void Dispose()
        {
            if (_go != null)
                Object.DestroyImmediate(_go);
        }
    }

    static TestHarness CreateHarness()
    {
        var template = Resources.Load<VisualTreeAsset>("Data/UI/_Elements/Game/TargetWindow");
        Assert.IsNotNull(template);
        VisualElement windowEle = template.Instantiate().Q("TargetStatusWnd");
        Assert.IsNotNull(windowEle, "TargetStatusWnd root");

        var go = new GameObject("TargetWindowLayoutTest");
        TargetWindow tw = go.AddComponent<TargetWindow>();
        SetPrivateField(tw, "_windowEle", windowEle);
        SetPrivateField(tw, "_expandButton", windowEle.Q<Button>("ExpandBtn"));
        SetPrivateField(tw, "_propertiesRow", windowEle.Q<VisualElement>("NpcInfo"));
        SetPrivateField(tw, "_effectsRow", windowEle.Q<VisualElement>("EffectsRow"));
        SetPrivateField(tw, "_HPBarBG", windowEle.Q<VisualElement>("barHP"));
        SetPrivateField(tw, "_HPBar", windowEle.Q<VisualElement>("barHP__fill"));
        SetPrivateField(tw, "_clanRows", windowEle.Q<VisualElement>("ClanRows"));

        InvokePrivate(tw, "BindTarget", new object[] { null });
        return new TestHarness(tw, windowEle, go);
    }

    static TargetData TargetDataFor(TargetKind kind)
    {
        if (kind == TargetKind.None)
            return null;

        var identity = new EntityIdentity();
        switch (kind)
        {
            case TargetKind.Self:
                identity.Id = LocalObjectId;
                identity.EntityType = EntityType.User;
                identity.Owned = true;
                identity.Name = "Self";
                break;
            case TargetKind.Player:
                identity.Id = LocalObjectId + 99;
                identity.EntityType = EntityType.Player;
                identity.Name = "OtherPlayer";
                break;
            case TargetKind.Npc:
                identity.Id = 501;
                identity.EntityType = EntityType.NPC;
                identity.NpcId = 30001;
                identity.Name = "VillageNpc";
                break;
            case TargetKind.Mob:
                identity.Id = 601;
                identity.EntityType = EntityType.Monster;
                identity.NpcId = 20433;
                identity.Name = "FesteringBat";
                break;
        }

        var data = new TargetData(null);
        SetPrivateField(data, "_identity", identity);
        return data;
    }

    static void AssertPledgeAllianceHidden(VisualElement host, string context)
    {
        foreach (string name in TargetWindow.PledgeAllianceControlNames)
        {
            VisualElement element = host.Q(name);
            Assert.IsNotNull(element, context + ": missing " + name);
            Assert.AreEqual(DisplayStyle.None, element.style.display.value, context + ": " + name);
        }
    }

    static void AssertExpandButton(VisualElement host, DisplayStyle expected, string context = null)
    {
        Button expand = host.Q<Button>("ExpandBtn");
        Assert.IsNotNull(expand);
        Assert.AreEqual(expected, expand.style.display.value, context);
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
        System.Type[] argTypes = new System.Type[args.Length];
        for (int i = 0; i < args.Length; i++)
            argTypes[i] = args[i]?.GetType() ?? typeof(object);
        MethodInfo mi = target.GetType().GetMethod(
            methodName,
            BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public,
            null,
            argTypes,
            null);
        if (mi == null && args.Length == 1 && args[0] == null)
        {
            mi = target.GetType().GetMethod(
                methodName,
                BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public,
                null,
                new[] { typeof(TargetData) },
                null);
        }
        Assert.IsNotNull(mi, "Method '" + methodName + "' not found on " + target.GetType().Name);
        mi.Invoke(target, args);
    }
}