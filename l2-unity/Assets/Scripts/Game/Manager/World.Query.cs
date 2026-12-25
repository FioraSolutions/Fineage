using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using UnityEngine;
using VContainer;
using System.Security.Principal;
using UnityEngine.InputSystem.XR;
using UnityEngine.UIElements.Experimental;

public partial class World
{
    public float GetGroundHeight(Vector3 pos) {
        return WorldPlacement.Resolve(WorldPlacement.PlacementKind.WalkValidate, pos, _groundMask).y;
    }

    /// <summary>
    /// Iterates registered NPCs/monsters (nameplates when OverlapSphere misses EntityClick).
    /// </summary>
    public void ForEachNpc(System.Action<Entity> action)
    {
        _entities.ForEachNpc(action);
    }

    /// <summary>
    /// Tile colliders arrived after the spawn snap. Re-ground NPCs/monsters and ground items
    /// that spawned before walk mesh was present. One-shot try; spawn awaiters also wake on FixedUpdate.
    /// </summary>
    public void ResnapSpawnedActors()
    {
        _gravityNpc?.InvalidateAllRestingFloors();

        ForEachNpc(entity =>
        {
            if (entity == null || entity.Identity == null || entity is PlayerEntity)
                return;
            EntitySpawnShared.ReapplyGroundAfterActivate(entity.gameObject, entity.Identity);
        });

        // Hero + remote user pawns share the same tile-ready settle as NPCs.
        ForEachEntity(entity =>
        {
            if ((entity is UserEntity || entity is PlayerEntity)
                && entity.Identity != null
                && entity.gameObject != null)
            {
                EntitySpawnShared.ReapplyUserGround(entity, true);
            }
            else if (entity is ItemEntity item)
            {
                EntitySpawnShared.ReapplyGroundForItem(item);
            }
        });
    }

    public string GetEntityName(int id)
    {
        Entity npc;
        if (_entities.TryGetNpc(id, out npc) && npc != null)
            return npc.name;

        Entity player;
        if (_entities.TryGetPlayer(id, out player) && player != null)
            return player.name;

        return "";
    }

    public async Task UpdateObjectPosition(int id, Vector3 position) {
            Entity entity = await GetEntityNoLock(id);

            if(entity != null)
            {
                entity.transform.position = position;
            }
            else
            {

                if(entity != null)
                {
                    entity.transform.position = position;
                    // Debug.Log("UpdateObjectPosition not found obj. Name " + entity.name);
                }

            }
            
        //});
    }

    public Task TeleportTo(int id, Vector3 position)
    {
        return ExecuteWithEntityAsync(id, entity => {
            if (entity is PlayerEntity player)
            {
                TeleportTransitionController transition = TeleportTransitionController.Instance;
                if (transition == null)
                {
                    PlayerTeleport teleport = player.GetComponent<PlayerTeleport>();
                    teleport.TeleportTo(position);
                    Vector3 grounded = teleport.LastTeleportPosition;
                    SendValidatePosition(grounded, PlayerPositionSender.ToL2Heading(player.transform.eulerAngles.y));
                    SendAppearing();
                    return;
                }

                transition.RunLocalPlayerTeleport(player, position, grounded =>
                {
                    SendValidatePosition(grounded, PlayerPositionSender.ToL2Heading(player.transform.eulerAngles.y));
                    SendAppearing();
                });
            }
        });
    }

    private void SendValidatePosition(Vector3 position, int heading)
    {
        IZoneTransport game = ZoneCommands.Transport;
        if (game != null)
            ZoneCommands.Send(new ValidatePositionCommand(position.x, position.y, position.z, heading));
    }

    private void SendAppearing()
    {
        IZoneTransport game = ZoneCommands.Transport;
        if (game != null)
            ZoneCommands.Send(new AppearingCommand());
    }

    public Task UpdateObjectRotation(int id, float angle) {
        return ExecuteWithEntityAsync(id, e => { });
    }

    public Task UpdateObjectDestination(int id, Vector3 position, int speed, bool walking) {
        return ExecuteWithEntityAsync(id, e => {
            if (speed != e.Stats.Speed) {
                e.UpdateSpeed(speed);
            }

            e.OnStartMoving(walking);
        });
    }

    public Task UpdateObjectAnimation(int id, int animId, float value) {
        return ExecuteWithEntityAsync(id, e => {
            e.GetComponent<NetworkAnimationController>().SetAnimationProperty(animId, value);
        });
    }

    public Task InflictDamageTo(int sender, int target, int damage, bool criticalHit) {
        return ExecuteWithEntitiesAsync(sender, target, (senderEntity, targetEntity) => {
            if (senderEntity != null) {
                //WorldCombat.Instance.InflictAttack(senderEntity.transform, targetEntity.transform, damage, criticalHit);
            } else {
                if (_worldCombat != null)
                    _worldCombat.InflictAttack(targetEntity.transform, damage, criticalHit);
            }
        });
    }

    public Task UpdateObjectMoveDirection(int id, int speed, Vector3 direction) {
        return ExecuteWithEntityAsync(id, e => {
            if (speed != e.Stats.Speed) {
                e.UpdateSpeed(speed);
            }
            // Movement direction applied via MoveAllCharacters / CharMoveToLocationDto.
        });
    }

}
