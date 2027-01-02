using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using UnityEngine;
using VContainer;
using System.Security.Principal;
using UnityEngine.InputSystem.XR;
using UnityEngine.UIElements.Experimental;
using System.Collections;

public partial class World
{
    public void PickupGroundItem(int itemObjectId, int pickerCharObjId, Vector3 unityPos)
    {
        if (_itemDropPresentation != null)
            _itemDropPresentation.PlayPickup(itemObjectId, pickerCharObjId, unityPos);
#if UNITY_EDITOR || DEVELOPMENT_BUILD
        // DropMeshLifetimeLog.NotifyRemove(itemObjectId, "GetItem_pickup");
#endif
        RemoveObject(itemObjectId);

        if (pickerCharObjId == 0)
            return;

        Entity picker = GetEntityNoLockSync(pickerCharObjId);
        if (picker == null)
        {
            Debug.LogError(
                "[World] PickupGroundItem: picker objectId=" + pickerCharObjId
                + " is not registered — cannot cancel client translation for pickup.");
            return;
        }

        EntityActionVisual.CancelMove(picker);
    }

    public void SpawnPlayer(EntityIdentity identity, PlayerStatus status, PlayerStats stats, PlayerAppearance appearance)
    {
        if (_playerSpawner != null)
            _playerSpawner.Spawn(identity, status, stats, appearance, this);
    }

    public void SpawnNpc(EntityIdentity identity, NpcStatusInterlude status, Stats stats)
    {
        SpawnNpc(identity, status, stats, out _);
    }
}
