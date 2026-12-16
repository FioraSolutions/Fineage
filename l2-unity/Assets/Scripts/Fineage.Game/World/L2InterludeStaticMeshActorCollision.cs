using UnityEngine;

/// <summary>
/// UE2 StaticMeshActor collision flags from the tile t3d (defaults match Engine.uc
/// Actor + StaticMeshActor.uc). Set during Interlude static mesh placement; read by
/// collider bake and physics pick.
/// </summary>
public sealed class L2InterludeStaticMeshActorCollision : MonoBehaviour
{
    /// <summary>UE2 static mesh export name (Package.Group.Mesh), independent of the Unity object name.</summary>
    public string meshRef;

    public bool bCollideActors = true;
    public bool bBlockActors = true;
    public bool bBlockPlayers = true;
    public bool bBlockKarma = true;
    public bool bBlockZeroExtentTraces = true;

    /// <summary>True when this actor needs a <see cref="MeshCollider"/> for pawn / blocking traces.</summary>
    public bool WantsMeshCollider =>
        bCollideActors || bBlockActors || bBlockPlayers || bBlockKarma;

    public void CopyFrom(L2StaticMeshActorCollisionDefaults source)
    {
        bCollideActors = source.bCollideActors;
        bBlockActors = source.bBlockActors;
        bBlockPlayers = source.bBlockPlayers;
        bBlockKarma = source.bBlockKarma;
        bBlockZeroExtentTraces = source.bBlockZeroExtentTraces;
    }
}

/// <summary>Mutable snapshot of UE2 defaults + per-actor t3d overrides.</summary>
public struct L2StaticMeshActorCollisionDefaults
{
    public bool bCollideActors;
    public bool bBlockActors;
    public bool bBlockPlayers;
    public bool bBlockKarma;
    public bool bBlockZeroExtentTraces;

    public static L2StaticMeshActorCollisionDefaults StaticMeshActorDefaults() => new L2StaticMeshActorCollisionDefaults
    {
        bCollideActors = true,
        bBlockActors = true,
        bBlockPlayers = true,
        bBlockKarma = true,
        bBlockZeroExtentTraces = true,
    };
}