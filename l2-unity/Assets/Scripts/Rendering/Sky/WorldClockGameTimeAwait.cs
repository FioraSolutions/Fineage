/// <summary>
/// Tracks in-world grace before logging missing Mobius <c>ClientSetTime</c>.
/// Login / character select never start this window — only an actual world entry does.
/// </summary>
public static class WorldClockGameTimeAwait
{
    public const float GraceSeconds = 12f;

    static bool _graceActive;
    static float _graceDeadline;

    public static void BeginWorldGrace(float unscaledTime)
    {
        _graceActive = true;
        _graceDeadline = unscaledTime + GraceSeconds;
    }

    public static void Reset()
    {
        _graceActive = false;
        _graceDeadline = 0f;
    }

    public static bool ShouldLogMissingClientSetTime(
        bool isPlaying,
        bool hasMobiusServerClock,
        bool alreadyLogged,
        AppFlow.Phase phase,
        float unscaledTime)
    {
        if (alreadyLogged || !isPlaying || hasMobiusServerClock)
            return false;

        if (phase != AppFlow.Phase.World)
            return false;

        if (!_graceActive || unscaledTime < _graceDeadline)
            return false;

        return true;
    }
}