using System.Threading.Tasks;
using Fineage.Net.Contract;

public sealed partial class NetCommandSender
{
    public Task SendCastleCommandAsync(CastleCommandNetMsg message)
    {
        if (message == null || !TryGetZone(out NetTransport zone))
            return Task.CompletedTask;
        return zone.SendAsync(
            NetOpcode.CastleCommand,
            NetCodec.EncodeCastleCommand(message),
            _nextSeq());
    }
}