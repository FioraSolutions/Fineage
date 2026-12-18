using UnityEngine;

/// <summary>
/// One StaticMeshActor whose mesh has <c>UStaticMesh.bUseBillBoard</c> (Interlude: the
/// <c>Default_Flame01</c> flame cards in braziers, fire pots and torches). Retail turns the actor so the
/// card faces the camera; without it the flat card is seen edge-on as a thin vertical strip from some
/// camera angles (#2450).
/// <para>
/// Cylindrical billboard: the actor keeps its vertical axis (world up) and yaws so the card normal
/// (mesh local Z, the flame card lies in the local XY plane) points at the camera. The authored yaw of
/// the placement is replaced, as a camera-facing billboard does. Added at tile load by
/// <see cref="L2StaticMeshBillboardSystem"/>, never by hand.
/// </para>
/// </summary>
[DisallowMultipleComponent]
public sealed class L2StaticMeshBillboard : MonoBehaviour
{
    /// <summary>Below this horizontal distance to the camera the facing is undefined; keep the last pose.</summary>
    public const float MinHorizontalDistance = 1e-4f;

    /// <summary>
    /// World rotation that turns the card normal (local +Z) toward <paramref name="cameraPosition"/>
    /// around world up. Returns false when the camera is directly above or below the actor.
    /// </summary>
    public static bool TryFacingRotation(Vector3 actorPosition, Vector3 cameraPosition, out Quaternion rotation)
    {
        Vector3 toCamera = cameraPosition - actorPosition;
        toCamera.y = 0f;
        if (toCamera.sqrMagnitude < MinHorizontalDistance * MinHorizontalDistance)
        {
            rotation = Quaternion.identity;
            return false;
        }
        rotation = Quaternion.LookRotation(toCamera, Vector3.up);
        return true;
    }

    /// <summary>Faces this actor toward <paramref name="camera"/>. Returns true when the pose changed.</summary>
    public bool FaceCamera(Camera camera)
    {
        if (camera == null)
            return false;
        if (!TryFacingRotation(transform.position, camera.transform.position, out Quaternion rotation))
            return false;
        if (transform.rotation == rotation)
            return false;
        transform.rotation = rotation;
        return true;
    }

    void OnEnable()
    {
        L2StaticMeshBillboardSystem.Register(this);
    }

    void OnDisable()
    {
        L2StaticMeshBillboardSystem.Unregister(this);
    }
}
