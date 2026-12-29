using System.Reflection;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.UIElements;

/// <summary>
/// #3013: Interlude <c>GetTargetNameColor</c> seven-band table and TargetStatusWnd attackable vs peaceful styling.
/// </summary>
public sealed class TargetStatusWndNameColor3013EditModeTests
{
    [TearDown]
    public void TearDown()
    {
        NetNpcSession.Reset();
        DomainPacketServices.Bind(localPlayer: null);
        TargetKindResolver.ResolveLocalPlayerObjectId = null;
    }

    [TestCase(-10, "#ff0000")]
    [TestCase(-9, "#ff0000")]
    [TestCase(-8, "#ff9191")]
    [TestCase(-6, "#ff9191")]
    [TestCase(-5, "#fafe91")]
    [TestCase(-3, "#fafe91")]
    [TestCase(-2, "#dcdcdc")]
    [TestCase(0, "#dcdcdc")]
    [TestCase(1, "#dcdcdc")]
    [TestCase(2, "#dcdcdc")]
    [TestCase(3, "#a2ffab")]
    [TestCase(5, "#a2ffab")]
    [TestCase(6, "#a2a8fc")]
    [TestCase(8, "#a2a8fc")]
    [TestCase(9, "#0000ff")]
    [TestCase(10, "#0000ff")]
    public void GetHexFromLevelDiff_matches_nwindow_bands(int diff, string expected)
    {
        Assert.AreEqual(expected, InterludeTargetNameColor.GetHexFromLevelDiff(diff));
        Assert.AreEqual(expected, MyTargetSelectDto.ColorFromInterludeHint(diff));
    }

    [Test]
    public void ColorHint_zero_is_default_white_without_attackable_context()
    {
        Assert.AreEqual(InterludeTargetNameColor.NeutralBand, MyTargetSelectDto.ColorFromInterludeHint(0));
        Assert.AreEqual(
            InterludeTargetNameColor.DefaultWhite,
            TargetNameColorResolver.ResolveHex(TargetDataForNpcMerchant(), 0, null));
    }

    [Test]
    public void Attackable_mob_lvl2_vs_lvl1_gremlin_uses_neutral_band_not_blue()
    {
        using var harness = CreateTargetHarness(playerLevel: 2, mobLevel: 1, mobIsMonster: true);
        harness.Manager.SetTargetWithServerColorHint(new ObjectData(harness.MobGo), 1);
        harness.ApplyNameColorToLabel();
        Assert.AreEqual("#dcdcdc", harness.Manager.ResolveTargetDisplayNameHex());
        AssertLabelHex(harness.NameLabel, "#dcdcdc");
    }

    [Test]
    public void Peaceful_merchant_keeps_default_white_even_with_zero_hint()
    {
        using var harness = CreateTargetHarness(playerLevel: 40, mobLevel: 40, mobIsMonster: false);
        NetNpcSession.RememberNpc(harness.MobIdentity.Id, "Trader", attackable: false);
        harness.Manager.SetTargetWithServerColorHint(new ObjectData(harness.MobGo), 0);
        harness.ApplyNameColorToLabel();
        Assert.AreEqual(InterludeTargetNameColor.DefaultWhite, harness.Manager.ResolveTargetDisplayNameHex());
        AssertLabelHex(harness.NameLabel, "#ffffff");
    }

    [Test]
    public void Player_level_up_recalculates_selected_attackable_target_name_color()
    {
        using var harness = CreateTargetHarness(playerLevel: 2, mobLevel: 1, mobIsMonster: true);
        harness.Manager.SetTargetWithServerColorHint(new ObjectData(harness.MobGo), 1);
        Assert.AreEqual("#dcdcdc", harness.Manager.ResolveTargetDisplayNameHex());

        harness.Player.Stats.Level = 3;
        Assert.AreEqual("#dcdcdc", harness.Manager.ResolveTargetDisplayNameHex());

        harness.Player.Stats.Level = 4;
        harness.ApplyNameColorToLabel();
        Assert.AreEqual("#a2ffab", harness.Manager.ResolveTargetDisplayNameHex());
        AssertLabelHex(harness.NameLabel, "#a2ffab");
    }

    [Test]
    public void ShouldApplyLevelDiffNameColor_matches_hp_bar_attackable_branch()
    {
        var attackable = TargetDataForMonster(hideHpBar: false);
        var merchant = TargetDataForNpcMerchant();

        Assert.IsTrue(TargetWindow.ShouldApplyLevelDiffNameColor(attackable));
        Assert.IsFalse(TargetWindow.ShouldApplyLevelDiffNameColor(merchant));
    }

    static void AssertLabelHex(Label label, string hex)
    {
        Assert.IsNotNull(label);
        Color expected = ParseHex(hex);
        Color actual = label.style.color.value;
        Assert.AreEqual(expected.r, actual.r, 0.02f, "R " + hex);
        Assert.AreEqual(expected.g, actual.g, 0.02f, "G " + hex);
        Assert.AreEqual(expected.b, actual.b, 0.02f, "B " + hex);
    }

    static Color ParseHex(string hex)
    {
        ColorUtility.TryParseHtmlString(hex, out Color c);
        return c;
    }

    static TargetData TargetDataForMonster(bool hideHpBar)
    {
        var identity = new EntityIdentity
        {
            Id = 7001,
            EntityType = EntityType.Monster,
            NpcId = 18342,
            Name = "Gremlin",
        };
        if (hideHpBar)
            SetPrivateField(identity, "_isHideHpBar", true);
        var data = new TargetData(null);
        SetPrivateField(data, "_identity", identity);
        return data;
    }

    static TargetData TargetDataForNpcMerchant()
    {
        var identity = new EntityIdentity
        {
            Id = 8001,
            EntityType = EntityType.NPC,
            NpcId = 30001,
            Name = "Trader",
        };
        SetPrivateField(identity, "_isHideHpBar", true);
        NetNpcSession.RememberNpc(identity.Id, "Trader", attackable: false);
        var data = new TargetData(null);
        SetPrivateField(data, "_identity", identity);
        return data;
    }

    sealed class TargetHarness : System.IDisposable
    {
        public GameObject PlayerGo { get; }
        public GameObject MobGo { get; }
        public PlayerEntity Player { get; }
        public EntityIdentity MobIdentity { get; }
        public TargetManager Manager { get; }
        public Label NameLabel { get; }

        readonly GameObject _managerGo;

        public TargetHarness(GameObject playerGo, GameObject mobGo, PlayerEntity player, EntityIdentity mobIdentity,
            TargetManager manager, Label nameLabel, GameObject managerGo)
        {
            PlayerGo = playerGo;
            MobGo = mobGo;
            Player = player;
            MobIdentity = mobIdentity;
            Manager = manager;
            NameLabel = nameLabel;
            _managerGo = managerGo;
        }

        public void ApplyNameColorToLabel()
        {
            string hex = Manager.ResolveTargetDisplayNameHex();
            ColorUtility.TryParseHtmlString(hex, out Color color);
            NameLabel.style.color = color;
        }

        public void Dispose()
        {
            if (_managerGo != null)
                Object.DestroyImmediate(_managerGo);
            if (MobGo != null)
                Object.DestroyImmediate(MobGo);
            if (PlayerGo != null)
                Object.DestroyImmediate(PlayerGo);
        }
    }

    static TargetHarness CreateTargetHarness(int playerLevel, int mobLevel, bool mobIsMonster)
    {
        var playerGo = new GameObject("Player");
        var player = playerGo.AddComponent<PlayerEntity>();
        player.Identity = new EntityIdentity { Id = 42_000, EntityType = EntityType.User, Name = "Hero" };
        player.Stats = new PlayerStats { Level = playerLevel };
        DomainPacketServices.Bind(localPlayer: player);
        TargetKindResolver.ResolveLocalPlayerObjectId = () => player.Identity.Id;

        var mobGo = new GameObject("Mob");
        Entity mob;
        if (mobIsMonster)
        {
            var monster = mobGo.AddComponent<MonsterEntity>();
            monster.Identity = new EntityIdentity
            {
                Id = 20_003,
                EntityType = EntityType.Monster,
                NpcId = 18342,
                Name = "Gremlin",
            };
            mob = monster;
        }
        else
        {
            var npc = mobGo.AddComponent<NpcEntity>();
            npc.Identity = new EntityIdentity
            {
                Id = 20_004,
                EntityType = EntityType.NPC,
                NpcId = 30001,
                Name = "Trader",
            };
            SetPrivateField(npc.Identity, "_isHideHpBar", true);
            mob = npc;
        }

        mob.Stats = new Stats { Level = mobLevel };

        var managerGo = new GameObject("TargetManager");
        var manager = managerGo.AddComponent<TargetManager>();

        var template = Resources.Load<VisualTreeAsset>("Data/UI/_Elements/Game/TargetWindow");
        VisualElement root = template.Instantiate().Q("TargetStatusWnd");
        Label nameLabel = root.Q<Label>("UserName");
        Assert.IsNotNull(nameLabel);

        return new TargetHarness(playerGo, mobGo, player, mob.Identity, manager, nameLabel, managerGo);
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
}