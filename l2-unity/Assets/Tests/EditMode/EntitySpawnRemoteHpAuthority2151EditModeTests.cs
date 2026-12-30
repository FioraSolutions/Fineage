using Fineage.Net.Contract;
using NUnit.Framework;

public sealed class EntitySpawnRemoteHpAuthority2151EditModeTests
{
    [Test]
    public void Decode_default_full_hp_is_not_authoritative_without_CurHpPresent()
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
    public void Damaged_curHp_requires_CurHpPresent_to_be_authoritative()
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
    public void Corpse_is_authoritative()
    {
        EntitySpawnMsg spawn = new EntitySpawnMsg
        {
            Dead = true,
            MaxHp = 500,
            CurHp = 0
        };
        Assert.IsTrue(EntitySpawnRemoteHpAuthority.CurHpAuthoritative(spawn));
    }
}