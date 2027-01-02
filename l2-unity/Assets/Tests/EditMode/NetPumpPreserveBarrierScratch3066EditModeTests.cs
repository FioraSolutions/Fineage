using System.Collections.Generic;
using Fineage.Net.Contract;
using NUnit.Framework;

/// <summary>
/// #3066 — preserve barrier entity collection reuses scratch storage across posts.
/// </summary>
public sealed class NetPumpPreserveBarrierScratch3066EditModeTests
{
    [Test]
    public void Repeated_preserve_barriers_still_split_entity_coalesce_segments()
    {
        var pump = new NetMainThreadPump();
        var order = string.Empty;
        int? appliedDest1 = null;
        int? appliedDest2 = null;
        const ulong entity = 2974;

        var move1Anchor = new ZoneApplyPacket
        {
            Opcode = NetOpcode.MoveState,
            Body = new MoveStateMsg { EntityValue = entity, DestX = 10 },
        };
        var move2Anchor = new ZoneApplyPacket
        {
            Opcode = NetOpcode.MoveState,
            Body = new MoveStateMsg { EntityValue = entity, DestX = 20 },
        };

        pump.Post(
            () =>
            {
                order += "1";
                appliedDest1 = ((MoveStateMsg)move1Anchor.Body).DestX;
            },
            NetOpcode.MoveState,
            move1Anchor.Body,
            move1Anchor);

        for (int i = 0; i < 48; i++)
        {
            pump.Post(
                () => { },
                NetOpcode.AttackState,
                new AttackStateMsg { AttackerValue = entity, TargetValue = 1 });
        }

        pump.Post(
            () =>
            {
                order += "2";
                appliedDest2 = ((MoveStateMsg)move2Anchor.Body).DestX;
            },
            NetOpcode.MoveState,
            move2Anchor.Body,
            move2Anchor);

        Assert.AreEqual(1, pump.CoalesceSlotCount);
        pump.DrainFrame();
        Assert.AreEqual("12", order);
        Assert.AreEqual(0, pump.GetCoalescedCount(NetOpcode.MoveState));
        Assert.AreEqual(10, appliedDest1);
        Assert.AreEqual(20, appliedDest2);
    }

    [Test]
    public void Preserve_barriers_for_multiple_entities_accumulate_independent_epochs()
    {
        var pump = new NetMainThreadPump();
        var applied = new List<int>();

        var moveA = new ZoneApplyPacket
        {
            Opcode = NetOpcode.MoveState,
            Body = new MoveStateMsg { EntityValue = 100, DestX = 1 },
        };
        var moveB = new ZoneApplyPacket
        {
            Opcode = NetOpcode.MoveState,
            Body = new MoveStateMsg { EntityValue = 200, DestX = 2 },
        };

        pump.Post(() => applied.Add(1), NetOpcode.MoveState, moveA.Body, moveA);
        pump.Post(
            () => { },
            NetOpcode.AttackState,
            new AttackStateMsg { AttackerValue = 100, TargetValue = 200 });
        pump.Post(() => applied.Add(2), NetOpcode.MoveState, moveB.Body, moveB);
        pump.Post(
            () => { },
            NetOpcode.AttackState,
            new AttackStateMsg { AttackerValue = 200, TargetValue = 100 });
        pump.Post(() => applied.Add(3), NetOpcode.MoveState, moveA.Body, moveA);

        pump.DrainFrame();
        CollectionAssert.AreEqual(new[] { 1, 2, 3 }, applied);
        Assert.AreEqual(0, pump.CoalesceSlotCount);
    }
}