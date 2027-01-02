using System.Collections.Generic;
using System.Reflection;
using Fineage.Net.Contract;
using NUnit.Framework;
using UnityEngine;

/// <summary>Self-craft / recipe book client (#3009).</summary>
public sealed class RecipeBookSelfCraftEditModeTests
{
    const BindingFlags Priv = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Static;

    [SetUp]
    public void SetUp()
    {
        NetCraftSession.Reset();
        TablePacketServices.SystemMessages.Initialize();
        TablePacketServices.ItemNames.Initialize();
        TablePacketServices.Recipes.Initialize();
    }

    [TearDown]
    public void TearDown()
    {
        SkillLearnPacketServices.Bind(skillList: null);
        CraftPacketServices.Bind(recipeBook: null, crafting: null);
        NetCraftSession.Reset();
    }

    [Test]
    public void RecipeBookDestroy_opcode_matches_contract()
    {
        Assert.AreEqual(0x03E6, NetOpcode.RecipeBookDestroy);
        var payload = NetCodec.EncodeRecipeBookDestroy(new RecipeBookDestroyNetMsg { RecipeId = 7 });
        var back = NetCodec.DecodeRecipeBookDestroy(payload);
        Assert.AreEqual(7, back.RecipeId);
    }

    [Test]
    public void RecipeBookCapacity_mobius_expand_bonus()
    {
        Assert.AreEqual(50, CraftRecipeBookCapacity.ComputeMaxSlots(1, 0));
        Assert.AreEqual(56, CraftRecipeBookCapacity.ComputeMaxSlots(1, 1));
        Assert.AreEqual(98, CraftRecipeBookCapacity.ComputeMaxSlots(1, 8));
        Assert.AreEqual(0, CraftRecipeBookCapacity.ComputeMaxSlots(0, 8));
    }

    [Test]
    public void RecipeBookCapacity_common_expand_uses_skill_1369_not_expand_trade()
    {
        Assert.AreEqual(1369, CraftRecipeBookCapacity.CommonExpandSkillId);
        Assert.AreNotEqual(1370, CraftRecipeBookCapacity.CommonExpandSkillId);
    }

    [Test]
    public void RecipeBookList_mapping_common_tab_includes_expand_craft_bonus()
    {
        SkillListWindow list = NewSkillListWithSkills(
            new SkillInstance(CraftRecipeBookCapacity.CommonCreateSkillId, 1, true, false),
            new SkillInstance(CraftRecipeBookCapacity.CommonExpandSkillId, 2, true, false));
        SkillLearnPacketServices.Bind(skillList: list);

        var dto = NetCraftMappings.ToRecipeBookListDto(new RecipeBookListNetMsg
        {
            Dwarven = 0,
            RecipeIds = new int[0]
        });

        Assert.AreEqual(62, dto.MaxBookSlots);
        Assert.AreEqual(0, dto.IsDwarven);
    }

    [Test]
    public void RecipeBookList_mapping_sets_book_slot_cap_from_skills()
    {
        SkillListWindow list = NewSkillListWithSkills(
            new SkillInstance(CraftRecipeBookCapacity.DwarvenCreateSkillId, 2, true, false),
            new SkillInstance(CraftRecipeBookCapacity.DwarvenExpandSkillId, 3, true, false));
        SkillLearnPacketServices.Bind(skillList: list);

        int recipeId = FirstRecipeIdMk();
        Assume.That(recipeId > 0, "RecipeTable must contain at least one recipe.");

        var dto = NetCraftMappings.ToRecipeBookListDto(new RecipeBookListNetMsg
        {
            Dwarven = 1,
            RecipeIds = new[] { recipeId }
        });

        Assert.AreEqual(68, dto.MaxBookSlots);
        Assert.AreEqual(1, dto.ListRecipes.Count);
    }

    [Test]
    public void RecipeBookDestroy_confirm_uses_systemmsg_template()
    {
        string line = CraftRecipeBookUi.FormatDestroyMessage("Spiritshot: D-grade");
        StringAssert.Contains("Spiritshot", line);
        StringAssert.DoesNotContain("$s1", line);
    }

    [Test]
    public void SelfCraft_preview_dto_uses_session_mp_and_catalog_materials()
    {
        NetCraftSession.UpdateMpFromPlayer(33, 90);
        int recipeId = FirstRecipeIdMk();
        Assume.That(recipeId > 0, "RecipeTable must contain at least one recipe for this test.");

        var msg = new RecipeItemMakeInfoNetMsg
        {
            RecipeId = recipeId,
            Result = 2,
            CurrentMp = NetCraftSession.LastCurMp,
            MaxMp = NetCraftSession.LastMaxMp
        };
        RecipeItemMakeInfoDto dto = NetCraftMappings.ToMakeInfoDto(msg);
        Assert.NotNull(dto);
        Assert.AreEqual(2, dto.CraftStatus);
        Assert.AreEqual(33, dto.CurrentMp);
        Assert.NotNull(dto.RecipeData);
        Assert.Greater(dto.RequiredItems.Count, 0);
    }

    [Test]
    public void RecipeItemMakeInfo_after_make_self_clears_pending_and_maps_result()
    {
        NetCraftSession.PendingMakeSelfRecipeId = 1;
        NetCraftSession.LastBookDwarven = 0;

        int recipeId = FirstRecipeIdMk();
        Assume.That(recipeId > 0, "RecipeTable must contain at least one recipe.");

        var msg = new RecipeItemMakeInfoNetMsg
        {
            RecipeId = recipeId,
            Result = 0,
            CurrentMp = 12,
            MaxMp = 80
        };

        NetCraftApply.ApplyRecipeItemMakeInfo(msg);

        Assert.AreEqual(0, NetCraftSession.PendingMakeSelfRecipeId);
        Assert.AreEqual(12, NetCraftSession.LastCurMp);

        RecipeItemMakeInfoDto dto = NetCraftMappings.ToMakeInfoDto(msg);
        Assert.NotNull(dto);
        Assert.AreEqual(recipeId, dto.RecipeId);
        Assert.AreEqual(0, dto.CraftStatus);
        Assert.Greater(dto.RequiredItems.Count, 0);
    }

    [Test]
    public void FineageZoneTransport_handles_recipe_book_destroy_command()
    {
        var transport = new FineageZoneTransport();
        Assert.IsTrue(transport.TrySendGameCommand(new RequestRecipeBookDestroyCommand(5)));
    }

    static int FirstRecipeIdMk()
    {
        for (int id = 1; id <= 500; id++)
        {
            RecipeData data = TablePacketServices.Recipes.GetRecipeData(id);
            if (data != null && data.Materials != null)
                return data.IDMk;
        }

        return 0;
    }

    static SkillListWindow NewSkillListWithSkills(params SkillInstance[] skills)
    {
        var go = new GameObject("SkillListTest");
        var window = go.AddComponent<SkillListWindow>();
        var dict = new Dictionary<int, SkillInstance>();
        for (int i = 0; i < skills.Length; i++)
        {
            SkillInstance skill = skills[i];
            dict[skill.SkillID] = skill;
        }

        FieldInfo field = typeof(SkillListWindow).GetField("_allSkills", Priv);
        Assert.IsNotNull(field, "_allSkills");
        field.SetValue(window, dict);
        return window;
    }
}