using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public static partial class EntitySpawnShared
{
    static readonly HashSet<int> _awaitingItemGround = new HashSet<int>();

    /// <summary>
    /// Snap to walkable mesh within server-Y tolerance.
    /// Returns false when no walkable surface is present yet (caller may await tile).
    /// Never snap against a phantom floor — that buries pawns when the tile is missing.
    /// </summary>
    static bool TryApplyGroundSnap(GameObject go, EntityIdentity identity)
    {
        if (go == null || identity == null)
            return false;
        if (identity.EntityType == EntityType.User || identity.EntityType == EntityType.Player)
        {
            Debug.LogError("[EntitySpawnShared] user pawn id=" + identity.Id + " '" + identity.Name
                + "' went through the NPC feet settle; users are placed only by PlaceUserPawn");
            return false;
        }
        if (PetSummonRise.IsRising(go))
            return false;

        identity.RememberServerPosition();
        Vector3 from = go.transform.position;
        // Current XY + original server Y.
        Vector3 reference = new Vector3(from.x, identity.ServerPosition.y, from.z);
        if (!WorldPlacement.TryResolveMeshY(reference, null, out float meshY))
            return false;

        Vector3 snapped = new Vector3(reference.x, meshY, reference.z);
        identity.NoteLastValidGroundY(snapped.y);
        Vector3 wire = new Vector3(reference.x, identity.ServerPosition.y, reference.z);
        identity.SetServerPosition(NpcPawnGroundingAuthority.ReplicateGroundedServerPosition(wire, snapped));
        identity.Position = snapped;
        WorldPlacement.ApplyPose(go, snapped, identity.Heading);

        L2OverheadAnchor.Invalidate(identity.Id);
        return true;
    }

    public static void ApplyGroundedTransform(GameObject go, Vector3 position, Quaternion rotation)
    {
        WorldPlacement.ApplyPose(go, position, rotation);
    }

    public static void SanitizeCharacterControllerStepOffset(GameObject root)
    {
        if (root == null)
            return;

        CharacterController[] controllers = root.GetComponentsInChildren<CharacterController>(true);
        for (int i = 0; i < controllers.Length; i++)
        {
            CharacterController cc = controllers[i];
            if (cc == null)
                continue;
            if (cc.radius <= 0f)
                cc.radius = 0.1f;
            if (cc.height < cc.radius * 2f)
                cc.height = cc.radius * 2f;
            // Unity: stepOffset <= height + 2*radius; keep well inside to avoid the warning on scaled rigs.
            float maxStep = Mathf.Max(0f, Mathf.Min(cc.height * 0.5f, cc.height + cc.radius * 2f - 0.01f));
            if (cc.stepOffset > maxStep)
                cc.stepOffset = maxStep;
        }
    }

    public static void ReapplyGroundForItem(ItemEntity item)
    {
        if (item == null || item.Identity == null)
            return;

        if (TryResnapGroundItem(item))
        {
            _awaitingItemGround.Remove(item.Identity.Id);
            return;
        }

        EnsureAwaitItemGround(item);
    }

    static bool TryResnapGroundItem(ItemEntity item)
    {
        if (item == null || item.Identity == null)
            return false;

        Vector3 from = item.transform.position;
        Vector3 reference = new Vector3(from.x, item.Identity.ServerPosition.y, from.z);
        bool floorPresent = WorldPlacement.HasAnyWalkableHit(reference)
            || WorldPlacement.TryResolveGeodataY(reference, out _);
        if (!floorPresent)
            return false;

        var ctx = new WorldPlacement.PlacementFailContext(item.Identity.Id, item.ItemId);
        Vector3 snapped = WorldPlacement.Resolve(
            WorldPlacement.PlacementKind.ItemDrop,
            reference,
            null,
            ctx);
        if ((snapped - from).sqrMagnitude < 0.0001f)
            return true;

        item.Identity.Position = snapped;
        item.transform.position = snapped;
        return true;
    }

    static void EnsureAwaitItemGround(ItemEntity item)
    {
        if (item == null || item.Identity == null)
            return;
        if (!_awaitingItemGround.Add(item.Identity.Id))
            return;

        MonoBehaviour host = WorldApplyPacketServices.GameWorld;
        if (host == null)
        {
            _awaitingItemGround.Remove(item.Identity.Id);
            return;
        }

        host.StartCoroutine(AwaitItemGroundSnap(item));
    }

    static IEnumerator AwaitItemGroundSnap(ItemEntity item)
    {
        int id = item != null && item.Identity != null ? item.Identity.Id : 0;
        try
        {
            while (item != null && item.Identity != null)
            {
                yield return new WaitForFixedUpdate();
                if (item == null || item.Identity == null)
                    yield break;
                if (TryResnapGroundItem(item))
                    yield break;
            }
        }
        finally
        {
            if (id != 0)
                _awaitingItemGround.Remove(id);
        }
    }

    public static void DisableLegacyPositionSync(GameObject root)
    {
        if (root == null)
            return;

        NetworkTransformReceive receive = root.GetComponent<NetworkTransformReceive>();
        if (receive != null)
            receive.enabled = false;
    }
}
