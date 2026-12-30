using UnityEngine;

public static class MoveTrace2972Bootstrap
{
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void InstallDriver()
    {
        if (!MoveTrace2972.Enabled)
            return;
        if (Object.FindAnyObjectByType<MoveTrace2972Driver>() != null)
            return;

        var go = new GameObject(nameof(MoveTrace2972Driver));
        go.hideFlags = HideFlags.HideAndDontSave;
        go.AddComponent<MoveTrace2972Driver>();
    }
}