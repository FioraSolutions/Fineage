using UnityEngine;

/// <summary>
/// One <see cref="AudioListener"/> for the whole client: a dedicated root DDOL object follows the
/// active camera via <see cref="ListenerCameraFollower"/> instead of parenting into scene cameras.
/// </summary>
public static class AudioListenerLifecycle
{
    const string ListenerObjectName = "FineageAudioListener";

    static AudioListener _singleton;

    /// <summary>
    /// Play Mode may run clip/FMOD probes before any scene camera exists; ensure one DDOL listener
    /// so Unity does not log "no audio listeners" during Menu boot.
    /// </summary>
    public static void EnsureStartupListener()
    {
        AudioListener listener = ResolveSingleton();
        EnsureRootDdol(listener.transform);
        listener.enabled = true;
    }

    public static bool TryPrepare()
    {
        Camera camera = Camera.main;
        if (camera == null || !camera.isActiveAndEnabled)
            return false;
        return Attach(camera);
    }

    public static bool Attach(Camera camera)
    {
        if (camera == null)
            return false;

        AudioListener listener = ResolveSingleton();
        EnsureRootDdol(listener.transform);
        EnsureFollower(listener.gameObject).Bind(camera);
        listener.enabled = true;
        if (!camera.isActiveAndEnabled || !listener.isActiveAndEnabled)
            return false;

        PurgeDuplicates(listener);
        return true;
    }

    static AudioListener ResolveSingleton()
    {
        if (_singleton != null)
            return _singleton;

        _singleton = Object.FindFirstObjectByType<AudioListener>(FindObjectsInactive.Include);
        if (_singleton != null)
            return EnsureOnDedicatedObject(_singleton);

        GameObject listenerObject = CreateDedicatedListenerObject();
        _singleton = listenerObject.AddComponent<AudioListener>();
        return _singleton;
    }

    static GameObject CreateDedicatedListenerObject()
    {
        GameObject listenerObject = new GameObject(ListenerObjectName);
        if (Application.isPlaying)
            Object.DontDestroyOnLoad(listenerObject);
        listenerObject.AddComponent<ListenerCameraFollower>();
        return listenerObject;
    }

    static AudioListener EnsureOnDedicatedObject(AudioListener existing)
    {
        if (IsDedicatedRoot(existing))
        {
            _singleton = existing;
            return existing;
        }

        GameObject listenerObject = CreateDedicatedListenerObject();
        AudioListener moved = listenerObject.AddComponent<AudioListener>();
        DestroyListenerUnityObject(existing);
        _singleton = moved;
        return moved;
    }

    static bool IsDedicatedRoot(AudioListener listener)
    {
        if (listener.gameObject.name != ListenerObjectName)
            return false;
        if (listener.transform.parent != null)
            return false;
        return listener.GetComponent<ListenerCameraFollower>() != null;
    }

    static void EnsureRootDdol(Transform listenerTransform)
    {
        if (listenerTransform.parent != null)
            listenerTransform.SetParent(null, false);
        if (Application.isPlaying)
            Object.DontDestroyOnLoad(listenerTransform.gameObject);
    }

    /// <summary>EditMode tests: destroy dedicated listener roots and clear cached singleton.</summary>
    public static void ResetForEditModeTests()
    {
        _singleton = null;
        GameObject dedicated = GameObject.Find(ListenerObjectName);
        if (dedicated != null)
            Object.DestroyImmediate(dedicated);
    }

    static ListenerCameraFollower EnsureFollower(GameObject listenerObject)
    {
        ListenerCameraFollower follower = listenerObject.GetComponent<ListenerCameraFollower>();
        if (follower == null)
            follower = listenerObject.AddComponent<ListenerCameraFollower>();
        return follower;
    }

    static void PurgeDuplicates(AudioListener keep)
    {
        AudioListener[] all = Object.FindObjectsByType<AudioListener>(
            FindObjectsInactive.Include,
            FindObjectsSortMode.None);
        for (int i = 0; i < all.Length; i++)
        {
            AudioListener other = all[i];
            if (other == null || other == keep)
                continue;
            other.enabled = false;
            DestroyListenerUnityObject(other);
        }
    }

    static void DestroyListenerUnityObject(Object target)
    {
        if (target == null)
            return;
        if (Application.isPlaying)
            Object.Destroy(target);
        else
            Object.DestroyImmediate(target);
    }
}