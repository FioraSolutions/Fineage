using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Shared walk-pawn grounding: mesh snap, server-authority Y replication, last-valid height,
/// multi-deck pick, and flying/swimming exemptions (#3118, #3180).
/// </summary>
public static class PawnGroundingAuthority
{
    public enum GroundingWirePolicy
    {
        /// <summary>User authority: server packet Y wins when it matches a nearby walk deck (#3180).</summary>
        ServerHeightWins,

        /// <summary>NPC locomotion: stay on the pawn's anchored deck when wire targets another story (#3118).</summary>
        DeckAnchorWins,
    }

    static readonly Dictionary<int, string> _mismatchLoggedTileByObject = new Dictionary<int, string>(64);
    static readonly List<float> _probeYs = new List<float>(32);

    public static bool ExemptFromWalkGroundClamp(Entity entity)
    {
        if (entity == null)
            return false;
        if (entity.BodyType == EntityBodyType.Flying)
            return true;
        EntityIdentity id = entity.Identity;
        if (id == null)
            return false;
        if (id.ServerReportsFlying)
            return true;
        if (id.InsideZone == 1 || id.InsideZone == 2)
            return true;
        return false;
    }

    public static Vector3 ReplicateGroundedServerPosition(Vector3 wireUnity, Vector3 groundedRootUnity)
    {
        return new Vector3(wireUnity.x, groundedRootUnity.y, wireUnity.z);
    }

    public readonly struct GroundResolveResult
    {
        public readonly Vector3 Root;
        public readonly bool WalkableFound;
        public readonly Vector3 ReplicatedServer;

        public GroundResolveResult(Vector3 root, bool walkableFound, Vector3 replicatedServer)
        {
            Root = root;
            WalkableFound = walkableFound;
            ReplicatedServer = replicatedServer;
        }
    }

    /// <summary>
    /// Resolve a grounded root from a wire packet at server XZ. Y policy depends on
    /// <paramref name="policy"/>; on miss holds <paramref name="holdRootY"/> when no walk mesh is loaded.
    /// </summary>
    public static GroundResolveResult ResolveWalkRoot(
        EntityIdentity identity,
        Vector3 wireUnity,
        float holdRootY,
        Entity entity = null,
        LayerMask? groundMask = null,
        GroundingWirePolicy policy = GroundingWirePolicy.DeckAnchorWins)
    {
        if (identity == null)
            return new GroundResolveResult(wireUnity, false, wireUnity);

        if (entity != null && ExemptFromWalkGroundClamp(entity))
            return new GroundResolveResult(wireUnity, false, wireUnity);

        if (identity.ServerReportsFlying || identity.InsideZone == 1 || identity.InsideZone == 2)
            return new GroundResolveResult(wireUnity, false, wireUnity);

        WorldPlacement.ProbeWalkableYs(wireUnity, _probeYs);

        float rootY = holdRootY;
        bool found = false;

        if (_probeYs.Count == 0)
        {
            Vector3 held = new Vector3(wireUnity.x, holdRootY, wireUnity.z);
            Vector3 replicated = ReplicateGroundedServerPosition(wireUnity, held);
            return new GroundResolveResult(held, false, replicated);
        }

        if (policy == GroundingWirePolicy.ServerHeightWins)
        {
            if (WorldGrounding.TryPick(wireUnity.y, _probeYs, out float serverDeck))
            {
                rootY = serverDeck;
                found = true;
            }
            else if (identity.HasLastValidGroundY)
            {
                if (WorldGrounding.TryPick(identity.LastValidGroundY, _probeYs, out float deckFromMemory))
                {
                    rootY = deckFromMemory;
                    found = true;
                }
                else
                {
                    rootY = identity.LastValidGroundY;
                }
            }
        }
        else
        {
            float anchorY = identity.HasLastValidGroundY ? identity.LastValidGroundY : holdRootY;
            if (WorldGrounding.TryPick(anchorY, _probeYs, out float withinTol))
            {
                rootY = withinTol;
                found = true;
            }
            else if (WorldGrounding.TryGetNearestWalkableY(anchorY, _probeYs, out float nearest)
                     && nearest > anchorY + 0.02f)
            {
                // #3118: lift onto a walk deck when TryPick misses (spawn resnap / large wire error).
                // Never pull downward via nearest — that buried Cedric's hall NPCs on terrain under the
                // SI_Fighter floor when TryPick was out of tolerance (#2171).
                rootY = nearest;
                found = true;
            }
        }

        Vector3 root = new Vector3(wireUnity.x, rootY, wireUnity.z);
        if (found)
            identity.NoteLastValidGroundY(rootY);

        Vector3 replicatedServer = ReplicateGroundedServerPosition(wireUnity, root);
        return new GroundResolveResult(root, found, replicatedServer);
    }

    /// <summary>
    /// Packet locomotion only: spawn resnap may correct large server Y without logging (#3118).
    /// </summary>
    public static void MaybeLogWireGroundMismatch(
        EntityIdentity identity,
        Vector3 wireUnity,
        Vector3 groundedRoot,
        bool walkableFound)
    {
        if (!walkableFound || identity == null)
            return;
        if (Mathf.Abs(wireUnity.y - groundedRoot.y) <= WorldGrounding.SnapToleranceMeters)
            return;
        LogWireGroundMismatchOnce(identity, wireUnity, groundedRoot.y, true);
    }

    /// <summary>
    /// Server authority pose for user pawns: ground Y only, keep wire XZ, apply through the shared CC-safe pose helper.
    /// </summary>
    public static GroundResolveResult ApplyAuthorityGroundedPose(
        Entity entity,
        Vector3 wireUnity,
        Quaternion rotation)
    {
        if (entity == null || entity.Identity == null)
            return new GroundResolveResult(wireUnity, false, wireUnity);

        if (ExemptFromWalkGroundClamp(entity))
        {
            entity.Identity.SetServerPosition(wireUnity);
            entity.Identity.Position = wireUnity;
            ApplyGroundedPose(entity.gameObject, wireUnity, rotation);
            return new GroundResolveResult(wireUnity, false, wireUnity);
        }

        GroundResolveResult resolved = ResolveWalkRoot(
            entity.Identity,
            wireUnity,
            entity.transform.position.y,
            entity,
            null,
            GroundingWirePolicy.ServerHeightWins);
        entity.Identity.SetServerPosition(resolved.ReplicatedServer);
        entity.Identity.Position = resolved.Root;
        ApplyGroundedPose(entity.gameObject, resolved.Root, rotation);
        return resolved;
    }

    /// <summary>Single entry for disabling CharacterController, moving the root, and syncing physics.</summary>
    public static void ApplyGroundedPose(GameObject go, Vector3 position, Quaternion rotation)
    {
        WorldPlacement.ApplyPose(go, position, rotation);
    }

    /// <summary>
    /// While the local hero stands on a walk mesh, refresh <see cref="EntityIdentity.LastValidGroundY"/> for stairs/slopes.
    /// </summary>
    public static void NoteWalkRootIfOnSolidGround(Entity entity, Vector3 rootUnity)
    {
        if (entity == null || entity.Identity == null || ExemptFromWalkGroundClamp(entity))
            return;

        if (!WorldPlacement.HasFloorWithin(rootUnity, WorldGrounding.SnapToleranceMeters))
            return;

        WorldPlacement.ProbeWalkableYs(rootUnity, _probeYs);
        if (WorldGrounding.TryPick(rootUnity.y, _probeYs, out float deckY))
            entity.Identity.NoteLastValidGroundY(deckY);
    }

    /// <summary>
    /// Packet snap for NPC-style pawns: ground the root, replicate Y into server authority, apply pose.
    /// </summary>
    public static bool TryApplyPacketGrounding(Entity entity, Vector3 wireUnity, out Vector3 groundedRoot)
    {
        groundedRoot = wireUnity;
        if (entity == null || entity.Identity == null || entity is PlayerEntity)
            return false;

        if (ExemptFromWalkGroundClamp(entity))
        {
            entity.Identity.SetServerPosition(wireUnity);
            entity.Identity.Position = wireUnity;
            groundedRoot = wireUnity;
            return true;
        }

        GroundResolveResult resolved = ResolveWalkRoot(
            entity.Identity,
            wireUnity,
            entity.transform.position.y,
            entity,
            null,
            GroundingWirePolicy.DeckAnchorWins);
        groundedRoot = resolved.Root;
        entity.Identity.SetServerPosition(resolved.ReplicatedServer);
        entity.Identity.Position = resolved.Root;
        MaybeLogWireGroundMismatch(entity.Identity, wireUnity, resolved.Root, resolved.WalkableFound);
        return resolved.WalkableFound;
    }

    public static Vector3 KeepOnWalkGround(Entity entity, Vector3 feet)
    {
        if (entity == null || entity.Identity == null)
            return feet;
        if (ExemptFromWalkGroundClamp(entity))
            return feet;

        float anchorY = entity.Identity.GroundHeightAuthority(feet.y);
        Vector3 stood = WorldPlacement.KeepOnBrushForPawn(feet, anchorY);
        if (Mathf.Abs(stood.y - feet.y) > 0.001f)
            entity.Identity.NoteLastValidGroundY(stood.y);
        return stood;
    }

    public static float LocomotionGroundReferenceY(Entity entity, float currentRootY)
    {
        if (entity == null || entity.Identity == null)
            return currentRootY;
        if (ExemptFromWalkGroundClamp(entity))
            return entity.Identity.ServerPosition.y;
        entity.Identity.RememberServerPosition();
        return entity.Identity.GroundHeightAuthority(currentRootY);
    }

    static void LogWireGroundMismatchOnce(EntityIdentity identity, Vector3 wireUnity, float groundedY, bool found)
    {
        if (identity == null || !found)
            return;
        Vector3 l2 = VectorUtils.ConvertPosUnityToL2j(wireUnity);
        string tile = VectorUtils.GetSwMapName(l2);
        if (_mismatchLoggedTileByObject.TryGetValue(identity.Id, out string logged) && logged == tile)
            return;
        _mismatchLoggedTileByObject[identity.Id] = tile;
        Debug.LogError(
            "[PawnGrounding] wire Y diverged from walk mesh (>"
            + WorldGrounding.SnapToleranceMeters.ToString("F1")
            + " m) objectId=" + identity.Id
            + " npcId=" + identity.NpcId
            + " name='" + identity.Name + "'"
            + " tile=" + tile
            + " wireY=" + wireUnity.y.ToString("F3")
            + " groundedY=" + groundedY.ToString("F3"));
    }

    public static void ForgetMismatchLog(int objectId)
    {
        _mismatchLoggedTileByObject.Remove(objectId);
    }
}