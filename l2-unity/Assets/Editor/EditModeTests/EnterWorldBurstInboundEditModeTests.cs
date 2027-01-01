using Fineage.Net.Contract;
using NUnit.Framework;

/// <summary>FIN-1038 / Fineage-Backend#1678: zone RX decode and client state for EnterWorld burst packets.</summary>
public sealed class EnterWorldBurstInboundEditModeTests
{
    [TearDown]
    public void TearDown()
    {
        NetStorageLimits.Reset();
        NetClanBook.Shared.Reset();
    }

    [Test]
    public void Wire_decodes_ExStorageMaxCount_through_zone_decoder()
    {
        var msg = new ExStorageMaxCountNetMsg { InventoryLimit = 80, WarehouseLimit = 100, FreightLimit = 20 };
        ZoneApplyPacket packet = NetZonePacketDecoder.Decode(new PacketEnvelope
        {
            Opcode = NetOpcode.ExStorageMaxCount,
            Payload = NetCodec.EncodeExStorageMaxCount(msg)
        });

        Assert.AreEqual(NetOpcode.ExStorageMaxCount, packet.Opcode);
        var body = (ExStorageMaxCountNetMsg)packet.Body;
        Assert.AreEqual(80, body.InventoryLimit);
        Assert.AreEqual(100, body.WarehouseLimit);
    }

    [Test]
    public void Wire_decodes_PledgeSkillList_through_zone_decoder()
    {
        var msg = new PledgeSkillListNetMsg
        {
            Skills = new[] { new PledgeSkillRowNet { SkillId = 370, Level = 3 } }
        };
        ZoneApplyPacket packet = NetZonePacketDecoder.Decode(new PacketEnvelope
        {
            Opcode = NetOpcode.PledgeSkillList,
            Payload = NetCodec.EncodePledgeSkillList(msg)
        });

        Assert.AreEqual(NetOpcode.PledgeSkillList, packet.Opcode);
        var body = (PledgeSkillListNetMsg)packet.Body;
        Assert.AreEqual(1, body.Skills.Length);
        Assert.AreEqual(370, body.Skills[0].SkillId);
    }

    [Test]
    public void Apply_updates_storage_limits_and_pledge_skills()
    {
        NetStorageLimits.Apply(new ExStorageMaxCountNetMsg { InventoryLimit = 100, WarehouseLimit = 120 });
        Assert.IsTrue(NetStorageLimits.HasInventoryLimit);
        Assert.AreEqual(100, NetStorageLimits.InventoryLimit);
        Assert.AreEqual(120, NetStorageLimits.WarehouseLimit);

        NetClanBook.Shared.ApplyPledgeSkillList(new[]
        {
            new NetClanSkill { SkillId = 370, Level = 3 }
        });
        Assert.AreEqual(1, NetClanBook.Shared.Skills.Length);
        Assert.AreEqual(370, NetClanBook.Shared.Skills[0].SkillId);
    }
}