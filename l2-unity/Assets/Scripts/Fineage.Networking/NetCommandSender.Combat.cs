using System;
using System.Threading.Tasks;
using Fineage.Net.Contract;

public sealed partial class NetCommandSender
{
    public Task SendMoveAsync(int destX, int destY, int destZ)
    {
        if (CombatTrace.Enabled)
            CombatTrace.Write("tx.move", "dest=" + destX + "," + destY + "," + destZ);
        if (!TryGetZone(out NetTransport zone))
            return Task.CompletedTask;
        return zone.SendAsync(
            NetOpcode.MoveInput,
            NetCodec.EncodeMoveInput(new MoveInputMsg { DestX = destX, DestY = destY, DestZ = destZ }),
            _nextSeq());
    }

    public Task SendSelectTargetAsync(int targetObjectId)
    {
        if (CombatTrace.Enabled)
            CombatTrace.Write("tx.select", "tgt=" + targetObjectId);
        if (!TryGetZone(out NetTransport zone))
            return Task.CompletedTask;
        return zone.SendAsync(
            NetOpcode.SelectTarget,
            NetCodec.EncodeSelectTarget(new SelectTargetNetMsg { TargetObjectId = targetObjectId }),
            _nextSeq());
    }

    internal static byte[] BuildAttackRequest(int targetObjectId, bool forced) =>
        NetCodec.EncodeAttackRequest(new AttackRequestNetMsg
        {
            TargetObjectId = targetObjectId,
            Forced = forced
        });

    public Task SendAttackRequestAsync(int targetObjectId, bool forced)
    {
        if (CombatTrace.Enabled)
            CombatTrace.Write("tx.attack", "tgt=" + targetObjectId + " forced=" + forced);
        byte[] payload = BuildAttackRequest(targetObjectId, forced);
        if (!TryGetZone(out NetTransport zone))
            return Task.CompletedTask;
        return zone.SendAsync(NetOpcode.AttackRequest, payload, _nextSeq());
    }

    public Task SendUseSkillAsync(int skillId, int targetObjectId, bool ctrlPressed)
    {
        if (!TryGetZone(out NetTransport zone))
            return Task.CompletedTask;
        return zone.SendAsync(
            NetOpcode.UseSkill,
            NetCodec.EncodeUseSkill(new UseSkillNetMsg
            {
                SkillId = skillId,
                TargetObjectId = targetObjectId,
                CtrlPressed = ctrlPressed
            }),
            _nextSeq());
    }

    public Task SendTargetCancelAsync()
    {
        if (CombatTrace.Enabled)
            CombatTrace.Write("tx.cancel", "");
        if (!TryGetZone(out NetTransport zone))
            return Task.CompletedTask;
        return zone.SendAsync(NetOpcode.TargetCancelRequest, Array.Empty<byte>(), _nextSeq());
    }

    public Task SendActionUseAsync(int actionId, bool ctrlPressed, bool shiftPressed)
    {
        if (CombatTrace.Enabled)
            CombatTrace.Write("tx.action", "action=" + actionId + " ctrl=" + ctrlPressed + " shift=" + shiftPressed);
        if (!TryGetZone(out NetTransport zone))
            return Task.CompletedTask;
        return zone.SendAsync(
            NetOpcode.RequestActionUse,
            NetCodec.EncodeActionUse(new ActionUseNetMsg
            {
                ActionId = actionId,
                CtrlPressed = ctrlPressed,
                ShiftPressed = shiftPressed
            }),
            _nextSeq());
    }

    public Task SendValidatePositionAsync(int x, int y, int z, int heading)
    {
        if (CombatTrace.Enabled)
            CombatTrace.Write("tx.validate", "pos=" + x + "," + y + "," + z + " heading=" + heading);
        if (!TryGetZone(out NetTransport zone))
            return Task.CompletedTask;
        return zone.SendAsync(
            NetOpcode.ValidatePosition,
            NetCodec.EncodeValidatePosition(new ValidatePositionMsg
            {
                X = x,
                Y = y,
                Z = z,
                Heading = heading
            }),
            _nextSeq());
    }

    /// <summary>Interlude Appearing (opcode 0x30, empty body). The zone answers with UserInfo after client-local teleport.</summary>
    public Task SendAppearingAsync()
    {
        if (CombatTrace.Enabled)
            CombatTrace.Write("tx.appearing", "");
        if (!TryGetZone(out NetTransport zone))
            return Task.CompletedTask;
        return zone.SendAsync(NetOpcode.Appearing, NetCodec.EncodeAppearing(), _nextSeq());
    }

    public Task SendSayAsync(string text, int chatType, string target = "")
    {
        if (!TryGetZone(out NetTransport zone))
            return Task.CompletedTask;
        return zone.SendAsync(
            NetOpcode.Say,
            NetCodec.EncodeSay(new SayNetMsg
            {
                Text = text ?? "",
                ChatType = chatType,
                Target = target ?? ""
            }),
            _nextSeq());
    }

    /// <summary>Retail <c>RequestRestart</c>: empty body. The zone answers with <c>RestartResponse</c>.</summary>
    public Task SendRestartRequestAsync()
    {
        if (!TryGetZone(out NetTransport zone))
        {
            UnityEngine.Debug.LogError("[Net] RequestRestart not sent: the zone connection is not open.");
            return Task.CompletedTask;
        }

        return zone.SendAsync(NetOpcode.RequestRestart, System.Array.Empty<byte>(), _nextSeq());
    }

    public Task SendReviveRequestAsync(int action)
    {
        if (!TryGetZone(out NetTransport zone))
            return Task.CompletedTask;
        return zone.SendAsync(
            NetOpcode.ReviveRequest,
            NetCodec.EncodeReviveRequest(new ReviveRequestNetMsg { Action = action }),
            _nextSeq());
    }
}
