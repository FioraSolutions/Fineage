using System;
using System.Collections;
using UnityEngine;

/// <summary>
/// Lobby/world scene orchestration contract for App scope (#131).
/// Concrete <c>SceneLoader</c> stays ACS (streaming + UI packet bridges).
/// </summary>
public interface ISceneLoader
{
    string GameScene { get; }

    WorldClientLoadState WorldClientLoadState { get; }

    void LoadMenu();

    void ForceReloadFrontEndSingle();

    bool TryStartWorldEntryFromCharSelect(WorldEntryCharacter character);

    void ReportPreSpawnWorldEntryFailure(string message, CharSelectNetworkPhaseResult outcome);

    void BeginWorldEntryAfterSpawn();

    void CancelActiveWorldLoad();

    void LoadSWMap();

    void SwitchScene(string sceneName, Action<AsyncOperation> onComplete);

    IEnumerator WaitUntilActiveWorldLoadComplete();
}