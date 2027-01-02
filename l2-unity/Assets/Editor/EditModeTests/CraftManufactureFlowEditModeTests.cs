using Fineage.Net.Contract;
using NUnit.Framework;

/// <summary>Manufacture shop + skill-window craft entry (#3009).</summary>
public sealed class CraftManufactureFlowEditModeTests
{
    [SetUp]
    public void SetUp()
    {
        NetCraftSession.Reset();
        TablePacketServices.Recipes.Initialize();
    }

    [TearDown]
    public void TearDown() => NetCraftSession.Reset();

    [Test]
    public void RecipeShopSellList_mapping_builds_offer_rows_with_prices()
    {
        int recipeId = FirstRecipeIdMk();
        Assume.That(recipeId > 0, "RecipeTable must contain at least one recipe.");

        var offers = NetCraftMappings.ToShopOffers(new RecipeShopSellListNetMsg
        {
            ManufacturerObjectId = 900,
            CurrentMp = 40,
            MaxMp = 100,
            BuyerAdena = 5000,
            Items = new[] { new RecipeShopRowNet { RecipeId = recipeId, Price = 12345 } }
        });

        Assert.AreEqual(1, offers.Count);
        Assert.AreEqual(recipeId, offers[0].RecipeId);
        Assert.AreEqual(12345, offers[0].Price);
        Assert.AreEqual(1, offers[0].Position);
        Assert.NotNull(offers[0].RecipeData);
        Assert.AreEqual(900, NetCraftSession.ActiveManufacturerObjectId);
    }

    [Test]
    public void PrivateStoreListRequest_transport_used_for_manufacture_browse()
    {
        var transport = new FineageZoneTransport();
        Assert.IsTrue(transport.TrySendGameCommand(new RequestPrivateStoreListCommand(77)));
    }

    [Test]
    public void SetRecipeShop_and_make_commands_route_through_craft_transport()
    {
        var transport = new FineageZoneTransport();
        Assert.IsTrue(transport.TrySendGameCommand(new RequestSetRecipeShopCommand(
            "Arrows",
            new[] { new RecipeShopRowNet { RecipeId = 1, Price = 9 } })));
        Assert.IsTrue(transport.TrySendGameCommand(new RequestRecipeShopMakeInfoCommand(10, 1)));
        Assert.IsTrue(transport.TrySendGameCommand(new RequestRecipeShopMakeItemCommand(10, 1)));
    }

    [Test]
    public void Shop_make_info_dto_sets_shop_mode_and_price_from_session()
    {
        NetCraftSession.LastBookDwarven = 1;
        NetCraftSession.ActiveShopPrice = 777;
        int recipeId = FirstRecipeIdMk();
        Assume.That(recipeId > 0, "RecipeTable must contain at least one recipe.");

        RecipeItemMakeInfoDto dto = NetCraftMappings.ToShopMakeInfoDto(new RecipeShopItemInfoNetMsg
        {
            ManufacturerObjectId = 55,
            RecipeId = recipeId,
            CurrentMp = 20,
            MaxMp = 90,
            Result = 2
        });

        Assert.NotNull(dto);
        Assert.IsTrue(dto.IsShopMode);
        Assert.AreEqual(55, dto.ManufacturerObjectId);
        Assert.AreEqual(777, dto.ShopPrice);
        Assert.Greater(dto.RequiredItems.Count, 0);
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
}