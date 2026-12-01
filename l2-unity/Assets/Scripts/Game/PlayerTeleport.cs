using System.Collections;
using UnityEngine;

public class PlayerTeleport : MonoBehaviour
{
    private Vector3 _teleportPosition;
    private Vector3 _serverPosition;
    private bool _isTeleporting;
    Coroutine _resnap;

    void Update()
    {
        if (!_isTeleporting)
            return;

        _isTeleporting = false;
        ApplyTeleportPose(_teleportPosition);
        if (_resnap != null)
            StopCoroutine(_resnap);
        _resnap = StartCoroutine(ResnapAfterTerrainLoads());
    }

    public void TeleportTo(Vector3 teleportPosition)
    {
        _serverPosition = teleportPosition;
        _teleportPosition = WorldPlacement.Resolve(
            WorldPlacement.PlacementKind.PlayerTeleport,
            teleportPosition);
        _isTeleporting = true;
        // Death/rebirth leave pitch/roll on the root; village restart must stand upright.
        Vector3 eulers = transform.eulerAngles;
        transform.rotation = Quaternion.Euler(0f, eulers.y, 0f);
    }

    /// <summary>World position after ground snap (set when <see cref="TeleportTo"/> runs).</summary>
    public Vector3 LastTeleportPosition => _teleportPosition;

    void ApplyTeleportPose(Vector3 position)
    {
        Vector3 eulers = transform.eulerAngles;
        Quaternion upright = Quaternion.Euler(0f, eulers.y, 0f);
        WorldPlacement.ApplyPose(gameObject, position, upright);
    }

    /// <summary>
    /// Village/gate teleports often land before destination tile colliders join physics.
    /// Wait FixedUpdate until a walkable hit appears at the server XY, then snap (or keep
    /// server Y when mesh exists but is outside snap tolerance). No wall-clock delays.
    /// </summary>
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
                    ApplyTeleportPose(snapped);
                    _teleportPosition = snapped;
                }
                yield break;
            }

            // Mesh present but outside SnapTolerance — server Y stays authority.
            if (WorldPlacement.HasAnyWalkableHit(reference))
                yield break;

            yield return new WaitForFixedUpdate();
        }
    }
}
