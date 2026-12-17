using System;
using FMODUnity;
using UnityEngine;

/// <summary>
/// One FMOD <see cref="StudioListener"/> for the whole client: a dedicated DDOL object is reparented under
/// the active camera instead of adding listeners per scene/camera.
/// </summary>
public static class StudioListenerLifecycle
{
    const string ListenerObjectName = "FineageStudioListener";

    static StudioListener _singleton;
    static int _purgeFrame = -1;

    public static void EnsureBootstrapHost(GameObject host)
    {
        if (host == null)
            throw new ArgumentNullException(nameof(host), "StudioListenerLifecycle.EnsureBootstrapHost requires a persistent host GameObject.");

        StudioListener listener = ResolveSingleton();
        DetachFromForeignHost(listener, host);
        listener.enabled = true;
        PurgeDuplicates(listener);
    }

    public static void AttachRequired(Camera camera)
    {
        if (camera == null)
            throw new InvalidOperationException("StudioListenerLifecycle.AttachRequired: active camera is required but was null.");
        Attach(camera);
    }

    public static void Attach(Camera camera)
    {
        if (camera == null)
            throw new ArgumentNullException(nameof(camera), "StudioListenerLifecycle.Attach requires a camera.");

        StudioListener listener = ResolveSingleton();
        ReparentToCamera(listener, camera);
        listener.enabled = true;
        PurgeDuplicates(listener);
    }

    static StudioListener ResolveSingleton()
    {
        if (_singleton != null)
            return _singleton;

        _singleton = UnityEngine.Object.FindFirstObjectByType<StudioListener>(FindObjectsInactive.Include);
        if (_singleton != null)
            return EnsureOnDedicatedObject(_singleton);

        GameObject listenerObject = new GameObject(ListenerObjectName);
        UnityEngine.Object.DontDestroyOnLoad(listenerObject);
        _singleton = listenerObject.AddComponent<StudioListener>();
        return _singleton;
    }

    static StudioListener EnsureOnDedicatedObject(StudioListener existing)
    {
        if (existing.gameObject.name == ListenerObjectName
            && existing.GetComponents<Component>().Length <= 2)
        {
            UnityEngine.Object.DontDestroyOnLoad(existing.gameObject);
            _singleton = existing;
            return existing;
        }

        GameObject listenerObject = new GameObject(ListenerObjectName);
        UnityEngine.Object.DontDestroyOnLoad(listenerObject);
        StudioListener moved = listenerObject.AddComponent<StudioListener>();
        UnityEngine.Object.Destroy(existing);
        _singleton = moved;
        return moved;
    }

    static void DetachFromForeignHost(StudioListener listener, GameObject bootstrapHost)
    {
        Transform listenerTransform = listener.transform;
        if (listenerTransform.parent == null)
            return;
        if (listenerTransform.parent != bootstrapHost.transform)
            return;
        if (listener.gameObject == bootstrapHost)
            return;

        listenerTransform.SetParent(null, false);
    }

    static void ReparentToCamera(StudioListener listener, Camera camera)
    {
        Transform listenerTransform = listener.transform;
        Transform cameraTransform = camera.transform;
        if (listenerTransform.parent == cameraTransform)
            return;

        listenerTransform.SetParent(cameraTransform, false);
        listenerTransform.localPosition = Vector3.zero;
        listenerTransform.localRotation = Quaternion.identity;
    }

    static void PurgeDuplicates(StudioListener keep)
    {
        if (_purgeFrame == Time.frameCount)
            return;
        _purgeFrame = Time.frameCount;

        StudioListener[] all = UnityEngine.Object.FindObjectsByType<StudioListener>(
            FindObjectsInactive.Include,
            FindObjectsSortMode.None);
        for (int i = 0; i < all.Length; i++)
        {
            StudioListener other = all[i];
            if (other == null || other == keep)
                continue;
            UnityEngine.Object.Destroy(other);
        }
    }
}