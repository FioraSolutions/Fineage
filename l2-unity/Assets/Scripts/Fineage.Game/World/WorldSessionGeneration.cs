/// <summary>
/// Monotonic generation for in-world client sessions. Bumped when tearing down the active world so
/// in-flight async NPC spawns from the previous session cannot register after <see cref="SpawnFrameBudget"/> cancel flags are cleared.
/// </summary>
public static class WorldSessionGeneration
{
    static uint _current;

    public static uint Current => _current;

    public static uint Bump() => ++_current;

    public static bool Matches(uint captured) => captured == _current;
}