using System.Threading.Tasks;
using Fineage.Net.Contract;

public sealed partial class NetCommandSender
{
    public Task SendRecipeBookOpenAsync(int dwarven) =>
        SendPayload(NetOpcode.RecipeBookOpen, NetCodec.EncodeRecipeBookOpen(new RecipeBookOpenNetMsg { Dwarven = dwarven }));

    public Task SendRecipeMakeSelfAsync(int recipeId) =>
        SendPayload(NetOpcode.RecipeMakeSelf, NetCodec.EncodeRecipeMakeSelf(new RecipeMakeSelfNetMsg { RecipeId = recipeId }));

    public Task SendRecipeBookDestroyAsync(int recipeId) =>
        SendPayload(
            NetOpcode.RecipeBookDestroy,
            NetCodec.EncodeRecipeBookDestroy(new RecipeBookDestroyNetMsg { RecipeId = recipeId }));

    public Task SendSetRecipeShopAsync(SetRecipeShopNetMsg msg) =>
        SendPayload(NetOpcode.SetRecipeShop, NetCodec.EncodeSetRecipeShop(msg ?? new SetRecipeShopNetMsg()));

    public Task SendRecipeShopMakeInfoAsync(int manufacturerObjectId, int recipeId) =>
        SendPayload(
            NetOpcode.RecipeShopMakeInfo,
            NetCodec.EncodeRecipeShopMakeInfo(new RecipeShopMakeInfoNetMsg
            {
                ManufacturerObjectId = manufacturerObjectId,
                RecipeId = recipeId
            }));

    public Task SendRecipeShopMakeItemAsync(int manufacturerObjectId, int recipeId) =>
        SendPayload(
            NetOpcode.RecipeShopMakeItem,
            NetCodec.EncodeRecipeShopMakeItem(new RecipeShopMakeItemNetMsg
            {
                ManufacturerObjectId = manufacturerObjectId,
                RecipeId = recipeId
            }));

    public Task SendPrivateStoreListRequestAsync(int storeObjectId) =>
        SendPayload(
            NetOpcode.PrivateStoreListRequest,
            NetCodec.EncodePrivateStoreListRequest(new PrivateStoreListRequestNetMsg { StoreObjectId = storeObjectId }));

    public Task SendPrivateStoreQuitAsync() =>
        SendPayload(NetOpcode.PrivateStoreQuit, System.Array.Empty<byte>());

    public Task SendSetPrivateStoreSellAsync(SetPrivateStoreSellNetMsg msg) =>
        SendPayload(
            NetOpcode.SetPrivateStoreSell,
            NetCodec.EncodeSetPrivateStoreSell(msg ?? new SetPrivateStoreSellNetMsg()));

    public Task SendSetPrivateStoreBuyAsync(SetPrivateStoreBuyNetMsg msg) =>
        SendPayload(
            NetOpcode.SetPrivateStoreBuy,
            NetCodec.EncodeSetPrivateStoreBuy(msg ?? new SetPrivateStoreBuyNetMsg()));

    public Task SendPrivateStoreBuyAsync(PrivateStoreBuyNetMsg msg) =>
        SendPayload(
            NetOpcode.PrivateStoreBuy,
            NetCodec.EncodePrivateStoreBuy(msg ?? new PrivateStoreBuyNetMsg()));

    public Task SendPrivateStoreSellToAsync(PrivateStoreSellToNetMsg msg) =>
        SendPayload(
            NetOpcode.PrivateStoreSellTo,
            NetCodec.EncodePrivateStoreSellTo(msg ?? new PrivateStoreSellToNetMsg()));

    Task SendPayload(ushort opcode, byte[] payload)
    {
        if (!TryGetZone(out NetTransport zone))
            return Task.CompletedTask;
        return zone.SendAsync(opcode, payload, _nextSeq());
    }
}