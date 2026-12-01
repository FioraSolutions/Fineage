using System;

/// <summary>
/// Engine.u <c>AnimNotify_Sound.Random</c> / <c>AnimNotify_AttackVoice.Random</c>: the percent chance a notify plays
/// each time its clip crosses it (default 100 on AnimNotify_Sound). Authored values at or above 100 always play
/// (the dump has 200 and 250). Same convention as the ambient sound objects: roll 1..100, play when roll &lt;= Random.
/// </summary>
public static class AnimNotifyChance
{
    /// <param name="randomPercent">Authored Random; <see cref="AnimNotifyBinding.NoRandom"/> = class has none, always plays.</param>
    /// <param name="range">Integer roll, <c>range(minInclusive, maxExclusive)</c> (UnityEngine.Random.Range).</param>
    public static bool ShouldFire(int randomPercent, Func<int, int, int> range)
    {
        if (range == null)
            throw new ArgumentNullException(nameof(range));
        if (randomPercent == AnimNotifyBinding.NoRandom || randomPercent >= 100)
            return true;
        if (randomPercent < 0)
            throw new ArgumentOutOfRangeException(nameof(randomPercent), randomPercent, "AnimNotify Random must be >= 0");
        return range(1, 101) <= randomPercent;
    }
}
