public sealed partial class WorldPacketApply
{
    public static int NpcSpawnRetryScheduleCount;

    public void ScheduleNpcSpawnRetry(NpcSpawnRequest request)
    {
        if (request == null || request.Identity == null)
            return;

        NpcSpawnRetryScheduleCount++;

        var npcInfo = new NpcInfoDto
        {
            Identity = request.Identity,
            Status = request.Status,
            Stats = request.Stats
        };
        QueueWorldNextFrame(apply => apply.UpdateNpc(npcInfo));
    }
}