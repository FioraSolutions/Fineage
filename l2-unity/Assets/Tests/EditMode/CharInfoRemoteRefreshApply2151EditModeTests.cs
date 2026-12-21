using NUnit.Framework;

/// <summary>
/// #2151: repeated CharInfo / EntitySpawn refresh must not reset damaged remote HP to MaxHP.
/// </summary>
public sealed class CharInfoRemoteRefreshApply2151EditModeTests
{
    static CharInfoDto StubRefreshPacket(int maxHp, double stubHp = 0)
    {
        var dto = new CharInfoDto();
        dto.Identity.Id = 42;
        dto.Stats.MaxHp = maxHp;
        dto.SetCurHpAuthoritative(false);
        dto.Status.SetHp(stubHp > 0 ? stubHp : maxHp);
        dto.Status.SetMp(100);
        if (dto.Status is PlayerStatus ps)
            ps.Cp = 50;
        return dto;
    }

    [Test]
    public void Merge_preserves_damaged_hp_when_packet_is_not_authoritative()
    {
        var existingStatus = new PlayerStatus();
        existingStatus.SetHp(412);
        existingStatus.SetMp(77);
        existingStatus.Cp = 33;
        var existingStats = new PlayerStats { MaxHp = 900 };

        CharInfoDto packet = StubRefreshPacket(maxHp: 950, stubHp: 950);

        CharInfoRemoteRefreshApply.MergeForExistingRemote(packet, existingStatus, existingStats, existingDead: false);

        Assert.AreEqual(412, packet.Status.GetHp(), 0.001);
        Assert.AreEqual(77, packet.Status.GetMp(), 0.001);
        Assert.AreEqual(33, (packet.Status as PlayerStatus).Cp);
        Assert.AreEqual(950, packet.Stats.MaxHp);
    }

    [Test]
    public void Merge_clamps_preserved_hp_to_new_max_hp()
    {
        var existingStatus = new PlayerStatus();
        existingStatus.SetHp(880);
        var existingStats = new PlayerStats { MaxHp = 900 };

        CharInfoDto packet = StubRefreshPacket(maxHp: 800);

        CharInfoRemoteRefreshApply.MergeForExistingRemote(packet, existingStatus, existingStats, existingDead: false);

        Assert.AreEqual(800, packet.Status.GetHp(), 0.001);
    }

    [Test]
    public void Merge_uses_authoritative_packet_hp_when_flag_set()
    {
        var existingStatus = new PlayerStatus();
        existingStatus.SetHp(100);
        var existingStats = new PlayerStats { MaxHp = 500 };

        CharInfoDto packet = StubRefreshPacket(maxHp: 500, stubHp: 250);
        packet.SetCurHpAuthoritative(true);

        CharInfoRemoteRefreshApply.MergeForExistingRemote(packet, existingStatus, existingStats, existingDead: false);

        Assert.AreEqual(250, packet.Status.GetHp(), 0.001);
    }

    [Test]
    public void Merge_authoritative_hp_is_clamped_to_new_max()
    {
        var existingStatus = new PlayerStatus();
        existingStatus.SetHp(100);
        var existingStats = new PlayerStats { MaxHp = 500 };

        CharInfoDto packet = StubRefreshPacket(maxHp: 200, stubHp: 350);
        packet.SetCurHpAuthoritative(true);

        CharInfoRemoteRefreshApply.MergeForExistingRemote(packet, existingStatus, existingStats, existingDead: false);

        Assert.AreEqual(200, packet.Status.GetHp(), 0.001);
    }

    [Test]
    public void Merge_sets_zero_hp_when_refresh_marks_alike_dead()
    {
        var existingStatus = new PlayerStatus();
        existingStatus.SetHp(400);
        var existingStats = new PlayerStats { MaxHp = 600 };

        CharInfoDto packet = CharInfoDto.FromKnownlist(
            new EntityIdentity { Id = 42 },
            new PlayerStatus(),
            new PlayerStats { MaxHp = 600 },
            new PlayerAppearance(),
            alikeDead: true);

        CharInfoRemoteRefreshApply.MergeForExistingRemote(packet, existingStatus, existingStats, existingDead: false);

        Assert.AreEqual(0, packet.Status.GetHp(), 0.001);
    }
}