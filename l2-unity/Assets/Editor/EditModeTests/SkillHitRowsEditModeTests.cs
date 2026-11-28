using Fineage.Net.Contract;
using NUnit.Framework;

/// <summary>
/// [agent 1] Physical skill rows on MagicSkillLaunched (backend #1169): the wire tail round-trips and the client DTO
/// keeps every row with its miss / soulshot / crit / shield flags for HitManager.ApplySkillHitRows.
/// </summary>
public sealed class SkillHitRowsEditModeTests
{
    const byte FlagSoulshotNg = 0x10;
    const byte FlagCrit = 0x20;
    const byte FlagShield = 0x40;
    const byte FlagMiss = 0x80;

    [Test]
    public void MagicSkillLaunched_hit_rows_round_trip_the_client_codec()
    {
        var sent = new MagicSkillLaunchedNetMsg
        {
            CasterObjectId = 268_435_501,
            SkillId = 56,
            SkillLevel = 3,
            TargetObjectIds = new[] { 1_000_042 },
            Hits = new[]
            {
                new SkillHitNet { TargetObjectId = 1_000_042, Damage = 512, Flags = (byte)(FlagSoulshotNg | FlagCrit) },
                new SkillHitNet { TargetObjectId = 1_000_042, Damage = 0, Flags = FlagMiss },
            }
        };

        MagicSkillLaunchedNetMsg got = NetCodec.DecodeMagicSkillLaunched(NetCodec.EncodeMagicSkillLaunched(sent));

        Assert.AreEqual(268_435_501, got.CasterObjectId);
        Assert.AreEqual(56, got.SkillId);
        Assert.AreEqual(2, got.Hits.Length);
        Assert.AreEqual(512, got.Hits[0].Damage);
        Assert.AreEqual(FlagSoulshotNg | FlagCrit, got.Hits[0].Flags);
        Assert.AreEqual(FlagMiss, got.Hits[1].Flags);
    }

    [Test]
    public void MagicSkillLaunched_without_rows_stays_the_interlude_frame()
    {
        var sent = new MagicSkillLaunchedNetMsg { CasterObjectId = 7, SkillId = 1204, SkillLevel = 1, TargetObjectIds = new[] { 7 } };

        MagicSkillLaunchedNetMsg got = NetCodec.DecodeMagicSkillLaunched(NetCodec.EncodeMagicSkillLaunched(sent));

        Assert.AreEqual(0, got.Hits.Length);
        Assert.AreEqual(new[] { 7 }, got.TargetObjectIds);
    }

    [Test]
    public void Launched_dto_keeps_each_row_and_its_flags()
    {
        var dto = new MagicSkillLaunchedDto();
        dto.InitFromNet(268_435_501, 101, 2, new[] { 1_000_042 }, new[]
        {
            new Hit(1_000_042, 0, FlagMiss | FlagSoulshotNg),
            new Hit(1_000_042, 377, FlagShield),
        });

        Assert.AreEqual(101, dto.SkillId);
        Assert.AreEqual(2, dto.Hits.Length);
        Assert.IsTrue(dto.Hits[0].isMiss());
        Assert.IsTrue(dto.Hits[0].hasSoulshot(), "a missed skill still spent its soulshot (Mobius Skill.activateSkill)");
        Assert.IsTrue(dto.Hits[1].isShielded());
        Assert.AreEqual(377, dto.Hits[1].Damage);
        Assert.AreEqual(FlagShield, dto.Hits[1].Flags);
    }

    [Test]
    public void Launched_dto_without_rows_has_an_empty_hit_list()
    {
        var dto = new MagicSkillLaunchedDto();
        dto.InitFromNet(7, 1204, 1, new[] { 7 }, null);
        Assert.AreEqual(0, dto.Hits.Length);
    }
}
