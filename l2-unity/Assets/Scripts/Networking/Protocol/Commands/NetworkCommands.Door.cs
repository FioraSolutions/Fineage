/// <summary>Fineage Net <see cref="Fineage.Net.Contract.NetOpcode.DoorGateAnswer"/> (0x0400) — 1 yes, 0 no.</summary>
public sealed class DoorGateAnswerCommand : INetworkCommand
{
    public int Response { get; }

    public DoorGateAnswerCommand(int response)
    {
        Response = response;
    }
}