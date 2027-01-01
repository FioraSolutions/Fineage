using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>#2815: mixed-flag SMA layer/mask and physics matrix regression.</summary>
public sealed class L2MixedFlagStaticMeshColliderEditModeTests
{
    static readonly LayerMask TestClickThroughMask = 33577590;

    readonly List<GameObject> _tearDown = new List<GameObject>();

    [TearDown]
    public void TearDown()
    {
        for (int i = _tearDown.Count - 1; i >= 0; i--)
        {
            if (_tearDown[i] != null)
                Object.DestroyImmediate(_tearDown[i]);
        }

        _tearDown.Clear();
    }

    [Test]
    public void WorldPointerPick_mixed_flag_roles_integration()
    {
        GameObject root = NewRoot("mixed_pick");
        CreateSolid(root.transform, new Vector3(0f, -0.2f, 0f), new Vector3(20f, 0.4f, 20f), "Terrain");
        Entity mob = SpawnClickableEntity(new Vector3(0f, 0.5f, 8f), root);

        // Move-only pole between camera and mob: ground/entity clicks pass through, ground behind wins.
        CreateSolid(root.transform, new Vector3(0f, 2f, 4f), new Vector3(0.4f, 4f, 0.4f),
            L2InterludePhysicsLayers.StaticMeshMoveOnlyName);

        Ray throughPole = RayLookingAt(new Vector3(0f, 2f, -5f), new Vector3(0f, 0.5f, 8f));
        Physics.SyncTransforms();
        Assert.IsTrue(EntityPick.TryPick(throughPole, 200f, out Entity entity, out _), "EntityClick must reach mob through move-only");
        WorldPointerPick.Resolve(throughPole, 200f, TestClickThroughMask, null, null, null, out WorldPointerPick.Result moveOnlyPick);
        Assert.AreEqual(WorldPointerPick.Kind.Entity, moveOnlyPick.PickKind);

        // Click-only wall blocks entity selection but move ray reaches terrain behind.
        var root2 = NewRoot("mixed_click_wall");
        CreateSolid(root2.transform, new Vector3(0f, -0.2f, 0f), new Vector3(20f, 0.4f, 20f), "Terrain");
        Entity mob2 = SpawnClickableEntity(new Vector3(0f, 0.5f, 10f), root2);
        CreateSolid(root2.transform, new Vector3(0f, 2f, 5f), new Vector3(4f, 4f, 0.3f),
            L2InterludePhysicsLayers.StaticMeshClickOnlyName);
        Ray throughWall = RayLookingAt(new Vector3(0f, 2f, -4f), mob2.transform.position);
        Physics.SyncTransforms();
        WorldPointerPick.Resolve(throughWall, 200f, TestClickThroughMask, null, null, null, out WorldPointerPick.Result clickWallPick);
        Assert.AreNotEqual(WorldPointerPick.Kind.Entity, clickWallPick.PickKind);
        Assert.IsTrue(EntityPick.TryPickMove(throughWall, 200f, TestClickThroughMask, out _), "move/ground ray passes click-only to terrain");
    }

    [Test]
    public void CharacterController_blocked_by_move_only_not_click_only()
    {
        GameObject root = NewRoot("cc_mixed");
        CreateSolid(root.transform, new Vector3(0f, -0.5f, 0f), new Vector3(10f, 1f, 10f), "Terrain");
        CreateSolid(root.transform, new Vector3(2f, 1f, 0f), new Vector3(0.4f, 2f, 2f),
            L2InterludePhysicsLayers.StaticMeshMoveOnlyName);
        CreateSolid(root.transform, new Vector3(-2f, 1f, 0f), new Vector3(0.4f, 2f, 2f),
            L2InterludePhysicsLayers.StaticMeshClickOnlyName);

        var player = new GameObject("player_cc");
        player.transform.position = new Vector3(0f, 1f, 0f);
        player.layer = LayerMask.NameToLayer("Player");
        var cc = player.AddComponent<CharacterController>();
        cc.radius = 0.35f;
        cc.height = 1.8f;
        _tearDown.Add(player);

        Physics.SyncTransforms();
        CollisionFlags blocked = cc.Move(new Vector3(1.5f, 0f, 0f));
        Assert.AreNotEqual(CollisionFlags.None, blocked & CollisionFlags.Sides, "CharacterController must hit move-only shell");

        cc.transform.position = new Vector3(0f, 1f, 0f);
        Physics.SyncTransforms();
        CollisionFlags throughClick = cc.Move(new Vector3(-1.5f, 0f, 0f));
        Assert.AreEqual(CollisionFlags.None, throughClick & CollisionFlags.Sides, "CharacterController passes through click-only shell");
    }

    [Test]
    public void Grounding_ray_hits_move_only_not_click_only()
    {
        GameObject root = NewRoot("ground_mixed");
        CreateSolid(root.transform, new Vector3(0f, 1f, 0f), new Vector3(4f, 0.2f, 4f),
            L2InterludePhysicsLayers.StaticMeshClickOnlyName);
        CreateSolid(root.transform, new Vector3(0f, 0f, 0f), new Vector3(4f, 0.2f, 4f),
            L2InterludePhysicsLayers.StaticMeshMoveOnlyName);
        Physics.SyncTransforms();

        LayerMask ground = L2InterludePhysicsLayers.TryGetGroundContactMask();
        Assert.IsTrue(Physics.Raycast(new Vector3(0f, 3f, 0f), Vector3.down, out RaycastHit hit, 10f, ground));
        Assert.AreEqual(L2InterludePhysicsLayers.StaticMeshMoveOnlyName, LayerMask.LayerToName(hit.collider.gameObject.layer));
    }

    [Test]
    public void Main_camera_and_lights_culling_masks_include_mixed_flag_layers()
    {
        int moveBit = L2InterludePhysicsLayers.Bit(L2InterludePhysicsLayers.StaticMeshMoveOnlyName);
        int clickBit = L2InterludePhysicsLayers.Bit(L2InterludePhysicsLayers.StaticMeshClickOnlyName);
        Assert.AreNotEqual(0, moveBit | clickBit);

        Scene scene = EditorSceneManager.OpenScene("Assets/Resources/Scenes/Game.unity", OpenSceneMode.Additive);
        try
        {
            Camera main = Object.FindObjectsByType<Camera>(FindObjectsInactive.Exclude, FindObjectsSortMode.None)
                .FirstOrDefault(c => c.gameObject.name == "Main Camera");
            Assert.IsNotNull(main, "Game.unity Main Camera");
            Assert.AreNotEqual(0, main.cullingMask & moveBit);
            Assert.AreNotEqual(0, main.cullingMask & clickBit);

            Light[] lights = Object.FindObjectsByType<Light>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
            Assert.Greater(lights.Length, 0, "Game scene lights");
            foreach (Light light in lights)
            {
                Assert.AreNotEqual(0, light.cullingMask & moveBit, light.gameObject.name);
                Assert.AreNotEqual(0, light.cullingMask & clickBit, light.gameObject.name);
            }
        }
        finally
        {
            EditorSceneManager.CloseScene(scene, true);
        }
    }

    [Test]
    public void Physics_matrix_click_only_does_not_collide_with_player_or_entity()
    {
        int clickOnly = LayerMask.NameToLayer(L2InterludePhysicsLayers.StaticMeshClickOnlyName);
        int moveOnly = LayerMask.NameToLayer(L2InterludePhysicsLayers.StaticMeshMoveOnlyName);
        int player = LayerMask.NameToLayer("Player");
        int entity = LayerMask.NameToLayer("Entity");
        int solid = LayerMask.NameToLayer(L2InterludePhysicsLayers.StaticMeshSolidName);
        Assert.GreaterOrEqual(clickOnly, 0);
        Assert.GreaterOrEqual(moveOnly, 0);

        Assert.IsTrue(Physics.GetIgnoreLayerCollision(clickOnly, player));
        Assert.IsTrue(Physics.GetIgnoreLayerCollision(clickOnly, entity));
        Assert.IsFalse(Physics.GetIgnoreLayerCollision(moveOnly, player));
        Assert.IsFalse(Physics.GetIgnoreLayerCollision(solid, player));
    }

    GameObject NewRoot(string name)
    {
        var root = new GameObject(name);
        _tearDown.Add(root);
        return root;
    }

    static Ray RayLookingAt(Vector3 from, Vector3 to)
    {
        Vector3 dir = to - from;
        return new Ray(from, dir.normalized);
    }

    static Collider CreateSolid(Transform parent, Vector3 position, Vector3 size, string layerName)
    {
        var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
        go.transform.SetParent(parent, false);
        go.transform.position = position;
        go.transform.localScale = size;
        int layer = LayerMask.NameToLayer(layerName);
        Assert.GreaterOrEqual(layer, 0, "missing layer " + layerName);
        go.layer = layer;
        return go.GetComponent<Collider>();
    }

    Entity SpawnClickableEntity(Vector3 position, GameObject parent)
    {
        var go = new GameObject("click_entity");
        go.transform.SetParent(parent.transform, false);
        go.transform.position = position;
        var entity = go.AddComponent<MonsterEntity>();
        EntitySpawnShared.EnsureEntityClickArea(go);
        _tearDown.Add(go);
        return entity;
    }
}