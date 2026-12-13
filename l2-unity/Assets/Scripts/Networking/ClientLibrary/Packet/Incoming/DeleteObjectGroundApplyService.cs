using UnityEngine;
/// <summary>
/// Ground-object removal apply, constructed by the container instead of reached through the
/// static <c>*ApplyIncomingPacketServices</c> relay (#142 slice 3 pilot).
/// </summary>
public sealed class DeleteObjectGroundApplyService
{
    public World GameWorld => WorldApplyIncomingPacketServices.GameWorld;

    public void Apply(DeleteObjectDto dto)
    {
        SpawnFrameBudget.Cancel(dto.ObjectId);
        StorageNpc.getInstance().RemoveNpc(dto.ObjectId);
        StorageNpc.getInstance().RemoveChar(dto.ObjectId);
        World gameWorld = GameWorld;
        if (gameWorld == null)
            return;

        _ = gameWorld.DeleteObject(dto.ObjectId);
    }

    /// <summary>
    /// Mobius GetItem: <paramref name="pickerObjectId"/> (a player or a pet, local or not) took ground item
    /// <paramref name="itemObjectId"/>. Plays the pickup motion and removes the item; the EntityDespawn that follows is then a no-op.
    /// </summary>
    public void ApplyPickup(int pickerObjectId, int itemObjectId)
    {
        World gameWorld = GameWorld;
        if (gameWorld == null)
        {
            Debug.LogError("[GetItem] no World: picker=" + pickerObjectId + " item=" + itemObjectId);
            return;
        }

        if (!(gameWorld.GetEntityNoLockSync(itemObjectId) is ItemEntity item))
        {
            Debug.LogError("[GetItem] ground item " + itemObjectId + " is not in the world (picker " + pickerObjectId + ")");
            return;
        }

        gameWorld.PickupGroundItem(itemObjectId, pickerObjectId, item.transform.position);
    }
}
