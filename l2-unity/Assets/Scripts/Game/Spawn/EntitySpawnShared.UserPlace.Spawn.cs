using System.Collections;
using UnityEngine;

public static partial class EntitySpawnShared
{
    static readonly System.Collections.Generic.HashSet<int> _awaitingUserGroundSnap =
        new System.Collections.Generic.HashSet<int>();

    /// <summary>
    /// Hero and remote CharInfo spawn: collision on appearance, optional retail CC bind, root placement, local feet
    /// settle when the hero is simulated, and a FixedUpdate await when walk mesh is not in physics yet.
    /// </summary>
    public static bool PlaceUserPawnForSpawn(
        GameObject go,
        EntityIdentity identity,
        CharacterRaceAnimation race,
        Appearance appearance,
        int classId,
        int sex,
        Vector3 serverUnityPos,
        Quaternion rotation,
        bool localSimulatedCharacterController)
    {
        if (go == null || identity == null || appearance == null)
            return false;

        PlayerPawnCollisionApply.Ensure(appearance, classId, sex);
        SanitizeCharacterControllerStepOffset(go);

        if (localSimulatedCharacterController)
        {
            CharacterController cc = go.GetComponent<CharacterController>();
            if (cc == null)
                cc = go.AddComponent<CharacterController>();
            PlayerPawnCollisionApply.BindCharacterController(go, appearance);
            cc.enabled = true;
        }

        bool grounded = PlaceUserPawnAtServer(go, identity, race, serverUnityPos, rotation);

        if (localSimulatedCharacterController)
            SettleLocalUserPawnFeet(go, identity);

        if (!grounded)
            EnsureAwaitUserGroundSnap(go, identity, race, appearance, classId, sex, localSimulatedCharacterController);

        return grounded;
    }

    /// <summary>
    /// Lifts the local hero when the retail capsule was clipped into the walk mesh (same rule as
    /// <see cref="PlayerController"/> move recovery).
    /// </summary>
    public static void SettleLocalUserPawnFeet(GameObject go, EntityIdentity identity)
    {
        if (go == null || identity == null)
            return;

        if (!WorldPlacement.TryLiftOutOfFloor(go.transform.position, out float deck))
            return;

        Vector3 p = go.transform.position;
        p.y = deck;
        WorldPlacement.ApplyPose(go, p, go.transform.rotation);
        identity.Position = p;
        L2OverheadAnchor.Invalidate(identity.Id);
    }

    static void EnsureAwaitUserGroundSnap(
        GameObject go,
        EntityIdentity identity,
        CharacterRaceAnimation race,
        Appearance appearance,
        int classId,
        int sex,
        bool localSimulatedCharacterController)
    {
        if (identity == null || !_awaitingUserGroundSnap.Add(identity.Id))
            return;

        MonoBehaviour host = ResolveUserGroundSnapCoroutineHost(go);
        if (host == null)
        {
            _awaitingUserGroundSnap.Remove(identity.Id);
            return;
        }

        host.StartCoroutine(AwaitUserGroundSnap(
            go, identity, race, appearance, classId, sex, localSimulatedCharacterController));
    }

    /// <summary>
    /// Spawn calls <see cref="PlaceUserPawnForSpawn"/> before the pawn is active; only an active host can run the await coroutine.
    /// </summary>
    static MonoBehaviour ResolveUserGroundSnapCoroutineHost(GameObject go)
    {
        Entity entity = go != null ? go.GetComponent<Entity>() : null;
        if (entity != null && entity.isActiveAndEnabled)
            return entity;

        World world = WorldApplyPacketServices.GameWorld;
        if (world != null && world.isActiveAndEnabled)
            return world;

        return null;
    }

    static IEnumerator AwaitUserGroundSnap(
        GameObject go,
        EntityIdentity identity,
        CharacterRaceAnimation race,
        Appearance appearance,
        int classId,
        int sex,
        bool localSimulatedCharacterController)
    {
        int id = identity != null ? identity.Id : 0;
        try
        {
            while (go != null && identity != null)
            {
                yield return new WaitForFixedUpdate();
                if (ShouldCancelUserGroundAwait(go, identity, localSimulatedCharacterController))
                    yield break;
                if (!_pendingUserGround.ContainsKey(identity.Id))
                    yield break;

                if (localSimulatedCharacterController)
                {
                    PlayerPawnCollisionApply.Ensure(appearance, classId, sex);
                    PlayerPawnCollisionApply.BindCharacterController(go, appearance);
                    CharacterController cc = go.GetComponent<CharacterController>();
                    if (cc != null && !cc.enabled)
                        cc.enabled = true;
                }

                Vector3 reference = new Vector3(
                    go.transform.position.x, identity.ServerPosition.y, go.transform.position.z);
                if (!PlaceUserPawn(go, identity, race, reference, go.transform.rotation))
                    continue;

                if (localSimulatedCharacterController)
                    SettleLocalUserPawnFeet(go, identity);
                yield break;
            }
        }
        finally
        {
            if (id != 0)
                _awaitingUserGroundSnap.Remove(id);
        }
    }

    static bool ShouldCancelUserGroundAwait(GameObject go, EntityIdentity identity, bool localSimulated)
    {
        if (go == null || identity == null)
            return true;
        if (!localSimulated)
            return false;

        PlayerController controller = go.GetComponent<PlayerController>();
        return controller != null && controller.RunningToDestination;
    }
}