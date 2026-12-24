using System.Threading;

/// <summary>
/// Monotonic version token with a linked <see cref="CancellationToken"/> per generation.
/// Used for cancellable lobby roster builds and map-tile instantiation passes.
/// </summary>
public sealed class VersionedWorkSession
{
    int _version;
    CancellationTokenSource _cts;

    public int Version => _version;

    /// <summary>Bumps the version, cancels any prior generation, and returns the new version.</summary>
    public int BeginNext()
    {
        _version++;
        CancelInternal();
        _cts = new CancellationTokenSource();
        return _version;
    }

    public void Cancel()
    {
        _version++;
        CancelInternal();
    }

    public bool IsCurrent(int generation) => generation == _version;

    public CancellationToken Token => _cts != null ? _cts.Token : CancellationToken.None;

    void CancelInternal()
    {
        if (_cts == null)
            return;
        try
        {
            _cts.Cancel();
        }
        finally
        {
            _cts.Dispose();
            _cts = null;
        }
    }
}