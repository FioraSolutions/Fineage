using UnityEngine;

/// <summary>
/// Read-only Unity fake-null check for static *PacketServices getters (#2825).
/// Getters must not assign through this helper.
/// </summary>
public static class UnityStaticRef
{
    public static T Alive<T>(T value) where T : class =>
        value is Object o ? (o != null ? value : null) : value;
}