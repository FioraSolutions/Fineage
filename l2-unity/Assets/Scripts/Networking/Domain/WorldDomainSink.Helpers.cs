using UnityEngine;

public sealed partial class WorldDomainSink : IWorldDomainSink
{
    public void ApplyKnownlistAdd(DomainKnownlistAdd add)
    {
        if (add == null || _worldApply == null)
            return;

        if (add.Kind == KnownlistKind.User && add.UserIdentity != null)
        {
            CharInfoDto charInfo = CharInfoDto.FromKnownlist(
                add.UserIdentity,
                add.UserStatus,
                add.UserStats,
                add.UserAppearance,
                add.UserAlikeDead,
                add.UserCurHpAuthoritative);
            _worldApply.OnCharInfoWireApplied(charInfo);
            _worldApply.UpdateUser(charInfo);
        }
        else if (add.Kind == KnownlistKind.Npc && add.NpcIdentity != null)
        {
            NpcInfoDto npcInfo = NpcInfoDto.FromKnownlist(
                add.NpcIdentity,
                add.NpcStatus,
                add.NpcStats,
                add.NpcAppearance);
            _worldApply.OnNpcInfoWireApplied(npcInfo);
            _worldApply.UpdateNpc(npcInfo);
        }
    }

    public void ApplyPlayerSpawned(DomainPlayerSpawned spawned)
    {
        if (spawned == null || _world == null)
            return;
        if (spawned.Identity == null)
            return;
        _world.SpawnPlayer(spawned.Identity, spawned.Status, spawned.Stats, spawned.Appearance);
        _gameEvents?.Publish(new EntitySpawnedEvent(spawned.Identity.Id));
    }

    public void ApplyStatsChanged(DomainStatsChanged changed)
    {
        if (changed == null || changed.Player.Identity == null || _world == null)
            return;

        UserInfoDto userInfo = UserInfoDto.FromStats(changed.Player, changed.MountType, changed.MountNpcId);
        ActionAvailabilityPacketServices.Availability.NoteMount(userInfo.MountType, userInfo.MountNpcId);
        _world.UserInfoUpdateCharacter(userInfo);
        PlayerEntity local = DomainPacketServices.LocalPlayer;
        if (local != null)
            _world.UpdateUserInfo(local, userInfo);
    }

    public void FlushKnownlist()
    {
        if (_worldApply != null)
            _worldApply.FlushKnownlist();
    }
}
