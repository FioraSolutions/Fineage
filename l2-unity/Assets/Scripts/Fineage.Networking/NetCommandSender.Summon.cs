using System;
using System.Threading.Tasks;
using Fineage.Net.Contract;

public sealed partial class NetCommandSender
{
    public Task SendSummonCommandAsync(SummonCommandNetMsg msg)
    {
        if (msg == null || !TryGetZone(out NetTransport zone))
            return Task.CompletedTask;
        return zone.SendAsync(NetOpcode.SummonCommand, NetCodec.EncodeSummonCommand(msg), _nextSeq());
    }
}
