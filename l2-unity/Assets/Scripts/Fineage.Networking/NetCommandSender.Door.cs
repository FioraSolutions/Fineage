using System.Threading.Tasks;
using Fineage.Net.Contract;

public sealed partial class NetCommandSender
{
    public Task SendDoorGateAnswerAsync(int response)
    {
        if (!TryGetZone(out NetTransport zone))
            return Task.CompletedTask;
        return zone.SendAsync(
            NetOpcode.DoorGateAnswer,
            NetCodec.EncodeDoorGateAnswer(new DoorGateAnswerNetMsg { Response = response }),
            _nextSeq());
    }
}