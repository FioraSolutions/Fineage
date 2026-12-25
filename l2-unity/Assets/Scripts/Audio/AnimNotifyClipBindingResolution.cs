using System.Collections.Generic;

/// <summary>
/// Result of resolving which notify bindings (if any) apply to a clip.
/// <see cref="Bindings"/> is null when resolution failed; an empty list means a valid official sequence with no notify rows.
/// </summary>
public readonly struct AnimNotifyClipBindingResolution
{
    public string Animation { get; }
    public string Sequence { get; }
    public IReadOnlyList<AnimNotifyBinding> Bindings { get; }
    public string Error { get; }

    public AnimNotifyClipBindingResolution(
        string animation,
        string sequence,
        IReadOnlyList<AnimNotifyBinding> bindings,
        string error)
    {
        Animation = animation;
        Sequence = sequence;
        Bindings = bindings;
        Error = error;
    }
}