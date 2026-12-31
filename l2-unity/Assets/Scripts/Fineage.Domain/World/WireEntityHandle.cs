using System;

/// <summary>
/// Zone-authoritative entity identity: network <see cref="ObjectId"/> plus the server's
/// <see cref="WireGeneration"/>. Distinct from <see cref="EntityHandle"/>, which tags a local animation
/// pool instance and increments on every <c>RegisterController</c> for the same object id.
/// </summary>
public readonly struct WireEntityHandle : IEquatable<WireEntityHandle>
{
    public readonly int ObjectId;
    /// <summary>Server-assigned generation for this object id life (never client-incremented).</summary>
    public readonly uint WireGeneration;
    /// <summary>Client pool bind ordinal for this wire generation (bumps on each world registration).</summary>
    public readonly ushort LocalInstance;

    public WireEntityHandle(int objectId, uint wireGeneration, ushort localInstance)
    {
        ObjectId = objectId;
        WireGeneration = wireGeneration;
        LocalInstance = localInstance;
    }

    public bool Equals(WireEntityHandle other) =>
        ObjectId == other.ObjectId
        && WireGeneration == other.WireGeneration
        && LocalInstance == other.LocalInstance;

    public override bool Equals(object obj) => obj is WireEntityHandle other && Equals(other);

    public override int GetHashCode()
    {
        unchecked
        {
            int hash = ObjectId;
            hash = (hash * 397) ^ (int)WireGeneration;
            hash = (hash * 397) ^ LocalInstance;
            return hash;
        }
    }

    public override string ToString() =>
        "objectId=" + ObjectId + " wireGen=" + WireGeneration + " localInst=" + LocalInstance;
}