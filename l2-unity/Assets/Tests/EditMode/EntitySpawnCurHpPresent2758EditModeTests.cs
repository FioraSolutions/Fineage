using Fineage.Net.Contract;
using NUnit.Framework;

/// <summary>#2758 CL-7: EntitySpawn CurHpPresent and CharInfo remote refresh ordering.</summary>
public sealed class EntitySpawnCurHpPresent2758EditModeTests
{
    [Test]
    public void Decode_default_full_hp_without_present_is_not_authoritative()
    {
        EntitySpawnMsg spawn = new EntitySpawnMsg
        {
            Dead = false,
            MaxHp = 500,
            CurHp = 500,
            CurHpPresent = false
        };
        Assert.IsFalse(EntitySpawnRemoteHpAuthority.CurHpAuthoritative(spawn));
    }

    [Test]
    public void Explicit_full_hp_with_present_is_authoritative()
    {
        EntitySpawnMsg spawn = new EntitySpawnMsg
        {
            Dead = false,
            MaxHp = 500,
            CurHp = 500,
            CurHpPresent = true
        };
        Assert.IsTrue(EntitySpawnRemoteHpAuthority.CurHpAuthoritative(spawn));
    }

    [Test]
    public void Damaged_curHp_with_present_is_authoritative()
    {
        EntitySpawnMsg spawn = new EntitySpawnMsg
        {
            Dead = false,
            MaxHp = 500,
            CurHp = 321,
            CurHpPresent = true
        };
        Assert.IsTrue(EntitySpawnRemoteHpAuthority.CurHpAuthoritative(spawn));
    }

    [Test]
    public void Corpse_is_authoritative_when_dead()
    {
        EntitySpawnMsg spawn = new EntitySpawnMsg
        {
            Dead = true,
            MaxHp = 500,
            CurHp = 0,
            CurHpPresent = false
        };
        Assert.IsTrue(EntitySpawnRemoteHpAuthority.CurHpAuthoritative(spawn));
    }

    [Test]
    public void Merge_explicit_full_hp_replaces_damaged_local_hp()
    {
        var existingStatus = new PlayerStatus();
        existingStatus.SetHp(150);
        var existingStats = new PlayerStats { MaxHp = 500 };

        CharInfoDto packet = new CharInfoDto();
        packet.Stats.MaxHp = 500;
        packet.Status.SetHp(500);
        packet.SetCurHpAuthoritative(true);

        CharInfoRemoteRefreshApply.MergeForExistingRemote(packet, existingStatus, existingStats, existingDead: false);

        Assert.AreEqual(500, packet.Status.GetHp(), 0.001);
    }

    [Test]
    public void Merge_absent_CurHp_does_not_overwrite_damaged_local_hp()
    {
        var existingStatus = new PlayerStatus();
        existingStatus.SetHp(150);
        var existingStats = new PlayerStats { MaxHp = 500 };

        CharInfoDto packet = new CharInfoDto();
        packet.Stats.MaxHp = 500;
        packet.Status.SetHp(500);
        packet.SetCurHpAuthoritative(false);

        CharInfoRemoteRefreshApply.MergeForExistingRemote(packet, existingStatus, existingStats, existingDead: false);

        Assert.AreEqual(150, packet.Status.GetHp(), 0.001);
    }

    [Test]
    public void Merge_stale_authoritative_spawn_does_not_overwrite_newer_StatusUpdate_hp()
    {
        var existingStatus = new PlayerStatus();
        existingStatus.SetHp(120);
        var existingStats = new PlayerStats { MaxHp = 500 };

        CharInfoDto packet = new CharInfoDto();
        packet.Stats.MaxHp = 500;
        packet.Status.SetHp(200);
        packet.SetCurHpAuthoritative(true);

        CharInfoRemoteRefreshApply.MergeForExistingRemote(packet, existingStatus, existingStats, existingDead: false);

        Assert.AreEqual(120, packet.Status.GetHp(), 0.001);
    }
}