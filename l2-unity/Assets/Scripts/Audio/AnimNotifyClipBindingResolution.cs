using System.Collections.Generic;

/// <summary>
/// Result of resolving which notify bindings (if any) apply to a clip.
/// <see cref="Bindings"/> is null when resolution failed; an empty list means a valid official sequence with no notify rows.
/// </summary>
public readonly struct AnimNotifyClipBindingResolution
{
    public string Animation { get; init; }
    public string Sequence { get; init; }
    public IReadOnlyList<AnimNotifyBinding> Bindings { get; init; }
    public string Error { get; init; }
}