using System;
using System.Threading;

/// <summary>
/// Monotonic generation for game-scoped deferred applies (#2825). Bumped on <see cref="GameLifetimeScope"/> teardown.
/// Lobby/login work queued without <see cref="WrapGameScopedApply"/> is not gated.
/// </summary>
public static class GameScopeApplyGeneration
{
    static int _generation;

    public static int Current => Volatile.Read(ref _generation);

    public static void BumpForGameScopeTeardown() =>
        Interlocked.Increment(ref _generation);

    public static Action WrapGameScopedApply(Action action)
    {
        if (action == null)
            return null;
        int captured = Current;
        return () =>
        {
            if (captured != Current)
                return;
            action();
        };
    }
}