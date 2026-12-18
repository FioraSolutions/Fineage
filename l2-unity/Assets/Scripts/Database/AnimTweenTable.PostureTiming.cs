using System;
using System.Collections.Generic;

public sealed partial class AnimTweenTable
{
    readonly Dictionary<string, int> _framesByMeshSequence =
        new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);

    /// <summary>
    /// Retail wall-clock length of one sequence on <paramref name="meshAnim"/>: (frames - 1) / 30.
    /// AnimTween rows are resampled to a 30 fps grid, so this equals the ukx (NumRawFrames - 1) / AnimRate
    /// (MOrc Sit_MOrc 101 frames → 3.333 s = PSA 41 frames @ 12 fps).
    /// </summary>
    public bool TryGetSequenceSeconds(string meshAnim, string sequence, out float seconds)
    {
        seconds = 0f;
        if (Count == 0)
            Initialize();
        if (string.IsNullOrEmpty(meshAnim) || string.IsNullOrEmpty(sequence))
            return false;
        if (!_framesByMeshSequence.TryGetValue(meshAnim + "\0" + sequence, out int frames) || frames <= 1)
            return false;
        seconds = (frames - 1) / 30f;
        return true;
    }
}
