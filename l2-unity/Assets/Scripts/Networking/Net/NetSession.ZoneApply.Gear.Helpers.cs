using System;
using System.Collections.Concurrent;
using System.Threading.Tasks;
using Fineage.Net.Contract;
using UnityEngine;

public sealed partial class NetSession
{
    internal void ApplyUserInfo(UserInfoNetMsg msg)
    {
        if (msg == null)
            return;
        if (!TryGatePresenceRefresh("UserInfo", msg.EntityValue, msg.EntityGeneration, allowSelfWithoutGen: true))
            return;

        // The zone server sends UserInfo right after the self EntitySpawn, while the
        // world scene is still loading. NoteUserInfo stashes it and overlays the live
        // player / stashed PlayerInfo as those appear, so the paperdoll and stats are
        // not lost to the load order.
        NetUserInfo user = MapUserInfo(msg);
        NetGearSession.NoteUserInfo(user);
    }

    internal void ApplyItemList(ItemListNetMsg list, System.ReadOnlySpan<byte> payload)
    {
        NetItemEntry[] rows = MapItemList(list);
        byte[] body = NetCodec.EncodeItemList(list);
        int version = CharacterInventory.ReadVersionTail(payload, body);
        if (version < 0)
        {
            Debug.LogError(
                "[Inventory] ItemList tail is unreadable; expected 0 or 4 bytes after the body, payload="
                + payload.Length + " body=" + body.Length);
        }
        NetGearSession.NoteItemList(rows, version);
        Debug.Log("[Net] ItemList count=" + rows.Length + " version=" + version);
    }

    internal void ApplySkillList(SkillListNetMsg list)
    {
        NetSkillEntry[] rows = MapSkillList(list);
        for (int i = 0; i < rows.Length; i++)
        {
            LocalSkillReuse.NoteLevel(rows[i].SkillId, rows[i].Level);
            if (rows[i].ReuseDelayMs > 0)
            {
                LocalSkillReuse.Begin(rows[i].SkillId, rows[i].ReuseDelayMs);
                // SkillList carries the remaining reuse (relog / skill list refresh): restore the sweep
                // timeline so shortcut and skill window slots show the exact current progress.
                SkillCooldownState.Restore(
                    Shortcut.TYPE_SKILL,
                    rows[i].SkillId,
                    rows[i].ReuseDelayMs,
                    SkillReuseTotalMs(rows[i].SkillId, rows[i].Level));
            }
            else
            {
                SkillCooldownState.Cancel(Shortcut.TYPE_SKILL, rows[i].SkillId);
            }
        }
        SkillbarPacketServices.Skillbar?.RefreshCooldownOverlays();
        SkillListDto dto = MapSkillListToDto(rows);
        if (_skills != null) _skills.ApplySkillList(dto);
        else SkillListApplyIncomingPacketServices.ApplySkillList(dto);
        Debug.Log("[Net] SkillList count=" + rows.Length);
    }

    internal void ApplyMoveState(MoveStateMsg move)
    {
        if (move == null)
            return;
        if (MovementWireStop.IsInPlaceMoveState(move))
        {
            ApplyServerWireStop(move);
            return;
        }

        int objectId = (int)move.EntityValue;
        if (!TryGateEntityDelta("MoveState", objectId, move.EntityGeneration))
            return;

        MoveStateApplyCountForTests++;
        Vector3 dest = VectorUtils.ConvertPosToUnity(new Vector3(move.DestX, move.DestY, move.DestZ));
        Vector3 origin = VectorUtils.ConvertPosToUnity(new Vector3(move.OriginX, move.OriginY, move.OriginZ));
        World world = WorldApplyPacketServices.GameWorld ?? ControllerPacketServices.GameWorld;
        Entity mover = world != null ? world.GetEntityNoLockSync(objectId) : null;
        if (mover != null)
        {
            MovementGaitApply.Apply(mover, move.Running);
            if (mover.Stats != null)
            {
                EntitySpawnZeroSpeedMoveLog.MaybeLogDisallowedMove(
                    objectId,
                    mover.Stats.RunRealSpeed,
                    mover.Stats.WalkRealSpeed,
                    origin,
                    dest);
            }
        }
        var domain = new DomainMoveTo
        {
            ObjectId = objectId,
            Destination = dest,
            Origin = origin
        };
        if (_sink != null)
            _sink.ApplyMoveTo(domain);
        else if (WorldApplyPacketServices.WorldApply != null)
            WorldApplyPacketServices.WorldApply.MoveTo(
                objectId,
                dest,
                origin,
                CharMoveToLocationDto.FromUnity(objectId, dest, origin));
    }

    /// <summary>
    /// Mobius <c>StopMove</c> on the Fineage wire: in-place <see cref="MoveStateMsg"/> or inbound <see cref="NetOpcode.StopMove"/> with the same payload (#2973).
    /// </summary>
    internal void ApplyServerWireStop(MoveStateMsg stop)
    {
        if (stop == null)
            return;
        int objectId = (int)stop.EntityValue;
        if (!TryGateEntityDelta("StopMove", objectId, stop.EntityGeneration))
            return;

        WireStopApplyCountForTests++;
        Vector3 stopPos = VectorUtils.ConvertPosToUnity(new Vector3(stop.OriginX, stop.OriginY, stop.OriginZ));
        World world = WorldApplyPacketServices.GameWorld ?? ControllerPacketServices.GameWorld;
        Entity entity = world != null ? world.GetEntityNoLockSync(objectId) : null;
        if (entity != null)
            MovementGaitApply.Apply(entity, stop.Running);

        var domain = new DomainStopMove
        {
            ObjectId = objectId,
            StopPos = stopPos,
            Heading = -1,
        };

        if (objectId == SessionObjectId)
            LocalMovementReconcile.NoteServerMoveLeg();

        PostCritical(() =>
        {
            if (_sink != null)
                _sink.ApplyStopMove(domain);
            else if (WorldApplyPacketServices.WorldApply != null)
                WorldApplyPacketServices.WorldApply.StopMove(
                    StopMoveDto.FromUnity(objectId, stopPos, domain.Heading));
        });
    }

    internal void ApplyCorrection(PositionCorrectionMsg corr)
    {
        if (corr == null)
            return;
        int objectId = (int)corr.EntityValue;
        if (!TryGateEntityDelta("PositionCorrection", objectId, corr.EntityGeneration))
            return;
        Vector3 pos = VectorUtils.ConvertPosToUnity(new Vector3(corr.X, corr.Y, corr.Z));
        // Mobius StopRotation (Bluff / turn effects) ships as PositionCorrection with a real heading; plain
        // ValidatePosition drift leaves it 0, and heading 0 is also a valid "north" yaw — so only trust it when
        // the sender marked it. Net contract: negative = "no rotation".
        int heading = corr.Heading;
        // Domain apply — never INTENTION_MOVE_TO with dest==origin (fights approach MoveState).
        PostCritical(() =>
        {
            if (_sink != null)
                _sink.ApplyPositionCorrection(objectId, pos, heading);
            else if (WorldApplyPacketServices.WorldApply != null)
                WorldApplyPacketServices.WorldApply.ApplyPositionCorrection(objectId, pos, heading);
        });
    }
}
