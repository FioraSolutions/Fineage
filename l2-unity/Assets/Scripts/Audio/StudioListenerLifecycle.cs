using System;
using FMODUnity;
using UnityEngine;

/// <summary>
/// One FMOD <see cref="StudioListener"/> for the whole client: a dedicated root DDOL object follows
/// the active camera via <see cref="ListenerCameraFollower"/> instead of parenting into scene cameras.
/// </summary>
public static class StudioListenerLifecycle
{
    const string ListenerObjectName = "FineageStudioListener";

    static StudioListener _singleton;

    public static void EnsureBootstrapHost(GameObject host)
    {
        if (host == null)
            throw new ArgumentNullException(nameof(host), "StudioListenerLifecycle.EnsureBootstrapHost requires a persistent host GameObject.");

        StudioListener listener = ResolveSingleton();
        EnsureRootDdol(listener.transform);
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
        EnsureRootDdol(listener.transform);
        EnsureFollower(listener.gameObject).Bind(camera);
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

        GameObject listenerObject = CreateDedicatedListenerObject();
        _singleton = listenerObject.AddComponent<StudioListener>();
        return _singleton;
    }

    static GameObject CreateDedicatedListenerObject()
    {
        GameObject listenerObject = new GameObject(ListenerObjectName);
        if (Application.isPlaying)
            UnityEngine.Object.DontDestroyOnLoad(listenerObject);
        listenerObject.AddComponent<ListenerCameraFollower>();
        return listenerObject;
    }

    static StudioListener EnsureOnDedicatedObject(StudioListener existing)
    {
        if (IsDedicatedRoot(existing))
        {
            _singleton = existing;
            return existing;
        }

        GameObject listenerObject = CreateDedicatedListenerObject();
        StudioListener moved = listenerObject.AddComponent<StudioListener>();
        DestroyListenerUnityObject(existing);
        _singleton = moved;
        return moved;
    }

    static bool IsDedicatedRoot(StudioListener listener)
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
            UnityEngine.Object.DontDestroyOnLoad(listenerTransform.gameObject);
    }

    /// <summary>EditMode tests: destroy dedicated listener roots and clear cached singleton.</summary>
    public static void ResetForEditModeTests()
    {
        _singleton = null;
        GameObject dedicated = GameObject.Find(ListenerObjectName);
        if (dedicated != null)
            UnityEngine.Object.DestroyImmediate(dedicated);
    }

    static ListenerCameraFollower EnsureFollower(GameObject listenerObject)
    {
        ListenerCameraFollower follower = listenerObject.GetComponent<ListenerCameraFollower>();
        if (follower == null)
            follower = listenerObject.AddComponent<ListenerCameraFollower>();
        return follower;
    }

    static void PurgeDuplicates(StudioListener keep)
    {
        StudioListener[] all = UnityEngine.Object.FindObjectsByType<StudioListener>(
            FindObjectsInactive.Include,
            FindObjectsSortMode.None);
        for (int i = 0; i < all.Length; i++)
        {
            StudioListener other = all[i];
            if (other == null || other == keep)
                continue;
            other.enabled = false;
            DestroyListenerUnityObject(other);
        }
    }

    static void DestroyListenerUnityObject(UnityEngine.Object target)
    {
        if (target == null)
            return;
        if (Application.isPlaying)
            UnityEngine.Object.Destroy(target);
        else
            UnityEngine.Object.DestroyImmediate(target);
    }
}