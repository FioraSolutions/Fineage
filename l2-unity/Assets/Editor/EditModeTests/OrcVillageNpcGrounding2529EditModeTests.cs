using System.Collections.Generic;
using System.IO;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

/// <summary>
/// #2529: Orc Village NPC vertical grounding on raised plaza platforms (Orc_signalfire) and general
/// multi-layer walkable decks — Newbie Guide (30602), Adventure Guildsman (31784), Broadcasting Tower (31031).
/// </summary>
public sealed class OrcVillageNpcGrounding2529EditModeTests
{
    const string OrcVillageStaticMeshesPath = "Assets/Resources/Data/Maps/18_14/StaticMeshes.prefab";
    const string CrystalPrefab =
        "Data/Animations/LineageNPCs/castle_aden_controltower_jewel_m00/castle_aden_controltower_jewel_m00";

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

    static Npcgrp NpcgrpRow(int npcId)
    {
        string path = Path.Combine(Application.streamingAssetsPath, "Data/Meta/Npcgrp_Classic.txt");
        string key = "npc_id=" + npcId + "\t";
        foreach (string line in File.ReadAllLines(path))
        {
            if (!line.Contains(key))
                continue;
            var grp = new Npcgrp { NpcId = npcId };
            foreach (string field in line.Split('\t'))
            {
                if (field.StartsWith("class_name="))
                    grp.ClassName = DatUtils.CleanupString(field.Substring("class_name=".Length));
                else if (field.StartsWith("collision_height="))
                    grp.CollisionHeight = float.Parse(
                        field.Substring("collision_height=".Length),
                        System.Globalization.CultureInfo.InvariantCulture) / L2WorldUnits.UuPerMeter;
            }

            return grp;
        }

        Assert.Fail("npcgrp row " + npcId + " missing");
        return null;
    }

    [Test]
    public void Orc_Newbie_Guide_and_Adventure_Guildsman_stand_on_plaza_deck_above_terrain_not_sunk_underneath()
    {
        GameObject staticMeshesPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(OrcVillageStaticMeshesPath);
        Assert.IsNotNull(staticMeshesPrefab, "Missing " + OrcVillageStaticMeshesPath);
        Track(Object.Instantiate(staticMeshesPrefab));

        int terrainLayer = LayerMask.NameToLayer("Terrain");
        if (terrainLayer < 0)
            terrainLayer = 0;

        // Place terrain surface ~1.0 m below the Orc_signalfire deck (~-4.2 m), matching Orc Village plaza.
        Vector3 newbieL2 = new Vector3(-45032f, -113598f, -192f);
        Vector3 guildL2 = new Vector3(-44976f, -113696f, -192f);
        Vector3 newbieUnity = VectorUtils.ConvertPosToUnity(newbieL2);
        Vector3 guildUnity = VectorUtils.ConvertPosToUnity(guildL2);

        CreateWalkableSlab(
            "Test_OrcPlaza_Terrain",
            new Vector3(newbieUnity.x, -5.65f, newbieUnity.z),
            new Vector3(30f, 1f, 30f), // top face at y = -5.15 m
            terrainLayer);
        Physics.SyncTransforms();

        // Probe exact Orc_signalfire deck surface directly above each NPC spawn XZ.
        LayerMask walkable = WorldPlacement.CurrentWalkableMask;
        Assert.IsTrue(
            Physics.Raycast(new Vector3(newbieUnity.x, -2.5f, newbieUnity.z), Vector3.down, out RaycastHit newbieHit, 5f, walkable),
            "Expected Orc_signalfire walkable surface at Newbie Guide XZ");
        Assert.IsTrue(
            Physics.Raycast(new Vector3(guildUnity.x, -2.5f, guildUnity.z), Vector3.down, out RaycastHit guildHit, 5f, walkable),
            "Expected Orc_signalfire walkable surface at Adventure Guildsman XZ");

        // Verify both server Z (-3.66 m) and geodata-under-platform Z (-5.17 m, slightly below terrain) snap to the deck.
        Vector3[] newbieServerCandidates =
        {
            newbieUnity,
            new Vector3(newbieUnity.x, -5.17f, newbieUnity.z),
            new Vector3(newbieUnity.x, -4.75f, newbieUnity.z),
        };
        for (int i = 0; i < newbieServerCandidates.Length; i++)
        {
            Vector3 resolved = WorldPlacement.Resolve(WorldPlacement.PlacementKind.NpcSpawn, newbieServerCandidates[i]);
            Assert.AreEqual(
                newbieHit.point.y,
                resolved.y,
                0.05f,
                "Newbie Guide (30602) candidate #" + i + " must stand on Orc_signalfire deck, not sink to terrain");
        }

        Vector3 guildResolved = WorldPlacement.Resolve(WorldPlacement.PlacementKind.NpcSpawn, guildUnity);
        Assert.AreEqual(
            guildHit.point.y,
            guildResolved.y,
            0.05f,
            "Adventure Guildsman (31784) must stand on Orc_signalfire deck");

        // Also verify EntitySpawnShared.ReapplyGroundAfterActivate snaps an NPC spawned at geodata-under-deck height.
        GameObject npcGo = Track(new GameObject("Test_Orc_Newbie_Guide_30602"));
        var identity = new EntityIdentity
        {
            Id = 9925291,
            NpcId = 30602,
            Name = "Newbie Guide",
            EntityType = EntityType.NPC,
            Position = new Vector3(newbieUnity.x, -5.17f, newbieUnity.z),
        };
        identity.SetServerPosition(identity.Position);
        npcGo.transform.position = identity.Position;

        EntitySpawnShared.ReapplyGroundAfterActivate(npcGo, identity);
        Assert.AreEqual(
            newbieHit.point.y,
            npcGo.transform.position.y,
            0.05f,
            "ReapplyGroundAfterActivate must lift Newbie Guide onto Orc_signalfire deck");
    }

    [Test]
    public void Broadcasting_Tower_31031_grounds_on_walkable_deck_with_visual_bottom_at_root()
    {
        int terrainLayer = LayerMask.NameToLayer("Terrain");
        if (terrainLayer < 0)
            terrainLayer = 0;

        Vector3 towerUnity = VectorUtils.ConvertPosToUnity(new Vector3(-44032f, -114000f, -236f));
        CreateWalkableSlab(
            "Test_Tower_Ground",
            new Vector3(towerUnity.x, towerUnity.y - 0.5f, towerUnity.z),
            new Vector3(10f, 1f, 10f), // top face at towerUnity.y
            terrainLayer);
        Physics.SyncTransforms();

        Vector3 snapped = WorldPlacement.Resolve(WorldPlacement.PlacementKind.NpcSpawn, towerUnity);
        Assert.AreEqual(towerUnity.y, snapped.y, 0.02f);

        GameObject prefab = Resources.Load<GameObject>(CrystalPrefab);
        Assert.IsNotNull(prefab, "Missing prefab " + CrystalPrefab);
        GameObject go = Track(Object.Instantiate(prefab, snapped, Quaternion.identity));

        Npcgrp grp = NpcgrpRow(31031);
        EntitySpawnShared.ApplyNpcCollisionVisualScale(go, grp);
        EntitySpawnShared.ApplyNpcClassDrawScale(go, grp);

        Assert.IsTrue(NpcSpawnVisualGrounding.TryApply(go, out float lift));
        Assert.Greater(lift, 0.5f, "DrawScale=3 Broadcasting Tower crystal needs visual lift from center pivot");
        Assert.AreEqual(snapped.y, go.transform.position.y, 0.001f, "Visual grounding must keep root on walkable deck");
        Assert.IsTrue(NpcSpawnVisualGrounding.TryMeasureRendererBottomClearance(go.transform, out float clearance));
        Assert.GreaterOrEqual(clearance, PawnFeetProfile.MinFootBoneClearanceMeters);
        Assert.LessOrEqual(clearance, PawnFeetProfile.MaxFootBoneClearanceMeters);
    }

    [Test]
    public void Npc_spawn_on_lower_floor_under_upper_story_stays_on_lower_floor()
    {
        int brushLayer = LayerMask.NameToLayer("Brush");
        if (brushLayer < 0)
            brushLayer = 0;

        // Distinct isolated XZ away from 18_14.
        float x = 5000f;
        float z = 5000f;
        CreateWalkableSlab("Test_LowerStory", new Vector3(x, 9.5f, z), new Vector3(10f, 1f, 10f), brushLayer); // top = 10.0
        CreateWalkableSlab("Test_UpperStory", new Vector3(x, 12.5f, z), new Vector3(10f, 1f, 10f), brushLayer); // top = 13.0
        Physics.SyncTransforms();

        Vector3 resolved = WorldPlacement.Resolve(
            WorldPlacement.PlacementKind.NpcSpawn,
            new Vector3(x, 10.15f, z));
        Assert.AreEqual(10.0f, resolved.y, 0.02f, "Lower-story NPC must not be teleported onto a 2nd floor 3 m above");
    }
}
