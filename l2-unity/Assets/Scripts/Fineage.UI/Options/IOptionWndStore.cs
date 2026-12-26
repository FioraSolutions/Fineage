using System;

/// <summary>
/// Persistence abstraction for OptionWnd so PR 2 can plug in live GameSettings/PlayerPrefs
/// while EditMode tests run against an isolated in-memory store without touching developer prefs.
/// </summary>
public interface IOptionWndStore
{
    OptionWndState Load();
    void Save(OptionWndState state);
}

public sealed class InMemoryOptionWndStore : IOptionWndStore
{
    OptionWndState _stored;

    public int SaveCount { get; private set; }

    public InMemoryOptionWndStore(OptionWndState initial = null)
    {
        _stored = (initial ?? OptionWndState.CreateDefault()).Clone();
    }

    public OptionWndState Load()
    {
        return _stored.Clone();
    }

    public void Save(OptionWndState state)
    {
        if (state == null)
            throw new ArgumentNullException(nameof(state));
        _stored = state.Clone();
        SaveCount++;
    }
}
