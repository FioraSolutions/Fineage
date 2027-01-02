using System;
using System.Collections.Concurrent;
using System.Threading.Tasks;
using Fineage.Net.Contract;
using UnityEngine;

public sealed partial class NetSession
{
    internal void ApplyEntitySpawn(EntitySpawnMsg spawn)
    {
        if (spawn == null)
            return;

        if (ZoneWireGenerationGate.RejectsSpawn(spawn.EntityGeneration))
        {
            ZoneWireGenerationDropLog.MaybeLog(
                "EntitySpawn",
                (int)spawn.EntityValue,
                0,
                ZoneWireGenerationGate.Relation.ZeroGeneration);
            OnEntitySpawnRejected(spawn, "EntitySpawn: missing EntityGeneration (wireGen=0)");
            return;
        }

        if (!EntitySpawnWireValidate.TryAccept(spawn, out string rejectReason))
        {
            OnEntitySpawnRejected(spawn, rejectReason);
            return;
        }

        EntitySpawnWireValidate.LogNonBlockingIssues(spawn);

        if (spawn.Kind == EntityKindNet.Npc)
        {
            ApplyNpcSpawn(spawn);
            return;
        }

        if (spawn.Kind != EntityKindNet.Player)
            return;

        if (!spawn.IsSelf)
        {
            ApplyRemotePlayerSpawn(spawn);
            return;
        }

        // Zone object id of the local player; stable only for this EnterWorld (see CharacterId).
        SessionObjectId = (int)spawn.EntityValue;
        ZoneWireEntityRegistry.NoteWirePresence(SessionObjectId, spawn.EntityGeneration);

        var identity = new EntityIdentity
        {
            EntityType = EntityType.Player,
            Id = (int)spawn.EntityValue,
            Name = string.IsNullOrEmpty(spawn.Name) ? "Player" : spawn.Name,
            PlayerClass = spawn.ClassId,
            Owned = true,
            IsRunning = spawn.Running
        };
        identity.SetL2jPos(spawn.X, spawn.Y, spawn.Z);

        int maxHp = spawn.MaxHp;
        var status = new PlayerStatus();
        status.SetHp(maxHp);
        status.PvpFlag = spawn.PvpFlag;

        var stats = new PlayerStats
        {
            Level = spawn.Level > 0 ? spawn.Level : 1,
            MaxHp = maxHp,
            MaxMp = 0,
            MaxCp = 0,
            Karma = spawn.Karma
        };
        EntitySpawnCombatStatsApply.ApplyMandatoryPAtkSpd(stats, (int)spawn.EntityValue, spawn.PAtkSpd);
        EntitySpawnCombatStatsApply.ApplyMandatoryMAtkSpd(stats, (int)spawn.EntityValue, spawn.MAtkSpd);
        PawnMoveSpeed.Apply(stats, spawn.RunSpeed, spawn.WalkSpeed, templateChanged: true);

        var appearance = new PlayerAppearance
        {
            Race = EntitySpawnWireValidate.PlayerRaceOrDie(spawn),
            Sex = spawn.Sex,
            Running = spawn.Running,
            BaseClass = CharacterClassParser.IsMage(spawn.ClassId)
                ? (int)BaseClass.MMagic
                : (int)BaseClass.Fighter
        };
        if (spawn.Paperdoll != null && spawn.Paperdoll.Length > 0)
            ApplySpawnPaperdollItemIds(appearance, spawn.Paperdoll);
        appearance.WeaponEnchant = EnchantGlow.Cap(spawn.WeaponEnchant);
        PlayerPawnCollisionApply.Ensure(appearance, spawn.ClassId, spawn.Sex);

        IZoneTransport transport = ZoneCommands.Transport;
        if (transport != null)
        {
            transport.PlayerInfo = new PlayerInfoInterlude
            {
                Identity = identity,
                Status = status,
                Stats = stats,
                Appearance = appearance
            };
        }
        else
            Debug.LogWarning("[Net] Zone transport missing on EntitySpawn — world load will stall");

        CharSelectEnterWorld.Succeeded();
        _lobbyFlow?.DisposeLobby();

        IGameManager gameManager = NetGameHost.TryGet() ?? GamePacketServices.Manager;
        if (gameManager != null)
            gameManager.OnCharacterSelect();
        else
            Debug.LogWarning("[Net] IGameManager missing on EntitySpawn — world load will stall");

        EnteredWorld?.Invoke();
    }

    internal void ApplyRemotePlayerSpawn(EntitySpawnMsg spawn)
    {
        int objectId = (int)spawn.EntityValue;
        ZoneWireEntityRegistry.NoteWirePresence(objectId, spawn.EntityGeneration);
        WorldApplyPacketServices.WorldApply?.NoteExpectedSpawn(objectId);

        CharInfoDto dto = new CharInfoDto();
        dto.Identity.Id = (int)spawn.EntityValue;
        dto.Identity.Name = string.IsNullOrEmpty(spawn.Name) ? "Unknown" : spawn.Name;
        dto.Identity.EntityType = EntityType.User;
        dto.Identity.SetL2jPos(spawn.X, spawn.Y, spawn.Z);
        dto.Identity.PlayerClass = spawn.ClassId;
        dto.Identity.IsRunning = spawn.Running;
        dto.Appearance.Race = EntitySpawnWireValidate.PlayerRaceOrDie(spawn);
        dto.Appearance.Sex = spawn.Sex;
        dto.Appearance.BaseClass = CharacterClassParser.IsMage(spawn.ClassId)
            ? (int)BaseClass.MMagic
            : (int)BaseClass.Fighter;
        dto.Appearance.Running = spawn.Running;
        PawnMoveSpeed.Apply(dto.Stats, spawn.RunSpeed, spawn.WalkSpeed, templateChanged: true);
        dto.Stats.Level = spawn.Level > 0 ? spawn.Level : 1;
        dto.Stats.MaxHp = spawn.MaxHp;
        dto.Status.SetHp(ResolveSpawnCurHp(spawn, spawn.MaxHp));
        dto.SetCurHpAuthoritative(EntitySpawnRemoteHpAuthority.CurHpAuthoritative(spawn));
        dto.Status.SetMp(100);
        dto.Stats.MaxMp = 100;
        EntitySpawnCombatStatsApply.ApplyMandatoryPAtkSpd(dto.Stats, (int)spawn.EntityValue, spawn.PAtkSpd);
        EntitySpawnCombatStatsApply.ApplyMandatoryMAtkSpd(dto.Stats, (int)spawn.EntityValue, spawn.MAtkSpd);
        dto.Stats.Karma = spawn.Karma;
        dto.Stats.RecomLeft = spawn.RecomLeft;
        dto.Stats.RecomHave = spawn.RecomHave;
        dto.Status.PvpFlag = spawn.PvpFlag;
        if (spawn.Paperdoll != null && spawn.Paperdoll.Length > 0)
            ApplySpawnPaperdollItemIds(dto.Appearance, spawn.Paperdoll);
        dto.Appearance.WeaponEnchant = EnchantGlow.Cap(spawn.WeaponEnchant);
        PlayerPawnCollisionApply.Ensure(dto.Appearance, spawn.ClassId, spawn.Sex);
        // Ingress before queued UpdateUser: StatusUpdate on the wire can follow EntitySpawn on the same thread before the queue drains.
        QueueApplyIncomingPacketServices.ApplyWorld(apply => apply.OnCharInfoWireApplied(dto));
        if (_presence != null) _presence.ApplyCharInfo(dto);
        else CharInfoApplyIncomingPacketServices.ApplyCharInfo(dto);
    }

    internal static void ApplySpawnPaperdollItemIds(PlayerAppearance appearance, int[] itemIds) =>
        NetPaperdollApply.ApplyItemIds(appearance, itemIds);
}