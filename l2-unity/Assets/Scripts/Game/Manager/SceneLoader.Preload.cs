using System.Collections;
using UnityEngine;

public partial class SceneLoader
{
    public IEnumerator WaitUntilGameHudPreloadComplete()
    {
        while (!_gameHudPreloadComplete)
            yield return null;
    }

    void CancelGameHudPreload()
    {
        if (_gameHudPreloadCoroutine != null)
        {
            StopCoroutine(_gameHudPreloadCoroutine);
            _gameHudPreloadCoroutine = null;
        }

        _gameHudPreloadComplete = false;
    }
}