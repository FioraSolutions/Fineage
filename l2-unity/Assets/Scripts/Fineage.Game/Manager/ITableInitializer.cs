using System.Collections;

/// <summary>
/// Startup table load for <c>GameManager</c> (#131 S31 / #2762 login framing).
/// Concrete <c>TableInitializer</c> stays Assembly-CSharp.
/// </summary>
public interface ITableInitializer
{
    bool IsWorldPhaseComplete { get; }

    void LoadLoginEntryPhase();

    IEnumerator LoadAccountLobbyPhaseFramed(float maxMillisecondsPerFrame);

    IEnumerator LoadWorldPhaseFramed(float maxMillisecondsPerFrame);

    IEnumerator LoadAllPhasesFramed(float maxMillisecondsPerFrame);

    /// <summary>Loads every phase synchronously — tests and legacy callers only.</summary>
    void LoadTables();
}