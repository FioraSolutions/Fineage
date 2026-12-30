using System;
using System.Collections.Concurrent;
using System.Threading.Tasks;
using Fineage.Net.Contract;
using UnityEngine;

public sealed partial class NetSession
{
    internal void ApplyEntitySpawn(EntitySpawnMsg spawn)
    {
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

        int maxHp = spawn.MaxHp > 0 ? spawn.MaxHp : 100;
        if (spawn.MaxHp <= 0)
            SpawnAppearanceApplyLog.LogDefaultMaxHp((int)spawn.EntityValue, spawn.MaxHp);
        if (spawn.RunSpeed <= 0.001f || spawn.WalkSpeed <= 0.001f)
            SpawnAppearanceApplyLog.LogDefaultMoveSpeed((int)spawn.EntityValue, spawn.RunSpeed, spawn.WalkSpeed);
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
        // First sight of this pawn: the packet speed is the template. A missing
        // speed stays 0 (logged above) instead of a silent 120.
        PawnMoveSpeed.Apply(stats, spawn.RunSpeed, spawn.WalkSpeed, templateChanged: true);

        var appearance = new PlayerAppearance
        {
            Race = ResolveSpawnRace(spawn),
            Sex = spawn.Sex,
            Running = spawn.Running,
            // BaseClass is Fighter/Mystic (0/1), not L2 classId — ResolveRaceAnimation uses PlayerClass.
            BaseClass = CharacterClassParser.IsMage(spawn.ClassId)
                ? (int)BaseClass.MMagic
                : (int)BaseClass.Fighter
        };
        // Same kit the server already equipped. Without this the local body
        // spawns in the naked fighter mesh until a later UserInfo, so a mystic
        // reads as a fighter.
        if (spawn.Paperdoll != null && spawn.Paperdoll.Length > 0)
            ApplySpawnPaperdollItemIds(appearance, spawn.Paperdoll);
        appearance.WeaponEnchant = EnchantGlow.Cap(spawn.WeaponEnchant);
        PlayerPawnCollisionApply.Ensure(appearance, spawn.ClassId, spawn.Sex);

        // Stash PlayerInfo then OnCharacterSelect → LoadSWMap.
        // Spawning happens in OnWorldSceneLoaded once the tile is ready.
        // Without PlayerInfo.Identity, LoadSWMap returns immediately and loading never ends.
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

        // GamePacketServices.Manager already prefers NetGameHost then NetworkingPacketServices (A09).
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
        ZoneWireEntityRegistry.NoteWirePresence((int)spawn.EntityValue, spawn.EntityGeneration);

        CharInfoDto dto = new CharInfoDto();
        dto.Identity.Id = (int)spawn.EntityValue;
        dto.Identity.Name = string.IsNullOrEmpty(spawn.Name) ? "Unknown" : spawn.Name;
        dto.Identity.EntityType = EntityType.User;
        dto.Identity.SetL2jPos(spawn.X, spawn.Y, spawn.Z);
        dto.Identity.PlayerClass = spawn.ClassId;
        dto.Identity.IsRunning = spawn.Running;
        dto.Appearance.Race = ResolveSpawnRace(spawn);
        dto.Appearance.Sex = spawn.Sex;
        dto.Appearance.BaseClass = CharacterClassParser.IsMage(spawn.ClassId)
            ? (int)BaseClass.MMagic
            : (int)BaseClass.Fighter;
        dto.Appearance.Running = spawn.Running;
        PawnMoveSpeed.Apply(dto.Stats, spawn.RunSpeed, spawn.WalkSpeed, templateChanged: true);
        dto.Stats.Level = spawn.Level > 0 ? spawn.Level : 1;
        int maxHp = spawn.MaxHp > 0 ? spawn.MaxHp : 100;
        if (spawn.MaxHp <= 0)
            SpawnAppearanceApplyLog.LogDefaultMaxHp((int)spawn.EntityValue, spawn.MaxHp);
        if (spawn.RunSpeed <= 0.001f || spawn.WalkSpeed <= 0.001f)
            SpawnAppearanceApplyLog.LogDefaultMoveSpeed((int)spawn.EntityValue, spawn.RunSpeed, spawn.WalkSpeed);
        dto.Stats.MaxHp = maxHp;
        dto.Status.SetHp(ResolveSpawnCurHp(spawn, maxHp));
        dto.SetCurHpAuthoritative(EntitySpawnRemoteHpAuthority.CurHpAuthoritative(spawn));
        dto.Status.SetMp(100);
        dto.Stats.MaxMp = 100;
        EntitySpawnCombatStatsApply.ApplyMandatoryPAtkSpd(dto.Stats, (int)spawn.EntityValue, spawn.PAtkSpd);
        EntitySpawnCombatStatsApply.ApplyMandatoryMAtkSpd(dto.Stats, (int)spawn.EntityValue, spawn.MAtkSpd);
        dto.Stats.Karma = spawn.Karma;
        dto.Status.PvpFlag = spawn.PvpFlag;
        // Paperdoll is what makes peers visible in gear: without it every other player spawns
        // undressed while the wearer sees their own kit (UserInfo path).
        if (spawn.Paperdoll != null && spawn.Paperdoll.Length > 0)
            ApplySpawnPaperdollItemIds(dto.Appearance, spawn.Paperdoll);
        dto.Appearance.WeaponEnchant = EnchantGlow.Cap(spawn.WeaponEnchant);
        PlayerPawnCollisionApply.Ensure(dto.Appearance, spawn.ClassId, spawn.Sex);
        if (_presence != null) _presence.ApplyCharInfo(dto);
        else CharInfoApplyIncomingPacketServices.ApplyCharInfo(dto);
    }

    internal static void ApplySpawnPaperdollItemIds(PlayerAppearance appearance, int[] itemIds) =>
        NetPaperdollApply.ApplyItemIds(appearance, itemIds);
}
