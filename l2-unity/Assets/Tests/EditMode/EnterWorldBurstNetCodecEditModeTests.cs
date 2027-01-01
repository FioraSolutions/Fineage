using Fineage.Net.Contract;
using NUnit.Framework;

/// <summary>FIN-1038 / Fineage-Backend#1678: EnterWorld burst contract codecs.</summary>
public sealed class EnterWorldBurstNetCodecEditModeTests
{
    [Test]
    public void ExStorageMaxCount_roundtrip()
    {
        var msg = new ExStorageMaxCountNetMsg
        {
            InventoryLimit = 100,
            WarehouseLimit = 120,
            FreightLimit = 20,
            PrivateSellLimit = 5,
            PrivateBuyLimit = 4,
            DwarfRecipeLimit = 50,
            CommonRecipeLimit = 50
        };
        var back = NetCodec.DecodeExStorageMaxCount(NetCodec.EncodeExStorageMaxCount(msg));
        Assert.AreEqual(msg.InventoryLimit, back.InventoryLimit);
        Assert.AreEqual(msg.WarehouseLimit, back.WarehouseLimit);
        Assert.AreEqual(msg.FreightLimit, back.FreightLimit);
        Assert.AreEqual(msg.PrivateSellLimit, back.PrivateSellLimit);
        Assert.AreEqual(msg.PrivateBuyLimit, back.PrivateBuyLimit);
        Assert.AreEqual(msg.DwarfRecipeLimit, back.DwarfRecipeLimit);
        Assert.AreEqual(msg.CommonRecipeLimit, back.CommonRecipeLimit);
    }

    [Test]
    public void PledgeSkillList_roundtrip()
    {
        var msg = new PledgeSkillListNetMsg
        {
            Skills = new[]
            {
                new PledgeSkillRowNet { SkillId = 370, Level = 3 },
                new PledgeSkillRowNet { SkillId = 371, Level = 1 }
            }
        };
        var back = NetCodec.DecodePledgeSkillList(NetCodec.EncodePledgeSkillList(msg));
        Assert.AreEqual(2, back.Skills.Length);
        Assert.AreEqual(370, back.Skills[0].SkillId);
        Assert.AreEqual(3, back.Skills[0].Level);
        Assert.AreEqual(371, back.Skills[1].SkillId);
    }

    [Test]
    public void PledgeSkillList_negative_count_decodes_as_empty()
    {
        byte[] payload = NetCodec.EncodePledgeSkillList(new PledgeSkillListNetMsg
        {
            Skills = new[] { new PledgeSkillRowNet { SkillId = 1, Level = 1 } }
        });
        // Force count field to -1 (first int32).
        payload[0] = 0xFF;
        payload[1] = 0xFF;
        payload[2] = 0xFF;
        payload[3] = 0xFF;
        var back = NetCodec.DecodePledgeSkillList(payload);
        Assert.AreEqual(0, back.Skills.Length);
    }
}