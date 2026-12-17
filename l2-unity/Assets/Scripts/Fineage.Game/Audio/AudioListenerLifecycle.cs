using UnityEngine;

/// <summary>
/// One <see cref="AudioListener"/> for the whole client: a dedicated object is reparented under the
/// active main camera instead of adding a listener component on every camera GameObject.
/// </summary>
public static class AudioListenerLifecycle
{
    const string ListenerObjectName = "FineageAudioListener";

    static AudioListener _singleton;
    static int _purgeFrame = -1;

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
        ReparentToCamera(listener, camera);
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

        GameObject listenerObject = new GameObject(ListenerObjectName);
        Object.DontDestroyOnLoad(listenerObject);
        _singleton = listenerObject.AddComponent<AudioListener>();
        return _singleton;
    }

    static AudioListener EnsureOnDedicatedObject(AudioListener existing)
    {
        if (existing.gameObject.name == ListenerObjectName
            && existing.GetComponents<Component>().Length <= 2)
        {
            Object.DontDestroyOnLoad(existing.gameObject);
            _singleton = existing;
            return existing;
        }

        GameObject listenerObject = new GameObject(ListenerObjectName);
        Object.DontDestroyOnLoad(listenerObject);
        AudioListener moved = listenerObject.AddComponent<AudioListener>();
        Object.Destroy(existing);
        _singleton = moved;
        return moved;
    }

    static void ReparentToCamera(AudioListener listener, Camera camera)
    {
        Transform listenerTransform = listener.transform;
        Transform cameraTransform = camera.transform;
        if (listenerTransform.parent == cameraTransform)
            return;

        listenerTransform.SetParent(cameraTransform, false);
        listenerTransform.localPosition = Vector3.zero;
        listenerTransform.localRotation = Quaternion.identity;
    }

    static void PurgeDuplicates(AudioListener keep)
    {
        if (_purgeFrame == Time.frameCount)
            return;
        _purgeFrame = Time.frameCount;

        AudioListener[] all = Object.FindObjectsByType<AudioListener>(
            FindObjectsInactive.Include,
            FindObjectsSortMode.None);
        for (int i = 0; i < all.Length; i++)
        {
            AudioListener other = all[i];
            if (other == null || other == keep)
                continue;
            Object.Destroy(other);
        }
    }
}