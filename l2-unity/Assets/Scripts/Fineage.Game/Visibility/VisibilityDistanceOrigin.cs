using UnityEngine;

/// <summary>
/// #2459: origin for pawn / deco draw-distance and fade tests. The original client measures view distance from the
/// player pawn, not from the third-person camera (zooming the camera out must not hide mobs or grass).
/// <see cref="VisibilityManager"/> publishes the local player position every frame; without a player the camera is used.
/// </summary>
public static class VisibilityDistanceOrigin
{
    static bool _hasPlayer;
    static Vector3 _player;

    public static void PublishPlayer(bool hasPlayer, Vector3 playerPosition)
    {
        _hasPlayer = hasPlayer;
        _player = playerPosition;
    }

    public static Vector3 Resolve(Vector3 cameraPosition) => _hasPlayer ? _player : cameraPosition;

    /// <summary>Player pawn when published (#2459); otherwise the main camera position.</summary>
    public static bool TryGetDrawDistanceOrigin(out Vector3 origin)
    {
        if (_hasPlayer)
        {
            origin = _player;
            return true;
        }

        Camera cam = Camera.main;
        if (cam != null)
        {
            origin = cam.transform.position;
            return true;
        }

        origin = default;
        return false;
    }
}
