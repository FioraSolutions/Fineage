using Fineage.Net.Contract;

/// <summary>Zone crest apply + on-demand <see cref="PledgeCommandKind.RequestCrest"/>.</summary>
public static class CrestPacketServices
{
    static bool _wired;

    [UnityEngine.RuntimeInitializeOnLoadMethod(UnityEngine.RuntimeInitializeLoadType.BeforeSceneLoad)]
    static void Bootstrap()
    {
        EnsureWired();
    }

    public static void EnsureWired()
    {
        if (_wired)
            return;
        _wired = true;
        L2InterludeCrestRegistry.OnCrestMissing = RequestCrestFromServer;
        CrestUiRefresh.EnsureWired();
    }

    public static void ApplyCrestData(CrestDataNetMsg msg)
    {
        EnsureWired();
        if (msg == null)
            return;
        L2InterludeCrestRegistry.StoreTexture(msg.Kind, msg.CrestId, msg.Data);
    }

    public static void RequestCrestFromServer(int kind, int crestId)
    {
        if (crestId == 0)
            return;
        var body = new PledgeCommandNetMsg
        {
            Kind = PledgeCommandKind.RequestCrest,
            IntArg1 = crestId,
            IntArg2 = kind,
        };
        ZoneCommands.Send(new PledgeCommandRequestCommand(body, "RequestPledgeCrest"));
    }
}