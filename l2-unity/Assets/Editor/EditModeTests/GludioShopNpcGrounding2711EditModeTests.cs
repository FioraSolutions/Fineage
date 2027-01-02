using System.Collections.Generic;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

/// <summary>
/// #2711: Gludio weapon/armor shop merchants (Sydnia 30321, Simplon 30253) must stand on the
/// shop floor at server spawn Z (-3107 UU), not on the counter collider overhead.
/// </summary>
public sealed class GludioShopNpcGrounding2711EditModeTests
{
    const string GludioStaticMeshesPath = "Assets/Resources/Data/Maps/19_21/StaticMeshes.prefab";
    const string GludioBrushesPath = "Assets/Resources/Data/Maps/19_21/Brushes.prefab";

    static readonly (int npcId, string name, Vector3 l2Pos)[] GludioMerchants =
    {
        (30253, "Simplon", new Vector3(-15132f, 123282f, -3107f)),
        (30321, "Sydnia", new Vector3(-15238f, 123282f, -3107f)),
    };

    readonly List<GameObject> _created = new List<GameObject>();

    [TearDown]
    public void TearDown()
    {
        for (int i = _created.Count - 1; i >= 0; i--)
        {
            if (_created[i] != null)
                Object.DestroyImmediate(_created[i]);
        }

        _created.Clear();
    }

    GameObject Track(GameObject go)
    {
        if (go != null)
            _created.Add(go);
        return go;
    }

    GameObject CreateWalkableSlab(string name, Vector3 center, Vector3 scale, int layer)
    {
        GameObject slab = Track(GameObject.CreatePrimitive(PrimitiveType.Cube));
        slab.name = name;
        slab.layer = layer;
        slab.transform.position = center;
        slab.transform.localScale = scale;
        return slab;
    }

    [Test]
    public void Simplon_and_Sydnia_server_spawn_z_matches_retail_shop_floor()
    {
        foreach ((int npcId, string name, Vector3 l2) in GludioMerchants)
        {
            float retailFloorY = l2.z * L2WorldUnits.UuToUnity;
            Assert.AreEqual(-3107f, l2.z, 0.001f, name + " spawn Z must stay on shop floor UU");
            Assert.AreEqual(-3107f * L2WorldUnits.UuToUnity, retailFloorY, 0.0001f, npcId + " unity Y");
        }
    }

    [Test]
    public void Synthetic_shop_floor_beats_counter_when_server_matches_floor()
    {
        float server = -3107f * L2WorldUnits.UuToUnity;
        float floor = server;
        float counter = server + 1.05f;
        var ys = new List<float> { floor, counter };
        Assert.AreEqual(floor, WorldGrounding.PickHeight(server, ys), 0.001f);
    }

    [Test]
    public void Synthetic_platform_npc_still_snaps_when_server_height_targets_elevated_deck()
    {
        float server = -4.57f;
        float terrain = -4.73f;
        float platform = -3.66f;
        Assert.AreEqual(platform, WorldGrounding.PickHeight(server, new List<float> { terrain, platform }), 0.001f);
    }

    [Test]
    public void Synthetic_upper_floor_npc_stays_on_upper_floor()
    {
        float server = 15f;
        float lower = 10f;
        float upper = 15.05f;
        Assert.AreEqual(upper, WorldGrounding.PickHeight(server, new List<float> { lower, upper }), 0.001f);
    }

    [Test]
    public void Synthetic_server_slightly_below_floor_snaps_down_not_onto_counter()
    {
        float floor = -3107f * L2WorldUnits.UuToUnity;
        float server = floor - 0.01f;
        float counter = floor + 1.05f;
        Assert.AreEqual(floor, WorldGrounding.PickHeight(server, new List<float> { floor, counter }), 0.001f);
    }

    [Test]
    public void Gludio_merchants_on_19_21_tile_stand_on_floor_not_counter_mesh()
    {
        GameObject brushesPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(GludioBrushesPath);
        GameObject staticMeshesPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(GludioStaticMeshesPath);
        Assert.IsNotNull(brushesPrefab, "Missing " + GludioBrushesPath);
        Assert.IsNotNull(staticMeshesPrefab, "Missing " + GludioStaticMeshesPath);
        Track(Object.Instantiate(brushesPrefab));
        Track(Object.Instantiate(staticMeshesPrefab));
        Physics.SyncTransforms();

        foreach ((int npcId, string name, Vector3 l2) in GludioMerchants)
        {
            Vector3 unity = VectorUtils.ConvertPosToUnity(l2);
            Assert.IsTrue(
                WorldPlacement.HasAnyWalkableHit(unity),
                name + " must have walkable geometry on 19_21 (Brushes + StaticMeshes)");

            var walkableYs = new List<float>();
            WorldPlacement.ProbeWalkableYs(unity, walkableYs);
            Assert.Greater(walkableYs.Count, 0, name + " walkable probe");

            Vector3 resolved = WorldPlacement.Resolve(WorldPlacement.PlacementKind.NpcSpawn, unity);
            float retailFloorY = unity.y;
            Assert.AreEqual(retailFloorY, resolved.y, 0.08f,
                npcId + " " + name + " must stay on shop floor at server Z, not counter mesh");

            float highestWalkable = float.NegativeInfinity;
            for (int i = 0; i < walkableYs.Count; i++)
            {
                if (walkableYs[i] > highestWalkable)
                    highestWalkable = walkableYs[i];
            }

            Assert.Greater(
                highestWalkable,
                retailFloorY + 0.4f,
                name + " probe must see an elevated walkable (counter) above the shop floor");
            Assert.Greater(
                Mathf.Abs(resolved.y - highestWalkable),
                0.4f,
                npcId + " " + name + " must not snap to the highest walkable (counter top)");
        }
    }

    /// <summary>
    /// Dry-run catalog: NPC profiles whose grounded height must stay stable after #2711 (shop-only fix).
    /// Gludio 30253/30321 are the only profiles whose pick height drops from counter → floor.
    /// </summary>
    [Test]
    public void Dry_run_regression_catalog_except_gludio_shop_stays_on_prior_decks()
    {
        Assert.AreEqual(-3.66f, WorldGrounding.PickHeight(-4.57f, new List<float> { -4.73f, -3.66f }), 0.001f);
        Assert.AreEqual(-3.66f, WorldGrounding.PickHeight(-4.57f, new List<float> { -4.55f, -3.66f }), 0.001f);
        Assert.AreEqual(-4.2871837615966797f,
            WorldGrounding.PickHeight(-192f * L2WorldUnits.UuToUnity, new List<float> { -5.15f, -4.2871837615966797f }),
            0.001f);
        Assert.AreEqual(-4.2871837615966797f,
            WorldGrounding.PickHeight(-5.12f, new List<float> { -5.15f, -4.2871837615966797f }), 0.001f);
        Assert.AreEqual(-59.69f, WorldGrounding.PickHeight(-59.96f, new List<float> { -59.69f, -58.97f }), 0.001f);
        Assert.AreEqual(19f, WorldGrounding.PickHeight(19.15f, new List<float> { 19f, 22f }), 0.001f);
        Assert.AreEqual(15.05f, WorldGrounding.PickHeight(15f, new List<float> { 10f, 15.05f }), 0.001f);

        float shopFloor = -3107f * L2WorldUnits.UuToUnity;
        float shopCounter = shopFloor + 1.05f;
        Assert.AreEqual(shopFloor, WorldGrounding.PickHeight(shopFloor, new List<float> { shopFloor, shopCounter }),
            0.001f);
    }
}