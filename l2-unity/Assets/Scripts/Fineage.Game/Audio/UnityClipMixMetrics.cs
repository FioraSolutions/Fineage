/// <summary>
/// Lightweight counters for Unity clip-path mix work (#3096). Used to compare behavior across PRs
/// (owner-id routing, ledger, per-clip cap, crowd gain). Not a gameplay API.
/// </summary>
public static class UnityClipMixMetrics
{
    /// <summary><see cref="AudioService.PlayClipAt"/> entered audibility + pool claim (any source).</summary>
    public static long WorldPlayAttempts;

    /// <summary>Plays that claimed a pool voice with a non-zero actor id.</summary>
    public static long WorldPlaysWithOwnerId;

    /// <summary>Plays that claimed a pool voice with owner id 0 (non-actor one-shots).</summary>
    public static long WorldPlaysOwnerIdZero;

    /// <summary>Last observed <see cref="AudioEmitterPool.ActiveWorld"/> after a successful claim.</summary>
    public static int LastActiveWorldVoices;

    /// <summary>Last observed <see cref="AudioEmitterPool.ActiveVoice"/> after a successful claim.</summary>
    public static int LastActiveVoiceVoices;

    public static long MixRefusedPerClipCap;
    public static long MixRefusedBurstCap;
    public static long MixAdmitted;
    public static float LastCrowdOutputGainScale = 1f;
    public static WorldClipMixTier LastAdmittedTier;

    public static void RecordWorldPlayAttempt(int ownerId, int activeWorld, int activeVoice)
    {
        WorldPlayAttempts++;
        if (ownerId != 0)
            WorldPlaysWithOwnerId++;
        else
            WorldPlaysOwnerIdZero++;
        LastActiveWorldVoices = activeWorld;
        LastActiveVoiceVoices = activeVoice;
    }

    public static void RecordMixRefusal(string reason)
    {
        if (reason == WorldClipMixPolicy.ReasonPerClipCap)
            MixRefusedPerClipCap++;
        else if (reason == WorldClipMixPolicy.ReasonBurstCap)
            MixRefusedBurstCap++;
    }

    public static void RecordMixAdmission(WorldClipMixTier tier, float crowdOutputGainScale)
    {
        MixAdmitted++;
        LastAdmittedTier = tier;
        LastCrowdOutputGainScale = crowdOutputGainScale;
    }
}