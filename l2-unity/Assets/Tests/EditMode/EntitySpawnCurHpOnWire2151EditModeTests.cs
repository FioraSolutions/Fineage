using Fineage.Net.Contract;
using NUnit.Framework;

/// <summary>
/// #2151: EntitySpawn optional CurHp tail must be distinguishable from decode default (full HP).
/// </summary>
public sealed class EntitySpawnCurHpOnWire2151EditModeTests
{
    [Test]
    public void DecodeEntitySpawn_without_curHp_tail_does_not_mark_CurHpOnWire()
    {
        byte[] payload = BuildLegacySpawnPayload(maxHp: 500, dead: false);

        EntitySpawnMsg decoded = NetCodec.DecodeEntitySpawn(payload);

        Assert.IsFalse(decoded.CurHpOnWire);
        Assert.AreEqual(500, decoded.CurHp);
        Assert.AreEqual(500, decoded.MaxHp);
    }

    [Test]
    public void DecodeEntitySpawn_with_curHp_tail_marks_CurHpOnWire_and_keeps_value()
    {
        byte[] payload = NetCodec.EncodeEntitySpawn(new EntitySpawnMsg
        {
            EntityValue = 8,
            Kind = EntityKindNet.Player,
            Name = "Peer",
            MaxHp = 600,
            CurHp = 321,
            CurHpOnWire = true
        });

        EntitySpawnMsg decoded = NetCodec.DecodeEntitySpawn(payload);

        Assert.IsTrue(decoded.CurHpOnWire);
        Assert.AreEqual(321, decoded.CurHp);
    }

    static byte[] BuildLegacySpawnPayload(int maxHp, bool dead)
    {
        using (var stream = new System.IO.MemoryStream())
        using (var writer = new System.IO.BinaryWriter(stream))
        {
            writer.Write((ulong)7);
            writer.Write((uint)0);
            writer.Write((byte)EntityKindNet.Player);
            writer.Write((byte)0);
            WriteString(writer, "Peer");
            writer.Write(0); // TemplateId
            writer.Write(0); // ClassId
            writer.Write(0); // Race
            writer.Write(0); // Sex
            writer.Write(0); // X
            writer.Write(0); // Y
            writer.Write(0); // Z
            writer.Write(0); // Heading
            writer.Write(120f); // RunSpeed
            writer.Write(50f); // WalkSpeed
            writer.Write((byte)1); // Running
            writer.Write((byte)0); // Attackable
            writer.Write(0); // paperdoll count
            writer.Write((byte)(dead ? 1 : 0));
            writer.Write(1); // level
            writer.Write(maxHp);
            return stream.ToArray();
        }
    }

    static void WriteString(System.IO.BinaryWriter writer, string value)
    {
        byte[] utf8 = System.Text.Encoding.UTF8.GetBytes(value ?? "");
        writer.Write(utf8.Length);
        if (utf8.Length > 0)
            writer.Write(utf8);
    }
}