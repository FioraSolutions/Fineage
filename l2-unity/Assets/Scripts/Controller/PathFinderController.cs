using System;
using System.Collections.Generic;
using UnityEngine;
using VContainer;

public partial class PathFinderController : MonoBehaviour
{
    const float DefaultStopRangeMeters = 0.1f;

    [SerializeField] private bool _simplifyPath = true;
    [SerializeField] private bool _debugPathFinder;

    PathFinderFactory _pathFinderFactory;

    private static PathFinderController _instance;
    [Obsolete("Use [Inject] / GeodataPacketServices instead")]
    public static PathFinderController Instance => _instance;

    [Inject]
    public void Construct(PathFinderFactory pathFinderFactory)
    {
        _pathFinderFactory = pathFinderFactory;
    }

    PathFinderFactory ResolveFactory()
    {
        if ((_pathFinderFactory as UnityEngine.Object) != null)
            return _pathFinderFactory;
        return GeodataPacketServices.PathFinder;
    }

    /// <summary>
    /// Client-only prediction: pathfind on geodata and queue local waypoints; server still gets the click destination.
    /// </summary>
    public void BeginLocalPredictedMove(Vector3 originUnity, Vector3 destinationUnity, bool runningGait, int localMoveSerial)
    {
        Geodata geodata = GeodataPacketServices.Geodata;
        if (geodata == null)
        {
            Debug.LogError("[PathFinderController] GeodataPacketServices.Geodata is missing; cannot pathfind local click prediction.");
            return;
        }

        PathFinderFactory factory = ResolveFactory();
        if (factory == null)
        {
            Debug.LogError("[PathFinderController] PathFinderFactory is missing; cannot pathfind local click prediction.");
            return;
        }

        if (!geodata.TryGetNodeAt(originUnity, out Node startNode, exactElevation: false))
        {
            Debug.LogError("[PathFinderController] No geodata node at local move origin " + originUnity + ".");
            return;
        }

        if (!geodata.TryGetNodeAt(destinationUnity, out Node targetNode, exactElevation: false))
        {
            Debug.LogError("[PathFinderController] No geodata node at click destination " + destinationUnity + ".");
            return;
        }

        factory.RequestPathfind(startNode, targetNode, path => OnPathfindComplete(path, destinationUnity, runningGait, localMoveSerial));
    }

    void OnPathfindComplete(List<Node> path, Vector3 destinationUnity, bool runningGait, int localMoveSerial)
    {
        if (!LocalMovementReconcile.LocalMovePredictionStillPending(localMoveSerial))
            return;

        if (LocalMovementReconcile.IsLocalPlayerMovementBlocked())
            return;

        var waypointCenters = BuildWaypointCenters(path, destinationUnity);
        LocalPathWaypointQueue.Begin(waypointCenters, DefaultStopRangeMeters, runningGait);

        PlayerController player = ControllerPacketServices.Player;
        if (player == null)
            return;

        if (LocalPathWaypointQueue.TryCreateMovementTarget(out MovementTarget segment))
            player.MoveToPoint(segment);
    }

    List<Vector3> BuildWaypointCenters(List<Node> path, Vector3 destinationUnity)
    {
        var result = new List<Vector3>();
        if (path == null || path.Count == 0)
            return result;

        List<Node> route = _simplifyPath ? PathFinder.SmoothPath(path) : path;
        if (route == null || route.Count == 0)
            return result;

        for (int i = 0; i < route.Count; i++)
        {
            if (route[i] == null)
                continue;
            result.Add(route[i].center);
        }

        if (result.Count == 0)
            Debug.LogError("[PathFinderController] Pathfind returned nodes but no waypoint centers for destination " + destinationUnity + ".");

        return result;
    }
}