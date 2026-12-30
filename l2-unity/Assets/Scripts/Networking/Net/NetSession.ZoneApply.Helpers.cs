using System;
using System.Collections.Concurrent;
using System.Threading.Tasks;
using Fineage.Net.Contract;
using UnityEngine;

public sealed partial class NetSession
{
    static int ResolveSpawnCurHp(EntitySpawnMsg spawn, int maxHp)
    {
        if (spawn.Dead)
            return 0;
        if (spawn.CurHp < 0)
            return maxHp;
        if (spawn.CurHp > maxHp)
            return maxHp;
        return spawn.CurHp;
    }

    internal void ApplyNpcSpawn(EntitySpawnMsg spawn)
    {
        ZoneWireEntityRegistry.NoteWirePresence((int)spawn.EntityValue, spawn.EntityGeneration);

        int objectId = (int)spawn.EntityValue;
        bool liveDoor = EntitySpawnApply.IsLiveDoorSpawn(spawn.TemplateId, spawn.Name);
        NpcInfoDto dto = new NpcInfoDto();
        dto.Identity.Id = objectId;
        dto.Identity.NpcId = spawn.TemplateId;
        if (!string.IsNullOrEmpty(spawn.Name))
            dto.Identity.Name = spawn.Name;
        dto.Identity.SummonState = (byte)spawn.SummonKind;
        dto.Identity.SummonOwnerObjectId = spawn.OwnerObjectId;
        dto.Identity.Owned = spawn.OwnerObjectId != 0 && spawn.OwnerObjectId == SessionObjectId;
        if (liveDoor)
        {
            NetDoorSession.RememberDoorSpawn(objectId);
            dto.Identity.EntityType = EntitySpawnApply.ResolveDoorEntityType(spawn.Attackable);
        }
        else
            dto.Identity.EntityType = EntitySpawnApply.ResolveEntityType(spawn.Attackable);
        dto.Identity.SetL2jPos(spawn.X, spawn.Y, spawn.Z);
        dto.Identity.OrigHeading = EntitySpawnApply.ResolveHeadingDegrees(spawn.Heading);
        dto.Identity.Heading = Quaternion.Euler(0f, dto.Identity.OrigHeading, 0f);
        dto.Identity.IsRunning = spawn.Running;
        dto.Stats.Level = spawn.Level > 0 ? spawn.Level : 1;
        dto.Stats.MaxHp = spawn.MaxHp;
        dto.Status.SetHp(ResolveSpawnCurHp(spawn, spawn.MaxHp));
        EntitySpawnCombatStatsApply.ApplyMandatoryPAtkSpd(dto.Stats, objectId, spawn.PAtkSpd);
        EntitySpawnCombatStatsApply.ApplyMandatoryMAtkSpd(dto.Stats, objectId, spawn.MAtkSpd);
        PawnMoveSpeed.Apply(dto.Stats, spawn.RunSpeed, spawn.WalkSpeed, templateChanged: true);
        dto.Appearance.CollisionRadius = 10f;
        dto.Appearance.CollisionHeight = 22f;
        NetNpcSession.RememberNpc(objectId, spawn.Name, liveDoor || spawn.Attackable, spawn.Rhand, spawn.Lhand);
        if (_presence != null) _presence.ApplyNpcInfo(dto);
        else NpcInfoApplyIncomingPacketServices.ApplyNpcInfo(dto);
    }

    internal void ApplyEntityDespawn(EntityDespawnMsg despawn)
    {
        int objectId = (int)despawn.EntityValue;
        uint wireGen = despawn.EntityGeneration;
        ZoneWireEntityRegistry.NoteWireDespawn(objectId, wireGen);

        if (!ZoneWireGenerationGate.AllowsDespawnWorldDelete(objectId, wireGen))
        {
            ZoneWireGenerationDropLog.MaybeLog(
                "EntityDespawn",
                objectId,
                wireGen,
                ZoneWireGenerationGate.Classify(objectId, wireGen));
            return;
        }
        if (CombatTrace.Enabled)
            CombatTrace.Write("rx.despawn", "id=" + objectId);
        NetNpcSession.Forget(objectId);
        NetDoorSession.Forget(objectId);
        var dto = new DeleteObjectDto { ObjectId = objectId };
        DeleteObjectGroundApplyService deleteObjectGround = _deleteObjectGround;
        if (deleteObjectGround != null) deleteObjectGround.Apply(dto);
        else DeleteObjectGroundApplyIncomingPacketServices.ApplyDeleteObject(dto);
    }
}