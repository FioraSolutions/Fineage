using System;
using System.Buffers;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using Fineage.Net.Contract;
using NUnit.Framework;

public sealed class NetReceiveEditModeTests
{
    [Test]
    public void Policy_EntitySpawn_is_never_dropped()
    {
        Assert.AreEqual(
            NetPacketApplyPolicy.Disposition.Preserve,
            NetPacketApplyPolicy.GetDisposition(NetOpcode.EntitySpawn));
    }

    [Test]
    public void Policy_AbnormalStatusUpdate_is_never_dropped()
    {
        Assert.AreEqual(
            NetPacketApplyPolicy.Disposition.Preserve,
            NetPacketApplyPolicy.GetDisposition(NetOpcode.AbnormalStatusUpdate));
    }

    [Test]
    public void Policy_SystemMessage_and_CreatureSay_are_preserved()
    {
        Assert.AreEqual(
            NetPacketApplyPolicy.Disposition.Preserve,
            NetPacketApplyPolicy.GetDisposition(NetOpcode.SystemMessage));
        Assert.AreEqual(
            NetPacketApplyPolicy.Disposition.Preserve,
            NetPacketApplyPolicy.GetDisposition(NetOpcode.CreatureSay));
    }

    [Test]
    public void Policy_PlaySound_is_discardable()
    {
        Assert.AreEqual(
            NetPacketApplyPolicy.Disposition.Discardable,
            NetPacketApplyPolicy.GetDisposition(NetOpcode.PlaySound));
    }

    [Test]
    public void Policy_StatusUpdate_uses_merge_attribute_map()
    {
        Assert.AreEqual(
            NetPacketApplyPolicy.CoalesceStrategy.MergeAttributeMap,
            NetPacketApplyPolicy.GetCoalesceStrategy(NetOpcode.StatusUpdate));
    }

    [Test]
    public void Merge_StatusUpdate_unions_partial_attribute_rows()
    {
        var a = new StatusUpdateNetMsg
        {
            EntityValue = 5,
            AttributeIds = new[] { 9 },
            Values = new[] { 100 },
        };
        var b = new StatusUpdateNetMsg
        {
            EntityValue = 5,
            AttributeIds = new[] { 10 },
            Values = new[] { 55 },
        };

        var merged = (StatusUpdateNetMsg)NetPacketApplyPolicy.MergeCoalesceBodies(
            NetOpcode.StatusUpdate,
            a,
            b);

        Assert.AreEqual(2, merged.AttributeIds.Length);
        Assert.AreEqual(2, merged.Values.Length);
        CollectionAssert.AreEquivalent(new[] { 9, 10 }, merged.AttributeIds);
        Assert.AreEqual(100, merged.Values[Array.IndexOf(merged.AttributeIds, 9)]);
        Assert.AreEqual(55, merged.Values[Array.IndexOf(merged.AttributeIds, 10)]);
    }

    [Test]
    public void Policy_MoveState_coalesces_per_entity()
    {
        Assert.AreEqual(
            NetPacketApplyPolicy.Disposition.Coalesce,
            NetPacketApplyPolicy.GetDisposition(NetOpcode.MoveState));

        var first = new MoveStateMsg { EntityValue = 42 };
        var second = new MoveStateMsg { EntityValue = 42 };
        long keyA = NetPacketApplyPolicy.GetCoalesceKey(NetOpcode.MoveState, first);
        long keyB = NetPacketApplyPolicy.GetCoalesceKey(NetOpcode.MoveState, second);
        Assert.AreEqual(keyA, keyB);

        var other = new MoveStateMsg { EntityValue = 99 };
        long keyC = NetPacketApplyPolicy.GetCoalesceKey(NetOpcode.MoveState, other);
        Assert.AreNotEqual(keyA, keyC);
    }

    [Test]
    public void Coalesce_lane_keeps_latest_move_state()
    {
        var pump = new NetMainThreadPump();
        int applied = 0;

        var packetA = new ZoneApplyPacket
        {
            Opcode = NetOpcode.MoveState,
            Body = new MoveStateMsg { EntityValue = 7, DestX = 1 },
        };
        var packetB = new ZoneApplyPacket
        {
            Opcode = NetOpcode.MoveState,
            Body = new MoveStateMsg { EntityValue = 7, DestX = 2 },
        };

        pump.Post(() => applied++, NetOpcode.MoveState, packetA.Body, packetA);
        pump.Post(() => applied++, NetOpcode.MoveState, packetB.Body, packetB);

        Assert.AreEqual(1, pump.CoalesceSlotCount);
        pump.DrainFrame();
        Assert.AreEqual(1, applied);
        Assert.AreEqual(1, pump.GetCoalescedCount(NetOpcode.MoveState));
        Assert.AreEqual(2, ((MoveStateMsg)packetB.Body).DestX);
    }

    [Test]
    public void Coalesce_lane_merges_status_update_attributes_on_apply()
    {
        var pump = new NetMainThreadPump();
        StatusUpdateNetMsg applied = null;

        var packetA = new ZoneApplyPacket
        {
            Opcode = NetOpcode.StatusUpdate,
            Body = new StatusUpdateNetMsg { EntityValue = 1, AttributeIds = new[] { 9 }, Values = new[] { 100 } },
        };
        var packetB = new ZoneApplyPacket
        {
            Opcode = NetOpcode.StatusUpdate,
            Body = new StatusUpdateNetMsg { EntityValue = 1, AttributeIds = new[] { 10 }, Values = new[] { 55 } },
        };

        pump.Post(() => applied = (StatusUpdateNetMsg)packetA.Body, NetOpcode.StatusUpdate, packetA.Body, packetA);
        pump.Post(() => { }, NetOpcode.StatusUpdate, packetB.Body, packetB);

        pump.DrainFrame();

        Assert.NotNull(applied);
        CollectionAssert.AreEquivalent(new[] { 9, 10 }, applied.AttributeIds);
        Assert.AreEqual(100, applied.Values[Array.IndexOf(applied.AttributeIds, 9)]);
        Assert.AreEqual(55, applied.Values[Array.IndexOf(applied.AttributeIds, 10)]);
    }

    [Test]
    public void Discardable_overflow_from_background_thread_does_not_drop_play_sound()
    {
        var pump = new NetMainThreadPump();
        int spawns = 0;
        int sounds = 0;
        Exception threadError = null;

        var thread = new Thread(() =>
        {
            try
            {
                for (int i = 0; i < NetMainThreadPump.MaxPendingDiscardable + 64; i++)
                {
                    pump.Post(() => Interlocked.Increment(ref sounds), NetOpcode.PlaySound);
                    pump.Post(() => Interlocked.Increment(ref spawns), NetOpcode.EntitySpawn);
                }
            }
            catch (Exception ex)
            {
                threadError = ex;
            }
        });

        thread.Start();
        thread.Join(TimeSpan.FromSeconds(30));
        Assert.IsFalse(thread.IsAlive);
        Assert.IsNull(threadError);

        pump.DrainFrame();
        while (pump.Depth > 0)
            pump.DrainFrame();

        Assert.Greater(spawns, NetMainThreadPump.MaxPendingDiscardable);
        Assert.Greater(pump.GetDroppedCount(NetOpcode.PlaySound), 0);
        Assert.Less(sounds, NetMainThreadPump.MaxPendingDiscardable + 64);
    }

    [Test]
    public void Drain_respects_preserve_ordering()
    {
        var pump = new NetMainThreadPump();
        var order = string.Empty;

        pump.Post(() => order += "a", NetOpcode.EntitySpawn);
        pump.Post(() => order += "b", NetOpcode.EntityDespawn);
        pump.Post(() => order += "c", NetOpcode.InventoryUpdate);

        pump.DrainFrame();
        Assert.AreEqual("abc", order);
    }

    [Test]
    public void Preserve_high_water_tracks_depth_peak()
    {
        var pump = new NetMainThreadPump();
        for (int i = 0; i < 8; i++)
            pump.Post(() => { }, NetOpcode.EntitySpawn);

        Assert.AreEqual(8, pump.PreserveCount);
        Assert.GreaterOrEqual(pump.PreserveHighWater, 8);
    }

    [Test]
    public void Drain_leaves_discardable_when_millisecond_budget_exhausted()
    {
        var pump = new NetMainThreadPump();
        for (int i = 0; i < 96; i++)
            pump.Post(() => System.Threading.Thread.Sleep(2), NetOpcode.PlaySound);

        pump.DrainFrame();
        Assert.Greater(pump.DiscardableCount, 0, "2 ms × many packets should exceed the 4 ms apply budget.");
    }

    [Test]
    public void Policy_AttackState_is_preserved_not_coalesced()
    {
        Assert.AreEqual(
            NetPacketApplyPolicy.Disposition.Preserve,
            NetPacketApplyPolicy.GetDisposition(NetOpcode.AttackState));
    }

    [Test]
    public void Merge_StatusUpdate_hp_skill_cost_flag_follows_incoming_hp_row_not_or()
    {
        const int curHpAttr = (int)StatusUpdate.AttributeType.CUR_HP;
        var prior = new StatusUpdateNetMsg
        {
            EntityValue = 3,
            AttributeIds = new[] { curHpAttr },
            Values = new[] { 80 },
            HpIsSkillCost = false,
        };
        var incoming = new StatusUpdateNetMsg
        {
            EntityValue = 3,
            AttributeIds = new[] { curHpAttr },
            Values = new[] { 70 },
            HpIsSkillCost = true,
        };

        var merged = (StatusUpdateNetMsg)NetPacketApplyPolicy.MergeCoalesceBodies(
            NetOpcode.StatusUpdate,
            prior,
            incoming);

        Assert.IsTrue(merged.HpIsSkillCost, "Incoming HP row wins; must not OR conflicting flags.");
        Assert.AreEqual(70, merged.Values[0]);
    }

    [Test]
    public void Drain_MoveState_then_MagicSkillUse_preserves_post_order()
    {
        var pump = new NetMainThreadPump();
        var order = string.Empty;
        const ulong entity = 101;

        var moveBody = new MoveStateMsg { EntityValue = entity, DestX = 1 };
        var moveAnchor = new ZoneApplyPacket { Opcode = NetOpcode.MoveState, Body = moveBody };

        pump.Post(() => order += "m", NetOpcode.MoveState, moveBody, moveAnchor);
        pump.Post(
            () => order += "s",
            NetOpcode.MagicSkillUse,
            new MagicSkillUseNetMsg { CasterObjectId = (int)entity });

        pump.DrainFrame();
        Assert.AreEqual("ms", order);
    }

    [Test]
    public void Drain_MoveState_then_Teleport_does_not_apply_stale_move_after_teleport()
    {
        var pump = new NetMainThreadPump();
        var order = string.Empty;
        const ulong entity = 202;

        var moveBody = new MoveStateMsg { EntityValue = entity, DestX = 9 };
        var moveAnchor = new ZoneApplyPacket { Opcode = NetOpcode.MoveState, Body = moveBody };
        pump.Post(() => order += "m", NetOpcode.MoveState, moveBody, moveAnchor);
        pump.Post(
            () => order += "t",
            NetOpcode.TeleportToLocation,
            new TeleportToLocationNetMsg { ObjectId = (int)entity });

        pump.DrainFrame();
        Assert.AreEqual("mt", order);
    }

    [Test]
    public void Drain_two_AttackState_same_attacker_both_apply_in_order()
    {
        var pump = new NetMainThreadPump();
        var order = string.Empty;
        const ulong attacker = 55;

        pump.Post(
            () => order += "1",
            NetOpcode.AttackState,
            new AttackStateMsg { AttackerValue = attacker });
        pump.Post(
            () => order += "2",
            NetOpcode.AttackState,
            new AttackStateMsg { AttackerValue = attacker });

        pump.DrainFrame();
        Assert.AreEqual("12", order);
    }

    [Test]
    public void Drain_StatusUpdate_then_Despawn_then_Spawn_preserves_post_order()
    {
        var pump = new NetMainThreadPump();
        var order = string.Empty;
        const ulong entity = 77;

        var statusBody = new StatusUpdateNetMsg
        {
            EntityValue = entity,
            AttributeIds = new[] { (int)StatusUpdate.AttributeType.CUR_HP },
            Values = new[] { 42 },
        };
        var statusAnchor = new ZoneApplyPacket { Opcode = NetOpcode.StatusUpdate, Body = statusBody };

        pump.Post(() => order += "u", NetOpcode.StatusUpdate, statusBody, statusAnchor);
        pump.Post(
            () => order += "d",
            NetOpcode.EntityDespawn,
            new EntityDespawnMsg { EntityValue = entity });
        pump.Post(
            () => order += "s",
            NetOpcode.EntitySpawn,
            new EntitySpawnMsg { EntityValue = entity });

        pump.DrainFrame();
        Assert.AreEqual("uds", order);
    }

    [Test]
    public void Drain_MoveState_Teleport_MoveState_before_drain_does_not_merge_across_barrier()
    {
        var pump = new NetMainThreadPump();
        var order = string.Empty;
        int? appliedDest1 = null;
        int? appliedDest2 = null;
        const ulong entity = 303;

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
        pump.Post(
            () => order += "T",
            NetOpcode.TeleportToLocation,
            new TeleportToLocationNetMsg { ObjectId = (int)entity });
        pump.Post(
            () =>
            {
                order += "2";
                appliedDest2 = ((MoveStateMsg)move2Anchor.Body).DestX;
            },
            NetOpcode.MoveState,
            move2Anchor.Body,
            move2Anchor);

        Assert.AreEqual(
            1,
            pump.CoalesceSlotCount,
            "Pending dict holds only the latest segment key; the first segment stays on the apply-order queue.");
        pump.DrainFrame();
        Assert.AreEqual("1T2", order);
        Assert.AreEqual(0, pump.GetCoalescedCount(NetOpcode.MoveState));
        Assert.AreEqual(10, appliedDest1);
        Assert.AreEqual(20, appliedDest2);
    }

    [Test]
    public void Drain_budget_exhaustion_defers_without_reordering_concurrent_posts()
    {
        var pump = new NetMainThreadPump();
        var order = new object();
        var sequence = new System.Collections.Generic.List<int>();

        const int budget = NetMainThreadPump.MaxNormalActionsPerFrame;
        for (int i = 0; i < budget + 1; i++)
        {
            int captured = i;
            ulong entity = (ulong)(captured + 1);
            var body = new MoveStateMsg { EntityValue = entity, DestX = captured };
            var anchor = new ZoneApplyPacket { Opcode = NetOpcode.MoveState, Body = body };
            pump.Post(
                () =>
                {
                    lock (order)
                        sequence.Add(captured);
                },
                NetOpcode.MoveState,
                body,
                anchor);
        }

        pump.DrainFrame();
        Assert.AreEqual(budget, sequence.Count);
        Assert.Less(pump.Depth, budget + 1);

        int tailIndex = budget + 1;
        var tailBody = new MoveStateMsg { EntityValue = (ulong)(tailIndex + 1000), DestX = tailIndex };
        var tailAnchor = new ZoneApplyPacket { Opcode = NetOpcode.MoveState, Body = tailBody };

        var postedDuringGap = new ManualResetEventSlim(false);
        var thread = new Thread(() =>
        {
            postedDuringGap.Wait();
            pump.Post(
                () =>
                {
                    lock (order)
                        sequence.Add(tailIndex);
                },
                NetOpcode.MoveState,
                tailBody,
                tailAnchor);
        });
        thread.Start();
        postedDuringGap.Set();
        thread.Join(TimeSpan.FromSeconds(5));
        Assert.IsFalse(thread.IsAlive);

        pump.DrainFrame();
        while (pump.Depth > 0)
            pump.DrainFrame();

        Assert.AreEqual(budget + 2, sequence.Count);
        for (int i = 0; i < sequence.Count; i++)
            Assert.AreEqual(i, sequence[i], "Strict FIFO: deferred coalesce must apply before packets posted after the deferral.");
    }

    [Test]
    public void Drain_consecutive_redundant_MoveState_still_coalesces()
    {
        var pump = new NetMainThreadPump();
        int applied = 0;

        var packetA = new ZoneApplyPacket
        {
            Opcode = NetOpcode.MoveState,
            Body = new MoveStateMsg { EntityValue = 7, DestX = 1 },
        };
        var packetB = new ZoneApplyPacket
        {
            Opcode = NetOpcode.MoveState,
            Body = new MoveStateMsg { EntityValue = 7, DestX = 2 },
        };

        pump.Post(() => applied++, NetOpcode.MoveState, packetA.Body, packetA);
        pump.Post(() => applied++, NetOpcode.MoveState, packetB.Body, packetB);

        Assert.AreEqual(1, pump.CoalesceSlotCount);
        pump.DrainFrame();
        Assert.AreEqual(1, applied);
        Assert.AreEqual(1, pump.GetCoalescedCount(NetOpcode.MoveState));
        Assert.AreEqual(2, ((MoveStateMsg)packetB.Body).DestX);
    }

    [Test]
    public void Drain_preserve_not_stalled_behind_coalesce_frame_budget()
    {
        var pump = new NetMainThreadPump();
        bool preserveApplied = false;

        const int budget = NetMainThreadPump.MaxNormalActionsPerFrame;
        for (int i = 0; i < budget; i++)
        {
            ulong entity = (ulong)(i + 1);
            var body = new MoveStateMsg { EntityValue = entity, DestX = i };
            var anchor = new ZoneApplyPacket { Opcode = NetOpcode.MoveState, Body = body };
            pump.Post(() => { }, NetOpcode.MoveState, body, anchor);
        }

        pump.Post(
            () => preserveApplied = true,
            NetOpcode.MagicSkillUse,
            new MagicSkillUseNetMsg { CasterObjectId = 1 });

        pump.DrainFrame();
        Assert.IsTrue(preserveApplied, "Pending preserve must apply in the same frame while coalesce drains ahead of it.");
    }

    [Test]
    public void Drain_per_entity_barrier_does_not_block_other_entity_coalesce()
    {
        ulong entityA = 10;
        ulong entityB = 20;

        var pumpOther = new NetMainThreadPump();
        var moveB1 = new ZoneApplyPacket
        {
            Opcode = NetOpcode.MoveState,
            Body = new MoveStateMsg { EntityValue = entityB, DestX = 1 },
        };
        var moveB2 = new ZoneApplyPacket
        {
            Opcode = NetOpcode.MoveState,
            Body = new MoveStateMsg { EntityValue = entityB, DestX = 2 },
        };

        pumpOther.Post(() => { }, NetOpcode.MoveState, moveB1.Body, moveB1);
        pumpOther.Post(
            () => { },
            NetOpcode.MagicSkillUse,
            new MagicSkillUseNetMsg { CasterObjectId = (int)entityA });
        pumpOther.Post(() => { }, NetOpcode.MoveState, moveB2.Body, moveB2);

        Assert.AreEqual(1, pumpOther.CoalesceSlotCount);
        Assert.AreEqual(1, pumpOther.GetCoalescedCount(NetOpcode.MoveState));
        pumpOther.DrainFrame();
        Assert.AreEqual(2, ((MoveStateMsg)moveB2.Body).DestX);

        var pumpSame = new NetMainThreadPump();
        var moveA1 = new ZoneApplyPacket
        {
            Opcode = NetOpcode.MoveState,
            Body = new MoveStateMsg { EntityValue = entityA, DestX = 1 },
        };
        var moveA2 = new ZoneApplyPacket
        {
            Opcode = NetOpcode.MoveState,
            Body = new MoveStateMsg { EntityValue = entityA, DestX = 2 },
        };

        pumpSame.Post(() => { }, NetOpcode.MoveState, moveA1.Body, moveA1);
        pumpSame.Post(
            () => { },
            NetOpcode.MagicSkillUse,
            new MagicSkillUseNetMsg { CasterObjectId = (int)entityA });
        pumpSame.Post(() => { }, NetOpcode.MoveState, moveA2.Body, moveA2);

        Assert.AreEqual(1, pumpSame.CoalesceSlotCount, "Latest MoveState slot only; first segment stays on apply-order FIFO.");
        Assert.AreEqual(0, pumpSame.GetCoalescedCount(NetOpcode.MoveState), "Same-entity preserve must split MoveState segments.");
    }

    [Test]
    public void Drain_MoveState_PositionCorrection_MoveState_preserves_order()
    {
        var pump = new NetMainThreadPump();
        var order = string.Empty;
        const ulong entity = 501;

        var move1 = new ZoneApplyPacket
        {
            Opcode = NetOpcode.MoveState,
            Body = new MoveStateMsg { EntityValue = entity, DestX = 10 },
        };
        var correction = new ZoneApplyPacket
        {
            Opcode = NetOpcode.PositionCorrection,
            Body = new PositionCorrectionMsg { EntityValue = entity, X = 5 },
        };
        var move2 = new ZoneApplyPacket
        {
            Opcode = NetOpcode.MoveState,
            Body = new MoveStateMsg { EntityValue = entity, DestX = 20 },
        };

        pump.Post(() => order += "1", NetOpcode.MoveState, move1.Body, move1);
        pump.Post(() => order += "c", NetOpcode.PositionCorrection, correction.Body, correction);
        pump.Post(() => order += "2", NetOpcode.MoveState, move2.Body, move2);

        Assert.AreEqual(2, pump.CoalesceSlotCount, "Move1 and Move2 share MoveState key; PositionCorrection is the second pending slot.");
        Assert.AreEqual(0, pump.GetCoalescedCount(NetOpcode.MoveState));
        pump.DrainFrame();
        Assert.AreEqual("1c2", order);
        Assert.AreEqual(20, ((MoveStateMsg)move2.Body).DestX);
    }

    [Test]
    public void Drain_MoveState_ChangeMoveType_MoveState_preserves_order()
    {
        var pump = new NetMainThreadPump();
        var order = string.Empty;
        const ulong entity = 602;

        var move1 = new ZoneApplyPacket
        {
            Opcode = NetOpcode.MoveState,
            Body = new MoveStateMsg { EntityValue = entity, DestX = 11 },
        };
        var changeType = new ZoneApplyPacket
        {
            Opcode = NetOpcode.ChangeMoveType,
            Body = new ChangeMoveTypeNetMsg { EntityValue = entity, Running = false },
        };
        var move2 = new ZoneApplyPacket
        {
            Opcode = NetOpcode.MoveState,
            Body = new MoveStateMsg { EntityValue = entity, DestX = 22 },
        };

        pump.Post(() => order += "1", NetOpcode.MoveState, move1.Body, move1);
        pump.Post(() => order += "t", NetOpcode.ChangeMoveType, changeType.Body, changeType);
        pump.Post(() => order += "2", NetOpcode.MoveState, move2.Body, move2);

        Assert.AreEqual(2, pump.CoalesceSlotCount, "Move1 and Move2 share MoveState key; ChangeMoveType is the second pending slot.");
        pump.DrainFrame();
        Assert.AreEqual("1t2", order);
    }

    [Test]
    public void Drain_global_preserve_barriers_entity_keyed_coalesce()
    {
        var pump = new NetMainThreadPump();
        var moveBefore = new ZoneApplyPacket
        {
            Opcode = NetOpcode.MoveState,
            Body = new MoveStateMsg { EntityValue = 9, DestX = 1 },
        };
        var moveAfter = new ZoneApplyPacket
        {
            Opcode = NetOpcode.MoveState,
            Body = new MoveStateMsg { EntityValue = 9, DestX = 2 },
        };

        pump.Post(() => { }, NetOpcode.MoveState, moveBefore.Body, moveBefore);
        pump.Post(
            () => { },
            NetOpcode.SystemMessage,
            new SystemMessageNetMsg { Id = 1 });
        pump.Post(() => { }, NetOpcode.MoveState, moveAfter.Body, moveAfter);

        Assert.AreEqual(1, pump.CoalesceSlotCount);
        Assert.AreEqual(0, pump.GetCoalescedCount(NetOpcode.MoveState));
    }

    [Test]
    public void Stress_StatusUpdate_latest_hp_never_lost_under_concurrent_posts()
    {
        const int curHpAttr = (int)StatusUpdate.AttributeType.CUR_HP;
        const int outerRuns = 2000;
        const ulong entity = 88;
        const int finalHp = 200;

        for (int run = 0; run < outerRuns; run++)
        {
            var pump = new NetMainThreadPump();
            int appliedHp = -1;
            var producerDone = new ManualResetEventSlim(false);

            var producer = new Thread(() =>
            {
                for (int hp = 1; hp <= finalHp; hp++)
                {
                    var body = new StatusUpdateNetMsg
                    {
                        EntityValue = entity,
                        AttributeIds = new[] { curHpAttr },
                        Values = new[] { hp },
                    };
                    var anchor = new ZoneApplyPacket { Opcode = NetOpcode.StatusUpdate, Body = body };
                    pump.Post(
                        () =>
                        {
                            var applied = (StatusUpdateNetMsg)anchor.Body;
                            int row = Array.IndexOf(applied.AttributeIds, curHpAttr);
                            Volatile.Write(ref appliedHp, applied.Values[row]);
                        },
                        NetOpcode.StatusUpdate,
                        body,
                        anchor);
                }

                producerDone.Set();
            });

            producer.Start();
            while (!producerDone.IsSet || pump.Depth > 0)
                pump.DrainFrame();

            producer.Join(TimeSpan.FromSeconds(30));
            Assert.IsFalse(producer.IsAlive);

            Assert.AreEqual(finalHp, Volatile.Read(ref appliedHp), "Run " + run);
            Assert.AreEqual(0, pump.CoalesceSlotCount);
        }
    }

    [Test]
    public void Policy_AttackState_barrier_includes_attacker_and_target()
    {
        var ids = new List<ulong>();
        NetPacketApplyPolicy.CollectBarrierEntityIds(
            NetOpcode.AttackState,
            new AttackStateMsg { AttackerValue = 8, TargetValue = 7 },
            ids);
        CollectionAssert.AreEquivalent(new ulong[] { 8, 7 }, ids);
    }

    [Test]
    public void Policy_AttackState_barrier_includes_splash_target_object_ids()
    {
        var ids = new List<ulong>();
        NetPacketApplyPolicy.CollectBarrierEntityIds(
            NetOpcode.AttackState,
            new AttackStateMsg
            {
                AttackerValue = 8,
                TargetValue = 7,
                ExtraHits = new[]
                {
                    new AttackHitNet { TargetObjectId = 0, Damage = 1, Flags = 0 },
                    new AttackHitNet { TargetObjectId = 200, Damage = 2, Flags = 0 }
                }
            },
            ids);
        CollectionAssert.AreEquivalent(new ulong[] { 8, 7, 200 }, ids);
    }

    [Test]
    public void Drain_StatusUpdate_AttackState_StatusUpdate_on_target_preserves_order()
    {
        var pump = new NetMainThreadPump();
        var order = new List<string>();
        const int curHpAttr = (int)StatusUpdate.AttributeType.CUR_HP;
        const ulong target = 7;
        const ulong attacker = 8;

        var hp100 = new StatusUpdateNetMsg
        {
            EntityValue = target,
            AttributeIds = new[] { curHpAttr },
            Values = new[] { 100 },
        };
        var hp100Anchor = new ZoneApplyPacket { Opcode = NetOpcode.StatusUpdate, Body = hp100 };
        var hp80 = new StatusUpdateNetMsg
        {
            EntityValue = target,
            AttributeIds = new[] { curHpAttr },
            Values = new[] { 80 },
        };
        var hp80Anchor = new ZoneApplyPacket { Opcode = NetOpcode.StatusUpdate, Body = hp80 };

        pump.Post(() => order.Add("hp100"), NetOpcode.StatusUpdate, hp100, hp100Anchor);
        pump.Post(
            () => order.Add("atk"),
            NetOpcode.AttackState,
            new AttackStateMsg { AttackerValue = attacker, TargetValue = target });
        pump.Post(() => order.Add("hp80"), NetOpcode.StatusUpdate, hp80, hp80Anchor);

        Assert.AreEqual(1, pump.CoalesceSlotCount, "Latest StatusUpdate slot only; earlier HP stays on apply-order FIFO.");
        Assert.AreEqual(0, pump.GetCoalescedCount(NetOpcode.StatusUpdate), "Attack must not merge HP rows across the hit.");

        pump.DrainFrame();
        CollectionAssert.AreEqual(new[] { "hp100", "atk", "hp80" }, order);
        Assert.AreEqual(100, hp100.Values[0]);
        Assert.AreEqual(80, hp80.Values[0]);
    }

    [Test]
    public void Drain_MagicSkillLaunched_barriers_every_target_Hp_status()
    {
        var pump = new NetMainThreadPump();
        var order = new List<string>();
        const int curHpAttr = (int)StatusUpdate.AttributeType.CUR_HP;
        const ulong targetA = 10;
        const ulong targetB = 11;

        var hpA1 = new StatusUpdateNetMsg
        {
            EntityValue = targetA,
            AttributeIds = new[] { curHpAttr },
            Values = new[] { 100 },
        };
        var hpA1Anchor = new ZoneApplyPacket { Opcode = NetOpcode.StatusUpdate, Body = hpA1 };
        var hpA2 = new StatusUpdateNetMsg
        {
            EntityValue = targetA,
            AttributeIds = new[] { curHpAttr },
            Values = new[] { 80 },
        };
        var hpA2Anchor = new ZoneApplyPacket { Opcode = NetOpcode.StatusUpdate, Body = hpA2 };
        var hpB1 = new StatusUpdateNetMsg
        {
            EntityValue = targetB,
            AttributeIds = new[] { curHpAttr },
            Values = new[] { 90 },
        };
        var hpB1Anchor = new ZoneApplyPacket { Opcode = NetOpcode.StatusUpdate, Body = hpB1 };
        var hpB2 = new StatusUpdateNetMsg
        {
            EntityValue = targetB,
            AttributeIds = new[] { curHpAttr },
            Values = new[] { 70 },
        };
        var hpB2Anchor = new ZoneApplyPacket { Opcode = NetOpcode.StatusUpdate, Body = hpB2 };

        pump.Post(() => order.Add("a1"), NetOpcode.StatusUpdate, hpA1, hpA1Anchor);
        pump.Post(() => order.Add("b1"), NetOpcode.StatusUpdate, hpB1, hpB1Anchor);
        pump.Post(
            () => order.Add("launch"),
            NetOpcode.MagicSkillLaunched,
            new MagicSkillLaunchedNetMsg
            {
                CasterObjectId = 5,
                TargetObjectIds = new[] { (int)targetA, (int)targetB },
            });
        pump.Post(() => order.Add("a2"), NetOpcode.StatusUpdate, hpA2, hpA2Anchor);
        pump.Post(() => order.Add("b2"), NetOpcode.StatusUpdate, hpB2, hpB2Anchor);

        Assert.AreEqual(2, pump.CoalesceSlotCount, "One pending StatusUpdate slot per target entity.");
        Assert.AreEqual(0, pump.GetCoalescedCount(NetOpcode.StatusUpdate), "Skill launch must not merge HP across any target.");

        pump.DrainFrame();
        CollectionAssert.AreEqual(new[] { "a1", "b1", "launch", "a2", "b2" }, order);
        Assert.AreEqual(100, hpA1.Values[0]);
        Assert.AreEqual(80, hpA2.Values[0]);
        Assert.AreEqual(90, hpB1.Values[0]);
        Assert.AreEqual(70, hpB2.Values[0]);
    }

    [Test]
    public void Drain_EntitySpawn_does_not_block_other_entity_StatusUpdate_coalesce()
    {
        AssertPreserveDoesNotBlockUnrelatedStatusCoalesce(
            NetOpcode.EntitySpawn,
            new EntitySpawnMsg { EntityValue = 1 });
    }

    [Test]
    public void Drain_EntityDespawn_does_not_block_other_entity_StatusUpdate_coalesce()
    {
        AssertPreserveDoesNotBlockUnrelatedStatusCoalesce(
            NetOpcode.EntityDespawn,
            new EntityDespawnMsg { EntityValue = 1 });
    }

    [Test]
    public void Drain_EntityDie_does_not_block_other_entity_StatusUpdate_coalesce()
    {
        AssertPreserveDoesNotBlockUnrelatedStatusCoalesce(
            NetOpcode.EntityDie,
            new EntityDieMsg { EntityValue = 1 });
    }

    [Test]
    public void Drain_AutoAttackStart_does_not_block_other_entity_StatusUpdate_coalesce()
    {
        AssertPreserveDoesNotBlockUnrelatedStatusCoalesce(
            NetOpcode.AutoAttackStart,
            new AttackStanceNetMsg { EntityValue = 1 });
    }

    static void AssertPreserveDoesNotBlockUnrelatedStatusCoalesce(ushort preserveOpcode, object preserveBody)
    {
        const ulong otherEntity = 2;
        const int curHpAttr = (int)StatusUpdate.AttributeType.CUR_HP;
        var pump = new NetMainThreadPump();

        var hp50 = new StatusUpdateNetMsg
        {
            EntityValue = otherEntity,
            AttributeIds = new[] { curHpAttr },
            Values = new[] { 50 },
        };
        var hp50Anchor = new ZoneApplyPacket { Opcode = NetOpcode.StatusUpdate, Body = hp50 };
        var hp40 = new StatusUpdateNetMsg
        {
            EntityValue = otherEntity,
            AttributeIds = new[] { curHpAttr },
            Values = new[] { 40 },
        };
        var hp40Anchor = new ZoneApplyPacket { Opcode = NetOpcode.StatusUpdate, Body = hp40 };

        pump.Post(() => { }, preserveOpcode, preserveBody);
        pump.Post(() => { }, NetOpcode.StatusUpdate, hp50, hp50Anchor);
        pump.Post(() => { }, NetOpcode.StatusUpdate, hp40, hp40Anchor);

        Assert.AreEqual(1, pump.CoalesceSlotCount);
        Assert.AreEqual(1, pump.GetCoalescedCount(NetOpcode.StatusUpdate));
        Assert.AreEqual(40, hp40.Values[0]);
    }

    [Test]
    public void RxPacketLease_transfers_pool_buffer_without_heap_payload_copy()
    {
        byte[] payload = { 7, 8, 9 };
        PacketEnvelope leased = LeaseFromWire(NetOpcode.PlaySound, payload);
        Assert.IsTrue(NetRxPayloadAccess.HasActiveLease(leased));
        CollectionAssert.AreEqual(payload, NetRxPayloadAccess.GetPayloadSpan(leased).ToArray());
        NetRxPayloadAccess.ReleasePayload(leased);
        Assert.IsFalse(NetRxPayloadAccess.HasActiveLease(leased));
        NetRxPayloadAccess.ReleasePayload(leased);
        Assert.IsFalse(NetRxPayloadAccess.HasActiveLease(leased));
    }

    [Test]
    public void Discardable_drop_releases_leased_payload()
    {
        var pump = new NetMainThreadPump();
        PacketEnvelope leased = LeaseFromWire(NetOpcode.PlaySound, new byte[] { 1 });
        var anchor = new ZoneApplyPacket { Opcode = NetOpcode.PlaySound, Envelope = leased };
        for (int i = 0; i < NetMainThreadPump.MaxPendingDiscardable + 1; i++)
        {
            PacketEnvelope tail = LeaseFromWire(NetOpcode.PlaySound, new byte[] { (byte)i });
            pump.Post(() => { }, NetOpcode.PlaySound, null, new ZoneApplyPacket { Opcode = NetOpcode.PlaySound, Envelope = tail });
        }

        pump.Post(() => { }, NetOpcode.PlaySound, null, anchor);
        pump.DrainFrame();
        while (pump.DiscardableCount > 0)
            pump.DrainFrame();

        Assert.IsFalse(NetRxPayloadAccess.HasActiveLease(leased));
        Assert.Greater(pump.GetDroppedCount(NetOpcode.PlaySound), 0);
    }

    [Test]
    public void ReleaseAllPendingPayloads_releases_queued_leased_envelopes()
    {
        var pump = new NetMainThreadPump();
        PacketEnvelope leased = LeaseFromWire(NetOpcode.EntitySpawn, new byte[] { 2 });
        pump.Post(() => { }, NetOpcode.EntitySpawn, null, new ZoneApplyPacket { Opcode = NetOpcode.EntitySpawn, Envelope = leased });
        Assert.IsTrue(NetRxPayloadAccess.HasActiveLease(leased));
        pump.ReleaseAllPendingPayloads();
        Assert.IsFalse(NetRxPayloadAccess.HasActiveLease(leased));
    }

    [Test]
    public void Coalesce_merge_releases_superseded_lease_when_body_merges_into_prior_anchor()
    {
        var pump = new NetMainThreadPump();
        const int curHpAttr = (int)StatusUpdate.AttributeType.CUR_HP;
        PacketEnvelope firstLease = LeaseFromWire(NetOpcode.StatusUpdate, new byte[] { 1 });
        PacketEnvelope secondLease = LeaseFromWire(NetOpcode.StatusUpdate, new byte[] { 2 });

        var firstBody = new StatusUpdateNetMsg { EntityValue = 9, AttributeIds = new[] { curHpAttr }, Values = new[] { 10 } };
        var firstAnchor = new ZoneApplyPacket { Opcode = NetOpcode.StatusUpdate, Body = firstBody, Envelope = firstLease };
        var secondBody = new StatusUpdateNetMsg { EntityValue = 9, AttributeIds = new[] { curHpAttr }, Values = new[] { 20 } };
        var secondAnchor = new ZoneApplyPacket { Opcode = NetOpcode.StatusUpdate, Body = secondBody, Envelope = secondLease };

        pump.Post(() => { }, NetOpcode.StatusUpdate, firstBody, firstAnchor);
        pump.Post(() => { }, NetOpcode.StatusUpdate, secondBody, secondAnchor);
        Assert.IsTrue(NetRxPayloadAccess.HasActiveLease(secondLease));

        pump.DrainFrame();
        Assert.IsFalse(NetRxPayloadAccess.HasActiveLease(secondLease));
        NetRxPayloadAccess.ReleasePayload(firstLease);
        Assert.IsFalse(NetRxPayloadAccess.HasActiveLease(firstLease));
    }

    [Test]
    public void Critical_opcodes_stay_preserved_under_discardable_backpressure()
    {
        Assert.AreEqual(
            NetPacketApplyPolicy.Disposition.Preserve,
            NetPacketApplyPolicy.GetDisposition(NetOpcode.EntityDie));
        Assert.AreEqual(
            NetPacketApplyPolicy.Disposition.Preserve,
            NetPacketApplyPolicy.GetDisposition(NetOpcode.Revive));
        Assert.AreEqual(
            NetPacketApplyPolicy.Disposition.Preserve,
            NetPacketApplyPolicy.GetDisposition(NetOpcode.TeleportToLocation));
        Assert.AreEqual(
            NetPacketApplyPolicy.Disposition.Preserve,
            NetPacketApplyPolicy.GetDisposition(NetOpcode.InventoryUpdate));
        Assert.AreEqual(
            NetPacketApplyPolicy.Disposition.Preserve,
            NetPacketApplyPolicy.GetDisposition(NetOpcode.SkillList));

        var pump = new NetMainThreadPump();
        int appliedCritical = 0;
        for (int i = 0; i < NetMainThreadPump.MaxPendingDiscardable + 32; i++)
            pump.Post(() => { }, NetOpcode.PlaySound);

        pump.Post(() => appliedCritical++, NetOpcode.EntityDie);
        pump.Post(() => appliedCritical++, NetOpcode.Revive);
        pump.Post(() => appliedCritical++, NetOpcode.TeleportToLocation);
        pump.Post(() => appliedCritical++, NetOpcode.InventoryUpdate);
        pump.Post(() => appliedCritical++, NetOpcode.SkillList);

        pump.DrainFrame();
        while (pump.Depth > 0)
            pump.DrainFrame();

        Assert.AreEqual(5, appliedCritical);
        Assert.AreEqual(0, pump.GetDroppedCount(NetOpcode.EntityDie));
        Assert.Greater(pump.GetDroppedCount(NetOpcode.PlaySound), 0);
    }

    static PacketEnvelope LeaseFromWire(ushort opcode, byte[] payload)
    {
        var plain = new PacketEnvelope { Opcode = opcode, Payload = payload ?? Array.Empty<byte>() };
        byte[] frame = NetFraming.Encode(plain);
        int total = frame.Length - 4;
        byte[] rented = ArrayPool<byte>.Shared.Rent(total);
        Buffer.BlockCopy(frame, 4, rented, 0, total);
        Assert.IsTrue(RxPacketLease.TryCreate(rented, total, out RxPacketLease lease, out string error), error);
        NetRxPayloadAccess.Register(lease);
        return lease.Envelope;
    }

    [Test]
    public void InvalidateEntityPendingCoalesce_suppresses_pending_MoveState()
    {
        var pump = new NetMainThreadPump();
        int applied = 0;
        const ulong entity = 808;

        var moveAnchor = new ZoneApplyPacket
        {
            Opcode = NetOpcode.MoveState,
            Body = new MoveStateMsg { EntityValue = entity, DestX = 99 },
        };
        pump.Post(
            () => applied++,
            NetOpcode.MoveState,
            moveAnchor.Body,
            moveAnchor);

        pump.InvalidateEntityPendingCoalesce(entity);
        pump.DrainFrame();
        Assert.AreEqual(0, applied, "Rejected spawn invalidation must drop coalesced MoveState for that entity.");
    }
}