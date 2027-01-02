using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.TestTools;

/// <summary>
/// Refs #3185: Elven Village walkability / obstacle avoidance — shipped <c>21_19</c> colliders,
/// geodata import errors, and PathFinder routing (synthetic grid at tile origin).
/// </summary>
public sealed class ElvenVillageGeodataWalk3185EditModeTests
{
    const string TileId = "21_19";
    const string BrushesPath = "Assets/Resources/Data/Maps/21_19/Brushes.prefab";
    const string StaticMeshesPath = "Assets/Resources/Data/Maps/21_19/StaticMeshes.prefab";
    const string ElfTreeMeshName = "Oren_tree_S.Elf_Colors.Oren_elf_tree07";

    static readonly Vector3 KendellSpawnL2 = new Vector3(47595f, 51569f, -2996f);

    readonly List<GameObject> _tearDown = new List<GameObject>();
    GameObject _sceneRoot;

    [TearDown]
    public void TearDown()
    {
        if (_sceneRoot != null)
            UnityEngine.Object.DestroyImmediate(_sceneRoot);
        for (int i = _tearDown.Count - 1; i >= 0; i--)
        {
            if (_tearDown[i] != null)
                UnityEngine.Object.DestroyImmediate(_tearDown[i]);
        }

        _tearDown.Clear();
        LocalPathWaypointQueue.Clear();
    }

    [Test]
    public void StreamingAssets_21_19_geodata_zip_not_shipped_requires_mac_bake()
    {
        string path = Path.Combine(Application.streamingAssetsPath, "Data/Maps/Geodata", TileId + ".geodata");
        Assert.IsFalse(
            File.Exists(path),
            TileId + ".geodata is not in StreamingAssets; export via GeodataGenerator on Mac for full client geodata pathfinding on this tile.");
    }

    [Test]
    public void GeodataImporter_logs_when_21_19_zip_missing()
    {
        Vector3 origin = GeodataImporter.LoadMapOrigin(TileId, 0.5f);
        Node[,,] imported = null;
        var importer = new GeodataImporter(
            TileId,
            0.5f,
            4,
            origin,
            nodes => imported = nodes);
        LogAssert.Expect(LogType.Error, new System.Text.RegularExpressions.Regex(
            @"\[Geodata\].*21_19.*geodata"));
        importer.ImportGeodata();
        Assert.IsNull(imported);
    }

    [Test]
    public void Kendell_retail_xz_has_walkable_hits_with_shipped_21_19_physics()
    {
        InstantiateTilePhysics();
        Vector3 kendell = VectorUtils.ConvertPosToUnity(KendellSpawnL2);
        var ys = new List<float>();
        WorldPlacement.ProbeWalkableYs(kendell, ys);
        Assert.Greater(ys.Count, 0, "walk probe must find plaza/terrain shells at Kendell spawn");
        Assert.LessOrEqual(Mathf.Abs(ys[0] - kendell.y), 1.2f,
            "nearest walkable Y should be near retail spawn height, not a distant deck");
    }

    [Test]
    public void Elf_tree_crown_move_ray_reaches_walkable_not_foliage_only_shell()
    {
        GameObject prefabRoot = AssetDatabase.LoadAssetAtPath<GameObject>(StaticMeshesPath);
        Assert.IsNotNull(prefabRoot, StaticMeshesPath);
        Assert.IsTrue(
            TryPickBakedTreeActor(prefabRoot.transform, ElfTreeMeshName, out Transform treeInPrefab),
            "no " + ElfTreeMeshName + " in " + StaticMeshesPath);

        var tree = UnityEngine.Object.Instantiate(treeInPrefab.gameObject);
        _tearDown.Add(tree);
        tree.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);

        MeshFilter mf = tree.GetComponent<MeshFilter>();
        MeshCollider treeMc = tree.GetComponent<MeshCollider>();
        Assert.IsNotNull(mf);
        Assert.IsNotNull(mf.sharedMesh);
        Assert.IsNotNull(treeMc);
        Assert.IsNotNull(treeMc.sharedMesh);
        Assert.AreNotSame(mf.sharedMesh, treeMc.sharedMesh,
            "elf tree must use solid-subset collider mesh, not full render mesh (#2309 / #3185)");

        _sceneRoot = new GameObject("elven_foliage_walk_root");
        int groundLayer = LayerMask.NameToLayer("Brush");
        if (groundLayer < 0)
            groundLayer = LayerMask.NameToLayer("Terrain");
        Bounds treeWorld = TransformBounds(tree.transform, mf.sharedMesh.bounds);
        var ground = GameObject.CreatePrimitive(PrimitiveType.Cube);
        ground.transform.SetParent(_sceneRoot.transform, false);
        ground.transform.localScale = new Vector3(80f, 0.5f, 80f);
        ground.transform.position = new Vector3(treeWorld.center.x, treeWorld.min.y - 0.75f, treeWorld.center.z);
        ground.layer = groundLayer;
        Collider groundCol = ground.GetComponent<Collider>();

        tree.transform.SetParent(_sceneRoot.transform, true);
        Physics.SyncTransforms();

        Vector3 crown = new Vector3(treeWorld.center.x, treeWorld.max.y - 0.2f, treeWorld.center.z);
        Ray crownRay = new Ray(crown + Vector3.up * 12f, Vector3.down);
        LayerMask moveMask = ~LayerMask.GetMask("EntityClick");
        Assert.IsTrue(
            Physics.Raycast(crownRay, out RaycastHit hit, 30f, moveMask),
            "move ray through elf tree canopy must reach walkable ground");
        Assert.AreSame(groundCol, hit.collider,
            "canopy move ray must not stop on full foliage render mesh collider");
    }

    [Test]
    public void PathFinder_routes_around_blocked_node_near_21_19_tile_origin()
    {
        const float nodeSize = 0.5f;
        Vector3 origin = GeodataImporter.LoadMapOrigin(TileId, nodeSize);
        var geodataGo = new GameObject("ElvenVillage3185Geodata");
        _tearDown.Add(geodataGo);
        Geodata geodata = geodataGo.AddComponent<Geodata>();
        InstallSyntheticGrid(geodata, TileId, origin, gridXZ: 11, wallColumnX: 5, nodeSize);

        Geodata previous = GeodataPacketServices.Geodata;
        try
        {
            GeodataPacketServices.Bind(geodata: geodata);

            Vector3 startWorld = origin + new Vector3(0.5f, 0f, 0.5f);
            Vector3 endWorld = origin + new Vector3(10f * nodeSize, 0f, 10f * nodeSize);
            Assert.IsTrue(geodata.TryGetNodeAt(startWorld, out Node startNode, exactElevation: false));
            Assert.IsTrue(geodata.TryGetNodeAt(endWorld, out Node endNode, exactElevation: false));

            var pathFinder = new PathFinder(startNode, endNode, null, nodeSize, maximumLoopCount: 500);
            List<Node> path = pathFinder.SearchByClosest(startNode, endNode);
            Assert.That(path, Is.Not.Null);
            Assert.That(path.Count, Is.GreaterThan(2));
            foreach (Node step in path)
            {
                int x = (int)step.nodeIndex.x;
                int z = (int)step.nodeIndex.z;
                bool blockedCell = x == 5 && z >= 3 && z <= 7;
                Assert.That(blockedCell, Is.False, "Path crossed blocked geodata near " + TileId + " origin at " + step.nodeIndex);
            }
        }
        finally
        {
            GeodataPacketServices.Bind(geodata: previous);
        }
    }

    static void InstallSyntheticGrid(
        Geodata geodata,
        string mapId,
        Vector3 mapOrigin,
        int gridXZ,
        int wallColumnX,
        float nodeSize)
    {
        var mapsOrigin = new Dictionary<string, Vector3> { { mapId, mapOrigin } };
        var cube = new Node[gridXZ, 1, gridXZ];

        for (int x = 0; x < gridXZ; x++)
        {
            for (int z = 0; z < gridXZ; z++)
            {
                bool blocked = x == wallColumnX && z >= 3 && z <= 7;
                if (blocked)
                    continue;

                var index = new Vector3(x, 0f, z);
                var world = mapOrigin + index * nodeSize;
                cube[x, 0, z] = new Node(index, world, nodeSize);
            }
        }

        var geodataMap = new Dictionary<string, Node[,,]> { { mapId, cube } };
        SetPrivateField(geodata, "_nodeSize", nodeSize);
        SetPrivateField(geodata, "_mapSize", 100f);
        SetPrivateField(geodata, "_maximumLayerCount", 1);
        SetPrivateField(geodata, "_maximumElevationError", 5f);
        SetPrivateField(geodata, "_mapsOrigin", mapsOrigin);
        SetPrivateField(geodata, "_geodata", geodataMap);
        SetPrivateField(geodata, "_loaded", true);
        SetPrivateField(geodata, "_obstacleMask", (LayerMask)0);
    }

    void InstantiateTilePhysics()
    {
        GameObject brushes = AssetDatabase.LoadAssetAtPath<GameObject>(BrushesPath);
        GameObject staticMeshes = AssetDatabase.LoadAssetAtPath<GameObject>(StaticMeshesPath);
        Assert.IsNotNull(brushes, BrushesPath);
        Assert.IsNotNull(staticMeshes, StaticMeshesPath);
        _tearDown.Add(UnityEngine.Object.Instantiate(brushes));
        _tearDown.Add(UnityEngine.Object.Instantiate(staticMeshes));
        Physics.SyncTransforms();
    }

    static bool TryPickBakedTreeActor(Transform prefabRoot, string actorName, out Transform tree)
    {
        tree = null;
        foreach (Transform t in prefabRoot.GetComponentsInChildren<Transform>(true))
        {
            if (t.name != actorName)
                continue;
            var mc = t.GetComponent<MeshCollider>();
            var mf = t.GetComponent<MeshFilter>();
            if (mc == null || mf == null || mc.sharedMesh == null || mf.sharedMesh == null)
                continue;
            tree = t;
            return true;
        }

        return false;
    }

    static Bounds TransformBounds(Transform t, Bounds local)
    {
        Vector3 c = local.center;
        Vector3 e = local.extents;
        Bounds world = default;
        bool any = false;
        for (int xi = -1; xi <= 1; xi += 2)
        {
            for (int yi = -1; yi <= 1; yi += 2)
            {
                for (int zi = -1; zi <= 1; zi += 2)
                {
                    Vector3 corner = t.TransformPoint(c + Vector3.Scale(e, new Vector3(xi, yi, zi)));
                    if (!any)
                    {
                        world = new Bounds(corner, Vector3.zero);
                        any = true;
                    }
                    else
                        world.Encapsulate(corner);
                }
            }
        }

        return world;
    }

    static void SetPrivateField(object target, string fieldName, object value)
    {
        FieldInfo field = target.GetType().GetField(fieldName, BindingFlags.Instance | BindingFlags.NonPublic);
        Assert.That(field, Is.Not.Null, "Missing field " + fieldName + " on " + target.GetType().Name);
        field.SetValue(target, value);
    }
}