using System;
using System.Collections.Generic;
using UnityEngine;

[Flags]
public enum L2StaticMeshActorCollisionFlagMask : byte
{
    None = 0,
    CollideActors = 1 << 0,
    BlockActors = 1 << 1,
    BlockPlayers = 1 << 2,
    BlockZeroExtentTraces = 1 << 3,
    BlockNonZeroExtentTraces = 1 << 4,
    AllRequired = CollideActors | BlockActors | BlockPlayers | BlockZeroExtentTraces | BlockNonZeroExtentTraces,
}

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
    public bool bBlockNonZeroExtentTraces = true;

    public bool BlocksMovement =>
        bCollideActors && bBlockNonZeroExtentTraces && (bBlockActors || bBlockPlayers);

    public bool BlocksZeroExtentClick =>
        bCollideActors && bBlockZeroExtentTraces;

    /// <summary>True when this actor needs a <see cref="MeshCollider"/> for pawn / blocking traces.</summary>
    public bool WantsMeshCollider =>
        BlocksMovement || BlocksZeroExtentClick;

    public void CopyFrom(L2StaticMeshActorCollisionDefaults source)
    {
        bCollideActors = source.bCollideActors;
        bBlockActors = source.bBlockActors;
        bBlockPlayers = source.bBlockPlayers;
        bBlockKarma = source.bBlockKarma;
        bBlockZeroExtentTraces = source.bBlockZeroExtentTraces;
        bBlockNonZeroExtentTraces = source.bBlockNonZeroExtentTraces;
    }

    public L2StaticMeshActorCollisionDefaults ToDefaultsSnapshot() => new L2StaticMeshActorCollisionDefaults
    {
        bCollideActors = bCollideActors,
        bBlockActors = bBlockActors,
        bBlockPlayers = bBlockPlayers,
        bBlockKarma = bBlockKarma,
        bBlockZeroExtentTraces = bBlockZeroExtentTraces,
        bBlockNonZeroExtentTraces = bBlockNonZeroExtentTraces,
        parsedFlagsMask = L2StaticMeshActorCollisionFlagMask.AllRequired,
    };
}

/// <summary>Mutable snapshot of UE2 actor collision flags parsed from t3d.</summary>
public struct L2StaticMeshActorCollisionDefaults
{
    public bool bCollideActors;
    public bool bBlockActors;
    public bool bBlockPlayers;
    public bool bBlockKarma;
    public bool bBlockZeroExtentTraces;
    public bool bBlockNonZeroExtentTraces;
    public L2StaticMeshActorCollisionFlagMask parsedFlagsMask;

    public bool HasAllRequiredFlags =>
        (parsedFlagsMask & L2StaticMeshActorCollisionFlagMask.AllRequired) == L2StaticMeshActorCollisionFlagMask.AllRequired;

    public string MissingRequiredFlagsDescription()
    {
        var missing = new List<string>(5);
        if ((parsedFlagsMask & L2StaticMeshActorCollisionFlagMask.CollideActors) == 0)
            missing.Add("bCollideActors");
        if ((parsedFlagsMask & L2StaticMeshActorCollisionFlagMask.BlockActors) == 0)
            missing.Add("bBlockActors");
        if ((parsedFlagsMask & L2StaticMeshActorCollisionFlagMask.BlockPlayers) == 0)
            missing.Add("bBlockPlayers");
        if ((parsedFlagsMask & L2StaticMeshActorCollisionFlagMask.BlockZeroExtentTraces) == 0)
            missing.Add("bBlockZeroExtentTraces");
        if ((parsedFlagsMask & L2StaticMeshActorCollisionFlagMask.BlockNonZeroExtentTraces) == 0)
            missing.Add("bBlockNonZeroExtentTraces");
        return string.Join(", ", missing);
    }

    public static L2StaticMeshActorCollisionDefaults StaticMeshActorDefaults() => new L2StaticMeshActorCollisionDefaults
    {
        bCollideActors = true,
        bBlockActors = true,
        bBlockPlayers = true,
        bBlockKarma = true,
        bBlockZeroExtentTraces = true,
        bBlockNonZeroExtentTraces = true,
        parsedFlagsMask = L2StaticMeshActorCollisionFlagMask.AllRequired,
    };

    public static L2StaticMeshActorCollisionDefaults EmptyForParsing() => new L2StaticMeshActorCollisionDefaults
    {
        bCollideActors = false,
        bBlockActors = false,
        bBlockPlayers = false,
        bBlockKarma = true,
        bBlockZeroExtentTraces = false,
        bBlockNonZeroExtentTraces = false,
        parsedFlagsMask = L2StaticMeshActorCollisionFlagMask.None,
    };
}
