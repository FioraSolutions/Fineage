using UnityEngine;

/// <summary>
/// Read-only Unity fake-null for **interface** or non-<see cref="Object"/> static fields (#2825).
/// Concrete <see cref="Object"/> subclasses already use Unity's overloaded <c>==</c> in getters.
/// </summary>
public static class UnityStaticRef
{
    public static T Alive<T>(T value) where T : class
    {
        if (value is Object unityObject)
            return unityObject != null ? value : null;
        return value;
    }
}