using Fineage.Net.Contract;

/// <summary>
/// Builds outbound door operate packets from <see cref="DoorStatusNetMsg"/> session rows (#3596).
/// Clan hall targeted operate has no Net contract opcode yet — callers must handle <see cref="BuildResult.MissingOpcode"/>.
/// </summary>
public static class DoorOperateWire
{
    public enum BuildResult
    {
        Ok,
        MissingStatus,
        WallNotOperable,
        MissingOpcode,
        MissingCastleId
    }

    public static BuildResult TryBuildCastleOperate(
        int objectId,
        bool open,
        out CastleCommandNetMsg message)
    {
        message = null;
        if (!NetDoorSession.TryGetStatus(objectId, out DoorStatusNetMsg status) || status == null)
            return BuildResult.MissingStatus;
        if (status.Wall)
            return BuildResult.WallNotOperable;
        if (status.HallId > 0 && status.CastleId <= 0)
            return BuildResult.MissingOpcode;
        if (status.CastleId <= 0)
            return BuildResult.MissingCastleId;

        message = new CastleCommandNetMsg
        {
            Kind = CastleCommandKind.OperateDoor,
            CastleId = status.CastleId,
            IntArg1 = status.DoorId,
            IntArg2 = open ? 1 : 0
        };
        return BuildResult.Ok;
    }
}