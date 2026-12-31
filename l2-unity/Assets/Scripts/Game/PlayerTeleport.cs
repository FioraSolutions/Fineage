using System.Collections;
using UnityEngine;

public class PlayerTeleport : MonoBehaviour
{
    private Vector3 _teleportPosition;
    private Vector3 _serverPosition;
    Coroutine _resnap;

    /// <summary>Resolve grounded feet position and upright yaw (does not move the transform).</summary>
    public Vector3 ResolveGroundedTeleport(Vector3 teleportPosition)
    {
        CancelTerrainResnap();
        Entity entity = GetComponent<Entity>();
        if (entity != null && entity.Identity != null)
            entity.Identity.ClearLastValidGroundY();
        _serverPosition = teleportPosition;
        _teleportPosition = WorldPlacement.Resolve(
            WorldPlacement.PlacementKind.PlayerTeleport,
            teleportPosition);
        Vector3 eulers = transform.eulerAngles;
        transform.rotation = Quaternion.Euler(0f, eulers.y, 0f);
        return _teleportPosition;
    }

    /// <summary>Legacy entry; prefer <see cref="TeleportTransitionController"/> for local player.</summary>
    public void TeleportTo(Vector3 teleportPosition)
    {
        Vector3 grounded = ResolveGroundedTeleport(teleportPosition);
        ApplyImmediate(grounded);
        BeginTerrainResnap();
    }

    /// <summary>World position after ground snap.</summary>
    public Vector3 LastTeleportPosition => _teleportPosition;

    public void ApplyImmediate(Vector3 position)
    {
        Vector3 eulers = transform.eulerAngles;
        Quaternion upright = Quaternion.Euler(0f, eulers.y, 0f);
        ApplyTeleportPose(position, upright);
        _teleportPosition = position;
    }

    public void CancelTerrainResnap()
    {
        if (_resnap != null)
        {
            StopCoroutine(_resnap);
            _resnap = null;
        }
    }

    /// <summary>One-shot mesh Y resnap when destination colliders are present (before fade-in).</summary>
    public bool TryApplyTerrainResnapNow()
    {
        Vector3 from = transform.position;
        Vector3 reference = new Vector3(from.x, _serverPosition.y, from.z);
        if (WorldPlacement.TryResolveMeshY(reference, null, out float meshY))
        {
            Vector3 snapped = new Vector3(reference.x, meshY, reference.z);
            if ((snapped - from).sqrMagnitude >= 0.0001f)
                ApplyImmediate(snapped);
            return true;
        }

        return WorldPlacement.HasAnyWalkableHit(reference);
    }

    public void BeginTerrainResnap()
    {
        CancelTerrainResnap();
        _resnap = StartCoroutine(ResnapAfterTerrainLoads());
    }

    void ApplyTeleportPose(Vector3 position, Quaternion upright)
    {
        WorldPlacement.ApplyPose(gameObject, position, upright);
    }

    IEnumerator ResnapAfterTerrainLoads()
    {
        while (this != null)
        {
            Vector3 from = transform.position;
            Vector3 reference = new Vector3(from.x, _serverPosition.y, from.z);
            if (WorldPlacement.TryResolveMeshY(reference, null, out float meshY))
            {
                Vector3 snapped = new Vector3(reference.x, meshY, reference.z);
                if ((snapped - from).sqrMagnitude >= 0.0001f)
                {
                    ApplyTeleportPose(snapped, transform.rotation);
                    _teleportPosition = snapped;
                }
                yield break;
            }

            if (WorldPlacement.HasAnyWalkableHit(reference))
                yield break;

            yield return new WaitForFixedUpdate();
        }
    }
}