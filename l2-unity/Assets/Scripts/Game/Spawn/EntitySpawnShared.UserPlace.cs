using System.Collections.Generic;
using UnityEngine;

public static partial class EntitySpawnShared
{
    static readonly List<float> _userGroundProbe = new List<float>(16);

    /// <summary>User pawns (hero + remote) that have no walkable ground yet; value = already reported.</summary>
    static readonly Dictionary<int, bool> _pendingUserGround = new Dictionary<int, bool>();

    /// <summary>
    /// The one place a user pawn's root is set (hero spawn, remote spawn, CharInfo refresh, tile-ready resnap).
    /// Root = walk mesh within tolerance of <paramref name="referenceUnityPos"/> (+ the race's data offset). No gravity,
    /// no skinned-mesh bounds. Returns false (and keeps the pawn pending) when the tile has no walkable ground yet.
    /// </summary>
    public static bool PlaceUserPawn(
        GameObject go,
        EntityIdentity identity,
        CharacterRaceAnimation race,
        Vector3 referenceUnityPos,
        Quaternion rotation)
    {
        if (go == null || identity == null)
            return false;

        WorldPlacement.ProbeWalkableYs(referenceUnityPos, _userGroundProbe);
        PawnPlacement.Result placed = PawnPlacement.Resolve(
            referenceUnityPos, _userGroundProbe, PawnFeetProfile.RootAboveSole(race));
        if (!placed.Grounded
            && WorldGrounding.TryPickFloorBelow(referenceUnityPos.y, _userGroundProbe, out float deckBelow))
        {
            float rootAboveSole = PawnFeetProfile.RootAboveSole(race);
            placed = new PawnPlacement.Result(
                new Vector3(referenceUnityPos.x, deckBelow + rootAboveSole, referenceUnityPos.z),
                true,
                deckBelow);
        }
        WorldPlacement.ApplyPose(go, placed.Root, rotation);
        identity.Position = placed.Root;
        L2OverheadAnchor.Invalidate(identity.Id);

        if (placed.Grounded)
        {
            identity.NoteLastValidGroundY(placed.Root.y);
            _pendingUserGround.Remove(identity.Id);
            return true;
        }

        if (!_pendingUserGround.ContainsKey(identity.Id))
            _pendingUserGround[identity.Id] = false;
        return false;
    }

    /// <summary>
    /// Spawn / CharInfo placement for an already-parented pawn: the server position is the reference, and it is
    /// remembered as the replicated root so later re-resolves start from the server, not from a stale first spawn.
    /// </summary>
    public static bool PlaceUserPawnAtServer(
        GameObject go, EntityIdentity identity, CharacterRaceAnimation race, Vector3 serverUnityPos, Quaternion rotation)
    {
        if (identity != null)
        {
            identity.ClearLastValidGroundY();
            identity.SetServerPosition(serverUnityPos);
        }
        return PlaceUserPawn(go, identity, race, serverUnityPos, rotation);
    }

    /// <summary>
    /// Re-resolve a pawn that was waiting for ground (tile colliders joined) using its current XZ and its last
    /// replicated height. <paramref name="reportMissing"/> is true after a tile finished loading: a pawn still
    /// without ground then is an error naming the tile and coordinates, once per object.
    /// </summary>
    public static void ReapplyUserGround(Entity entity, bool reportMissing)
    {
        if (entity == null || entity.Identity == null)
            return;

        EntityIdentity identity = entity.Identity;
        if (!_pendingUserGround.TryGetValue(identity.Id, out bool reported))
        {
            // Already grounded on spawn: the ground under the hero may still change when the rest of the tile
            // joins physics (terrain first, BSP brushes after). Re-run the same placement rule at the current XZ
            // while the local hero is not moving, so spawn ends on the same floor the first move stands on.
            if (entity is PlayerEntity)
                RegroundIdleLocalPlayer(entity);
            return;
        }

        Vector3 reference = new Vector3(
            entity.transform.position.x, identity.ServerPosition.y, entity.transform.position.z);
        if (PlaceUserPawn(entity.gameObject, identity, entity.RaceId, reference, entity.transform.rotation))
            return;

        if (reportMissing && !reported)
        {
            _pendingUserGround[identity.Id] = true;
            Debug.LogError(PawnPlacement.DescribeMissingGround(identity.Id, identity.Name, reference));
        }
    }

    static void RegroundIdleLocalPlayer(Entity entity)
    {
        PlayerController controller = entity.GetComponent<PlayerController>();
        if (controller != null && controller.RunningToDestination)
            return;

        // Current position is the reference: it is where the hero stands now, on whatever ground was present at spawn.
        Vector3 reference = entity.transform.position;
        WorldPlacement.ProbeWalkableYs(reference, _userGroundProbe);
        if (!WorldGrounding.TryPick(reference.y, _userGroundProbe, out _))
            return;

        PlaceUserPawn(entity.gameObject, entity.Identity, entity.RaceId, reference, entity.transform.rotation);
    }

    public static void ForgetUserGround(int objectId)
    {
        _pendingUserGround.Remove(objectId);
        _awaitingUserGroundSnap.Remove(objectId);
    }
}
