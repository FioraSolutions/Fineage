using System.Threading.Tasks;
using Fineage.Net.Contract;

public sealed partial class NetSession
{
    /// <summary>Client → zone <see cref="NetOpcode.SummonCommand"/> (Interlude pet item use / give / take).</summary>
    public Task SendSummonCommand(SummonCommandNetMsg msg) =>
        _commandSender.SendSummonCommandAsync(msg);
}
