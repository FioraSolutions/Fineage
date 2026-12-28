using System.Threading;

/// <summary>
/// Tracks which <see cref="GameLifetimeScope"/> owns the current game-scope static *PacketServices bindings (#2825).
/// </summary>
public static class GameScopeBindingOwner
{
    static int _activeScopeId;
    static int _nextScopeId;

    public static int BeginScope(GameLifetimeScope scope)
    {
        int id = Interlocked.Increment(ref _nextScopeId);
        scope.SetGameScopeBindingId(id, buildCompleted: false);
        Interlocked.Exchange(ref _activeScopeId, id);
        return id;
    }

    public static void MarkBuildCompleted(GameLifetimeScope scope, int scopeId)
    {
        if (scope == null || scope.GameScopeBindingId != scopeId)
            return;
        scope.SetGameScopeBindingId(scopeId, buildCompleted: true);
    }

    /// <summary>
    /// True when this scope finished its build callback and is still the active binding owner.
    /// </summary>
    public static bool ShouldTeardown(GameLifetimeScope scope)
    {
        if (scope == null || !scope.GameScopeBindingBuildCompleted)
            return false;
        return scope.GameScopeBindingId == Volatile.Read(ref _activeScopeId);
    }
}