using System;
using System.Collections.Generic;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;

/// <summary>#3185 client Phase 1: local path prediction wiring, waypoint queue, geodata obstacle avoidance.</summary>
public sealed class PathFinderPhase13185EditModeTests
{
    const string SyntheticMapId = "elven_pathfinder_test";
    const float NodeSize = 1f;

    GameObject _geodataGo;
    Geodata _geodata;
    Geodata _previousBindGeodata;
    PathFinderFactory _previousBindPathFinder;

    [SetUp]
    public void SetUp()
    {
        _previousBindGeodata = GeodataPacketServices.Geodata;
        _previousBindPathFinder = GeodataPacketServices.PathFinder;
        _geodataGo = new GameObject("PathFinder3185Geodata");
        _geodata = _geodataGo.AddComponent<Geodata>();
        InstallSyntheticGrid(_geodata, SyntheticMapId, gridXZ: 9, wallColumnX: 4);
        GeodataPacketServices.Bind(geodata: _geodata);
    }

    [TearDown]
    public void TearDown()
    {
        GeodataPacketServices.Bind(geodata: _previousBindGeodata, pathFinder: _previousBindPathFinder);
        if (_geodataGo != null)
            UnityEngine.Object.DestroyImmediate(_geodataGo);
        LocalPathWaypointQueue.Clear();
    }

    [Test]
    public void PathFinderController_exposes_injected_construct_for_PathFinderFactory()
    {
        MethodInfo construct = typeof(PathFinderController).GetMethod(
            "Construct",
            BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
        Assert.That(construct, Is.Not.Null);
        ParameterInfo[] parameters = construct.GetParameters();
        Assert.That(parameters.Length, Is.EqualTo(1));
        Assert.That(parameters[0].ParameterType, Is.EqualTo(typeof(PathFinderFactory)));
        Assert.That(construct.GetCustomAttribute<VContainer.InjectAttribute>(), Is.Not.Null);
    }

    [Test]
    public void GameLifetimeScope_world_registers_PathFinderFactory_component()
    {
        string source = System.IO.File.ReadAllText(
            Application.dataPath + "/Scripts/Di/GameLifetimeScope.World.cs");
        StringAssert.Contains("RegisterIfFound<PathFinderFactory>", source);
        StringAssert.Contains("RegisterIfFound<PathFinderController>", source);
    }

    [Test]
    public void LocalPathWaypointQueue_advances_segments_in_order()
    {
        LocalPathWaypointQueue.Begin(
            new[] { new Vector3(1f, 0f, 0f), new Vector3(2f, 0f, 0f), new Vector3(3f, 0f, 0f) },
            stopRange: 0.1f,
            runningGait: true);

        Assert.That(LocalPathWaypointQueue.TryCreateMovementTarget(out MovementTarget first), Is.True);
        Assert.That(first.GetTarget().x, Is.EqualTo(1f).Within(0.001f));

        Assert.That(LocalPathWaypointQueue.TryAdvanceAfterArrival(out MovementTarget second), Is.True);
        Assert.That(second.GetTarget().x, Is.EqualTo(2f).Within(0.001f));

        Assert.That(LocalPathWaypointQueue.TryAdvanceAfterArrival(out MovementTarget third), Is.True);
        Assert.That(third.GetTarget().x, Is.EqualTo(3f).Within(0.001f));

        Assert.That(LocalPathWaypointQueue.TryAdvanceAfterArrival(out _), Is.False);
        Assert.That(LocalPathWaypointQueue.HasPendingOrActive, Is.False);
    }

    [Test]
    public void PathFinder_routes_around_blocked_geodata_column()
    {
        Node start = _geodata.GetNodeAt(new Vector3(0.5f, 0.5f, 0.5f));
        Node end = _geodata.GetNodeAt(new Vector3(8.5f, 0.5f, 8.5f));
        var pathFinder = new PathFinder(start, end, null, NodeSize, maximumLoopCount: 500);
        List<Node> path = pathFinder.SearchByClosest(start, end);

        Assert.That(path, Is.Not.Null);
        Assert.That(path.Count, Is.GreaterThan(2));
        foreach (Node step in path)
        {
            int x = (int)step.nodeIndex.x;
            int z = (int)step.nodeIndex.z;
            bool blockedCell = x == 4 && z >= 2 && z <= 6;
            Assert.That(blockedCell, Is.False, "Path crossed blocked geodata at " + step.nodeIndex);
        }
    }

    static void InstallSyntheticGrid(Geodata geodata, string mapId, int gridXZ, int wallColumnX)
    {
        var mapOrigin = Vector3.zero;
        var mapsOrigin = new Dictionary<string, Vector3> { { mapId, mapOrigin } };
        var cube = new Node[gridXZ, 1, gridXZ];

        for (int x = 0; x < gridXZ; x++)
        {
            for (int z = 0; z < gridXZ; z++)
            {
                bool blocked = x == wallColumnX && z >= 2 && z <= 6;
                if (blocked)
                    continue;

                var index = new Vector3(x, 0f, z);
                var world = index * NodeSize;
                cube[x, 0, z] = new Node(index, world, NodeSize);
            }
        }

        var geodataMap = new Dictionary<string, Node[,,]> { { mapId, cube } };

        SetPrivateField(geodata, "_nodeSize", NodeSize);
        SetPrivateField(geodata, "_mapSize", 100f);
        SetPrivateField(geodata, "_maximumLayerCount", 1);
        SetPrivateField(geodata, "_maximumElevationError", 5f);
        SetPrivateField(geodata, "_mapsOrigin", mapsOrigin);
        SetPrivateField(geodata, "_geodata", geodataMap);
        SetPrivateField(geodata, "_loaded", true);
        SetPrivateField(geodata, "_obstacleMask", (LayerMask)0);
    }

    static void SetPrivateField(object target, string fieldName, object value)
    {
        FieldInfo field = target.GetType().GetField(fieldName, BindingFlags.Instance | BindingFlags.NonPublic);
        Assert.That(field, Is.Not.Null, "Missing field " + fieldName + " on " + target.GetType().Name);
        field.SetValue(target, value);
    }
}