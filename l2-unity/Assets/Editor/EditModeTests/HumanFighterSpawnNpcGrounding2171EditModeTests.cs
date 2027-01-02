using System.Collections.Generic;
using System.Globalization;
using System.IO;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

/// <summary>
/// Refs #2171: Grand Master Roien (30008) and Newbie Helper (30009) on Talking Island tile 17_25
/// (Cedric's Training Hall / SI_Fighter) must stand on the hall walk mesh at retail server Z, with
/// feet aligned after the shared spawn grounding + visual sole path.
/// </summary>
public sealed class HumanFighterSpawnNpcGrounding2171EditModeTests
{
    const string TileId = "17_25";
    const string BrushesPath = "Assets/Resources/Data/Maps/17_25/Brushes.prefab";
    const string StaticMeshesPath = "Assets/Resources/Data/Maps/17_25/StaticMeshes.prefab";
    const string RoienPrefab =
        "Assets/Resources/Data/Animations/LineageNPCs/a_fighterguild_master_MHuman_m00/a_fighterguild_master_MHuman_m00.prefab";
    const string TeacherPrefab =
        "Assets/Resources/Data/Animations/LineageNPCs/a_fighterguild_teacher_MHuman_m00/a_fighterguild_teacher_MHuman_m00.prefab";

    static readonly (int npcId, string name, Vector3 l2Pos)[] HallNpcs =
    {
        // questname-e.tsv (Interlude): Grand Master Roien
        (30008, "Roien", new Vector3(-71384f, 258304f, -3109f)),
        // Retail Cedric's Training Hall spawn (Mobius CT0 / standard Interlude datapack)
        (30009, "Newbie Helper", new Vector3(-71504f, 258288f, -3109f)),
    };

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
    public void Retail_server_Z_on_17_25_resolves_to_walkable_hall_floor_not_sunk()
    {
        InstantiateTilePhysics();
        foreach ((int npcId, string name, Vector3 l2) in HallNpcs)
        {
            Vector3 retailUnity = VectorUtils.ConvertPosToUnity(l2);
            Assert.IsTrue(
                WorldPlacement.HasAnyWalkableHit(retailUnity),
                name + " (" + npcId + ") retail XZ must hit walkable geometry on " + TileId);

            var walkableYs = new List<float>();
            WorldPlacement.ProbeWalkableYs(retailUnity, walkableYs);
            Assert.Greater(walkableYs.Count, 0, name + " walkable probe");

            Vector3 resolved = WorldPlacement.Resolve(WorldPlacement.PlacementKind.NpcSpawn, retailUnity);
            Assert.LessOrEqual(
                Mathf.Abs(resolved.y - retailUnity.y),
                0.12f,
                npcId + " " + name + " NpcSpawn resolve must stay on hall floor near retail server Z");
            Assert.Greater(
                resolved.y,
                retailUnity.y - WorldGrounding.SnapToleranceMeters,
                name + " must not snap far below retail server Y into terrain under the hall");
        }
    }

    [Test]
    public void Hall_npcs_reapply_ground_and_visual_feet_within_sole_band()
    {
        InstantiateTilePhysics();
        foreach ((int npcId, string name, Vector3 l2) in HallNpcs)
        {
            Vector3 retailUnity = VectorUtils.ConvertPosToUnity(l2);
            Vector3 spawnPos = WorldPlacement.Resolve(WorldPlacement.PlacementKind.NpcSpawn, retailUnity);

            string prefabPath = npcId == 30008 ? RoienPrefab : TeacherPrefab;
            GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(prefabPath);
            Assert.IsNotNull(prefab, prefabPath);

            GameObject inst = Track(Object.Instantiate(prefab, spawnPos, Quaternion.identity));
            Npcgrp grp = LoadNpcgrpRow(npcId);
            EntitySpawnShared.ApplyNpcClassDrawScale(inst, grp);

            var identity = new EntityIdentity
            {
                Id = 902_171_000 + npcId,
                NpcId = npcId,
                Name = name,
                EntityType = EntityType.NPC,
                Position = spawnPos,
            };
            identity.SetServerPosition(retailUnity);
            inst.transform.position = spawnPos;

            EntitySpawnShared.ReapplyGroundAfterActivate(inst, identity);
            Assert.LessOrEqual(
                Mathf.Abs(inst.transform.position.y - spawnPos.y),
                0.12f,
                name + " ReapplyGroundAfterActivate must not bury root under hall floor");

            NpcEntity entity = inst.GetComponentInChildren<NpcEntity>(true);
            if (entity != null)
                entity.NpcData = new NpcData(new NpcName { Name = name }, grp);

            NetworkAnimationController controller = inst.GetComponentInChildren<NetworkAnimationController>(true);
            Assert.IsNotNull(controller, name + " prefab needs NetworkAnimationController");
            if (entity != null)
                NpcIdleAnimationBootstrap.Apply(controller, entity);

            float rootYBefore = inst.transform.position.y;
            Assert.IsTrue(
                NpcSpawnVisualGrounding.TryApply(inst, out float lift),
                name + " visual grounding must correct soles in Wait pose");
            NpcSpawnVisualGrounding.ReapplyAfterAnimation(inst);
            Physics.SyncTransforms();

            Assert.AreEqual(rootYBefore, inst.transform.position.y, 0.0001f,
                "visual grounding must not move the authoritative pawn root");
            Assert.GreaterOrEqual(lift, 0f, name + " lift");

            Assert.IsTrue(PawnPlacement.TryMeasureFootClearance(inst.transform, out float feet));
            Assert.GreaterOrEqual(feet, PawnFeetProfile.MinFootBoneClearanceMeters,
                name + " feet must sit on walk root");
            Assert.LessOrEqual(feet, PawnFeetProfile.MaxFootBoneClearanceMeters);
        }
    }

    [Test]
    public void Synthetic_geodata_under_hall_floor_steps_to_server_walk_deck_not_terrain()
    {
        // Server packet on hall floor; probes see terrain below and floor at server height (#2171 / #2529).
        float server = -3109f * L2WorldUnits.UuToUnity;
        float terrain = server - 1.85f;
        float hallFloor = server - 0.02f;
        float picked = WorldGrounding.PickHeight(server, new List<float> { terrain, hallFloor });
        Assert.AreEqual(hallFloor, picked, 0.001f);
    }

    GameObject Track(GameObject go)
    {
        if (go != null)
            _tearDown.Add(go);
        return go;
    }

    void InstantiateTilePhysics()
    {
        GameObject brushes = AssetDatabase.LoadAssetAtPath<GameObject>(BrushesPath);
        GameObject staticMeshes = AssetDatabase.LoadAssetAtPath<GameObject>(StaticMeshesPath);
        Assert.IsNotNull(brushes, BrushesPath);
        Assert.IsNotNull(staticMeshes, StaticMeshesPath);
        Track(Object.Instantiate(brushes));
        Track(Object.Instantiate(staticMeshes));
        Physics.SyncTransforms();
    }

    static Npcgrp LoadNpcgrpRow(int npcId)
    {
        string path = Path.Combine(Application.streamingAssetsPath, "Data/Meta/Npcgrp.txt");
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
                        CultureInfo.InvariantCulture) / L2WorldUnits.UuPerMeter;
            }

            return grp;
        }

        Assert.Fail("npcgrp row " + npcId + " missing");
        return null;
    }
}