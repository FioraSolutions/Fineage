using Fineage.Net.Contract;
using NUnit.Framework;

public sealed class DoorOperateWire3596EditModeTests
{
    const int ObjectId = 3596001;
    const int DoorId = 19210001;
    const int CastleId = 3;
    const int HallId = 28;

    [SetUp]
    public void SetUp() => NetDoorSession.Reset();

    [TearDown]
    public void TearDown() => NetDoorSession.Reset();

    [Test]
    public void Castle_gate_builds_operate_door_command()
    {
        NetDoorSession.NoteStatus(new DoorStatusNetMsg
        {
            ObjectId = ObjectId,
            DoorId = DoorId,
            CastleId = CastleId,
            Open = false,
            CurHp = 100,
            MaxHp = 100
        });

        var result = DoorOperateWire.TryBuildCastleOperate(ObjectId, open: true, out CastleCommandNetMsg cmd);

        Assert.AreEqual(DoorOperateWire.BuildResult.Ok, result);
        Assert.NotNull(cmd);
        Assert.AreEqual(CastleCommandKind.OperateDoor, cmd.Kind);
        Assert.AreEqual(CastleId, cmd.CastleId);
        Assert.AreEqual(DoorId, cmd.IntArg1);
        Assert.AreEqual(1, cmd.IntArg2);

        byte[] wire = NetCodec.EncodeCastleCommand(cmd);
        var back = NetCodec.DecodeCastleCommand(wire);
        Assert.AreEqual(cmd.Kind, back.Kind);
        Assert.AreEqual(cmd.CastleId, back.CastleId);
        Assert.AreEqual(cmd.IntArg1, back.IntArg1);
        Assert.AreEqual(cmd.IntArg2, back.IntArg2);
    }

    [Test]
    public void Close_sends_intArg2_zero()
    {
        NetDoorSession.NoteStatus(new DoorStatusNetMsg
        {
            ObjectId = ObjectId,
            DoorId = DoorId,
            CastleId = CastleId,
            Open = true
        });

        DoorOperateWire.TryBuildCastleOperate(ObjectId, open: false, out CastleCommandNetMsg cmd);
        Assert.AreEqual(0, cmd.IntArg2);
    }

    [Test]
    public void Clan_hall_only_door_reports_missing_opcode()
    {
        NetDoorSession.NoteStatus(new DoorStatusNetMsg
        {
            ObjectId = ObjectId,
            DoorId = DoorId,
            HallId = HallId,
            CastleId = 0,
            Open = false
        });

        var result = DoorOperateWire.TryBuildCastleOperate(ObjectId, open: true, out _);
        Assert.AreEqual(DoorOperateWire.BuildResult.MissingOpcode, result);
    }

    [Test]
    public void Wall_segment_is_not_operable()
    {
        NetDoorSession.NoteStatus(new DoorStatusNetMsg
        {
            ObjectId = ObjectId,
            DoorId = DoorId,
            CastleId = CastleId,
            Wall = true,
            Open = false
        });

        var result = DoorOperateWire.TryBuildCastleOperate(ObjectId, open: true, out _);
        Assert.AreEqual(DoorOperateWire.BuildResult.WallNotOperable, result);
    }
}