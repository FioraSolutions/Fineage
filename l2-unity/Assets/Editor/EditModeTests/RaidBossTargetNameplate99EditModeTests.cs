using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;

/// <summary>
/// Refs #99: Interlude C6 raid boss target window + overhead nameplate presentation
/// (npcname-e title/color, npcgrp NpcInfo property_list incl. Raid Boss trait 4494).
/// </summary>
public sealed class RaidBossTargetNameplate99EditModeTests
{
    const int GreyclawKutusNpcId = 25_001;

    EditModeNpcMetaTablesBootstrap.SavedBindings _savedNpcMeta;

    [SetUp]
    public void SetUp()
    {
        _savedNpcMeta = EditModeNpcMetaTablesBootstrap.CaptureBindings();
        EditModeNpcMetaTablesBootstrap.BindFreshAndInitialize();
    }

    [TearDown]
    public void TearDown()
    {
        EditModeNpcMetaTablesBootstrap.RestoreBindings(_savedNpcMeta);
    }

    [Test]
    public void GreyclawKutus_npcname_has_raid_boss_title_and_interlude_title_color()
    {
        NpcName row = TablePacketServices.NpcNames.GetNpcName(GreyclawKutusNpcId);
        Assert.IsNotNull(row);
        Assert.AreEqual("Greyclaw Kutus", row.Name);
        Assert.AreEqual("Raid Boss", row.Title);
        Assert.AreEqual("3F8BFEFF", row.TitleColor, "npcname-e [63,139,254] → RRGGBBFF");
    }

    [Test]
    public void GreyclawKutus_npcgrp_uses_interlude_raid_boss_property_list()
    {
        Npcgrp grp = TablePacketServices.NpcGrps.GetNpcgrp(GreyclawKutusNpcId);
        Assert.IsNotNull(grp);
        Assert.IsTrue(grp.HpVisible);
        CollectionAssert.AreEqual(
            new[] { 4494, 4790, 4416, 46400 },
            grp.PropertySkillIds);
        CollectionAssert.AreEqual(
            new[] { 1, 1, 6, 1 },
            grp.PropertySkillLevels);
    }

    [Test]
    public void HideNpcHpBar_allows_target_hp_for_hide_type_raid_boss()
    {
        Assert.IsFalse(TablePacketServices.HideNpcHpBar(GreyclawKutusNpcId));
    }

    [Test]
    public void ApplyNpcIdentity_keeps_npcname_title_instead_of_level_fallback()
    {
        Npcgrp grp = TablePacketServices.NpcGrps.GetNpcgrp(GreyclawKutusNpcId);
        NpcName name = TablePacketServices.NpcNames.GetNpcName(GreyclawKutusNpcId);
        Assert.IsNotNull(grp);
        Assert.IsNotNull(name);

        var identity = new EntityIdentity
        {
            Id = 99_001,
            NpcId = GreyclawKutusNpcId,
            EntityType = EntityType.Monster,
        };
        var request = new NpcSpawnRequest
        {
            Identity = identity,
            Npcgrp = grp,
            NpcName = name,
            Stats = new Stats { Level = 23 },
            Status = new NpcStatusInterlude(),
        };

        var go = new GameObject("GreyclawKutus");
        try
        {
            var mob = go.AddComponent<MonsterEntity>();
            EntitySpawnShared.ApplyNpcIdentity(mob, request);

            Assert.AreEqual("Greyclaw Kutus", mob.Identity.Name);
            Assert.AreEqual("Raid Boss", mob.Identity.Title);
            Assert.AreEqual("3F8BFEFF", mob.Identity.TitleColor);
            StringAssert.DoesNotContain("Lvl:", mob.Identity.Title ?? string.Empty);
        }
        finally
        {
            Object.DestroyImmediate(go);
        }
    }

    [Test]
    public void HasMobPropertyIcons_and_expanded_layout_for_sample_raid_boss()
    {
        var go = new GameObject("RbTarget");
        try
        {
            var mob = go.AddComponent<MonsterEntity>();
            mob.Identity = new EntityIdentity
            {
                Id = 99_002,
                NpcId = GreyclawKutusNpcId,
                EntityType = EntityType.Monster,
                Name = "Greyclaw Kutus",
            };
            mob.Stats = new Stats { Level = 23, MaxHp = 100 };
            mob.Status = new NpcStatusInterlude();

            var targetData = new TargetData(new ObjectData(go));
            Assert.IsTrue(TargetWindow.HasMobPropertyIcons(targetData));

            TargetWindowLayout layout = TargetWindowLayoutResolver.Resolve(
                TargetKind.Mob,
                targetData,
                expanded: true,
                hasMobPropertyIcons: true);

            Assert.IsTrue(layout.ShowHealth);
            Assert.IsTrue(layout.ShowMobProperties);
            Assert.IsTrue(TargetWindow.ShouldApplyLevelDiffNameColor(targetData));
        }
        finally
        {
            Object.DestroyImmediate(go);
        }
    }

    [Test]
    public void Raid_boss_trait_tooltip_matches_interlude_skillname()
    {
        var skillNames = new SkillNameTable();
        skillNames.Initialize();
        SkillNameData raidBoss = skillNames.GetName(4494, 1);
        Assert.IsNotNull(raidBoss);
        Assert.AreEqual("Raid Boss", raidBoss.Name);
        StringAssert.Contains("3 or more levels higher", raidBoss.Desc);

        string tip = TargetWindow.BuildPropertyTooltip(raidBoss, 4494, 1, GreyclawKutusNpcId);
        StringAssert.StartsWith("Raid Boss\n", tip);
        StringAssert.Contains("drop nothing", tip);
    }

    [Test]
    public void Nameplate_entry_carries_raid_boss_title_and_title_color()
    {
        var go = new GameObject("GreyclawPlate");
        try
        {
            var mob = go.AddComponent<MonsterEntity>();
            mob.Identity = new EntityIdentity
            {
                Id = 99_003,
                NpcId = GreyclawKutusNpcId,
                EntityType = EntityType.Monster,
                Name = "Greyclaw Kutus",
                Title = "Raid Boss",
                TitleColor = "3F8BFEFF",
            };

            var store = new NameplateEntryStore(new NameplateBubbleResolver());
            store.UpsertEntry(mob, Color.white);

            var paintList = new List<NameplatePaintItem>();
            store.BuildPaintList(paintList, drawTitles: true);

            Assert.AreEqual(1, paintList.Count);
            Assert.AreEqual("Greyclaw Kutus", paintList[0].Name);
            Assert.AreEqual("Raid Boss", paintList[0].Title);

            Color expectedTitle = ParseHexColor("3F8BFEFF");
            Color actualTitle = paintList[0].TitleColor;
            Assert.AreEqual(expectedTitle.r, actualTitle.r, 0.02f);
            Assert.AreEqual(expectedTitle.g, actualTitle.g, 0.02f);
            Assert.AreEqual(expectedTitle.b, actualTitle.b, 0.02f);
        }
        finally
        {
            Object.DestroyImmediate(go);
        }
    }

    static Color ParseHexColor(string hex)
    {
        string html = string.IsNullOrEmpty(hex) || hex[0] == '#'
            ? hex
            : "#" + hex;
        Assert.IsTrue(
            ColorUtility.TryParseHtmlString(html, out Color c),
            "ColorUtility.TryParseHtmlString failed for '" + html + "'");
        return c;
    }
}