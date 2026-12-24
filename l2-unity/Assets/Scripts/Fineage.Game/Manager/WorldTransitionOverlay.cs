using UnityEngine;

/// <summary>
/// DontDestroyOnLoad full-screen cover for char-select → world entry. Survives Menu/Game scene toggles.
/// </summary>
public static class WorldTransitionOverlay
{
    const string RootName = "FineageWorldTransitionOverlay";

    static GameObject _root;
    static Camera _camera;

    public static bool IsVisible => _root != null && _root.activeSelf;

    public static void Show()
    {
        Ensure();
        _root.SetActive(true);
        _camera.enabled = true;
    }

    public static void Hide()
    {
        if (_root == null)
            return;
        _camera.enabled = false;
        _root.SetActive(false);
    }

    static void Ensure()
    {
        if (_root != null)
            return;

        _root = new GameObject(RootName);
        Object.DontDestroyOnLoad(_root);

        _camera = _root.AddComponent<Camera>();
        _camera.clearFlags = CameraClearFlags.SolidColor;
        _camera.backgroundColor = Color.black;
        _camera.cullingMask = 0;
        _camera.depth = 1000f;
        _camera.useOcclusionCulling = false;
        _root.SetActive(false);
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetOnSubsystemRegistration()
    {
        _root = null;
        _camera = null;
    }
}