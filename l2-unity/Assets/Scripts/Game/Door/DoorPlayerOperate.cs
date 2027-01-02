/// <summary>Player-initiated open/close for targeted castle gates (Mobius <c>CastleCommand</c> operate door).</summary>
public static class DoorPlayerOperate
{
    public static void RequestToggle(int objectId)
    {
        if (objectId <= 0)
            return;
        if (!NetDoorSession.TryGetStatus(objectId, out var status) || status == null)
        {
            FineageLog.Error(
                FineageLogCategory.Net,
                $"Door operate: no DoorStatus for objectId={objectId}; wait for zone fanout after spawn.");
            return;
        }

        bool open = !status.Open;
        DoorOperateWire.BuildResult build = DoorOperateWire.TryBuildCastleOperate(objectId, open, out var cmd);
        switch (build)
        {
            case DoorOperateWire.BuildResult.Ok:
                ZoneCommands.Send(new CastleCommandRequestCommand(cmd, open ? "OpenCastleDoor" : "CloseCastleDoor"));
                return;
            case DoorOperateWire.BuildResult.MissingOpcode:
                FineageLog.Error(
                    FineageLogCategory.Net,
                    $"Door operate: targeted clan hall door objectId={objectId} doorId={status.DoorId} hallId={status.HallId} "
                    + "has no client Net opcode (use ClanHallDoorman / Doorman NPC bypass until contract adds one).");
                return;
            case DoorOperateWire.BuildResult.WallNotOperable:
                FineageLog.Error(
                    FineageLogCategory.Net,
                    $"Door operate: objectId={objectId} doorId={status.DoorId} is a wall segment, not openable.");
                return;
            case DoorOperateWire.BuildResult.MissingCastleId:
                FineageLog.Error(
                    FineageLogCategory.Net,
                    $"Door operate: objectId={objectId} doorId={status.DoorId} missing castleId/hallId scope.");
                return;
            default:
                FineageLog.Error(FineageLogCategory.Net, $"Door operate: no DoorStatus for objectId={objectId}.");
                return;
        }
    }
}