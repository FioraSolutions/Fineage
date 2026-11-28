using UnityEngine;

/// <summary>
/// Keeps the L2 arrow on screen wherever no <see cref="NpcCursorManager"/> is running: the login window and the
/// character select (lobby). Created once per player session; in-world the manager of the local pawn owns the cursor
/// (hover sword / talk / pickup) and this host stays idle.
/// </summary>
public sealed class GameCursorHost : MonoBehaviour
{
    static GameCursorHost _instance;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Bootstrap()
    {
        if (_instance != null)
            return;
        var go = new GameObject("GameCursorHost") { hideFlags = HideFlags.HideAndDontSave };
        DontDestroyOnLoad(go);
        _instance = go.AddComponent<GameCursorHost>();
    }

    void Awake()
    {
        GameCursor.Invalidate();
    }

    // The Editor Game view (and the OS on alt-tab) drops a custom cursor when focus leaves; re-apply on return.
    void OnApplicationFocus(bool focused)
    {
        if (focused)
            GameCursor.Invalidate();
    }

    void Update()
    {
        if (NpcCursorManager.ActiveCount > 0)
            return;
        GameCursor.ApplyDefault();
    }
}
