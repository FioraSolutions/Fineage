using Fineage.Net.Contract;

/// <summary>Client → zone opcode <c>CastleCommand</c> (<see cref="CastleCommandKind"/>).</summary>
public sealed class CastleCommandRequestCommand : INetworkCommand
{
    public CastleCommandNetMsg Body;
    public string RequestName;

    public CastleCommandRequestCommand(CastleCommandNetMsg body, string requestName)
    {
        Body = body;
        RequestName = requestName ?? body?.Kind.ToString() ?? "CastleCommand";
    }
}