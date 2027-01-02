using System.Collections.Generic;
using System.Globalization;
using System.IO;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

/// <summary>
/// Refs #3547: Town of Dion plaza / platform NPCs must stand on the walk mesh stone cap on tile 20_22,
/// not on brush/geodata below when server Z is within geodata quantization of the lower probe hit.
/// Covers Adventure Guildsman (31798) and plaza neighbors at retail Mobius spawn Z from Fineage-Backend
/// <c>data/spawns/dion.json</c>. Priest of Dawn (31080) uses the same spawn + visual grounding path.
/// </summary>
public sealed class DionTownNpcGrounding3547EditModeTests
{
    const string TileId = "20_22";
    const string BrushesPath = "Assets/Resources/Data/Maps/20_22/Brushes.prefab";
    const string StaticMeshesPath = "Assets/Resources/Data/Maps/20_22/StaticMeshes.prefab";
    const string PriestPrefab =
        "Assets/Resources/Data/Animations/LineageNPCs/priest_of_dawn_m00/priest_of_dawn_m00.prefab";
    const string AdventureGuildPrefab =
        "Assets/Resources/Data/Animations/LineageNPCs/a_fighterguild_teacher_FHuman_m00/a_fighterguild_teacher_FHuman_m00.prefab";

    /// <summary>Playtest plaza reference (admin teleports Town Center).</summary>
    static readonly Vector3 DionPlazaCenterL2 = new Vector3(18748f, 145437f, -3132f);

    static readonly (int npcId, string name, Vector3 l2Pos)[] DionPlazaNpcs =
    {
        (31798, "Adventure Guildsman", new Vector3(17388f, 146912f, -3104f)),
        (31080, "Priest of Dawn", new Vector3(16354f, 142870f, -2696f)),
        (30071, "Warehouse Keeper", new Vector3(17282f, 147500f, -3119f)),
        (30620, "Emily", new Vector3(20609f, 145993f, -3123f)),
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
    public void Dion_plaza_center_and_retail_npc_spawns_resolve_to_upper_walk_deck_on_20_22()
    {
        InstantiateTilePhysics();

        Vector3 plazaUnity = VectorUtils.ConvertPosToUnity(DionPlazaCenterL2);
        AssertPlazaDeckSnap("Town Center", plazaUnity);

        foreach ((int npcId, string name, Vector3 l2) in DionPlazaNpcs)
            AssertPlazaDeckSnap(npcId + " " + name, VectorUtils.ConvertPosToUnity(l2));
    }

    [Test]
    public void Dion_plaza_npcs_spawn_pipeline_keeps_root_on_deck_and_feet_in_sole_band()
    {
        InstantiateTilePhysics();

        AssertSpawnVisualGrounding(
            31798,
            "Adventure Guildsman",
            AdventureGuildPrefab,
            new Vector3(17388f, 146912f, -3104f));
        AssertSpawnVisualGrounding(
            31080,
            "Priest of Dawn",
            PriestPrefab,
            new Vector3(16354f, 142870f, -2696f));
    }

    void AssertPlazaDeckSnap(string label, Vector3 retailUnity)
    {
        Assert.IsTrue(
            WorldPlacement.HasAnyWalkableHit(retailUnity),
            label + " must hit walkable geometry on " + TileId);

        var walkableYs = new List<float>();
        WorldPlacement.ProbeWalkableYs(retailUnity, walkableYs);
        Assert.Greater(walkableYs.Count, 0, label + " walkable probe");

        float highest = float.NegativeInfinity;
        float lowest = float.PositiveInfinity;
        for (int i = 0; i < walkableYs.Count; i++)
        {
            if (walkableYs[i] > highest)
                highest = walkableYs[i];
            if (walkableYs[i] < lowest)
                lowest = walkableYs[i];
        }

        Vector3 resolved = WorldPlacement.Resolve(WorldPlacement.PlacementKind.NpcSpawn, retailUnity);
        Assert.GreaterOrEqual(
            resolved.y,
            retailUnity.y - WorldGrounding.SnapToleranceMeters,
            label + " must not snap far below retail server Z");

        if (highest - lowest > 0.05f)
        {
            Assert.GreaterOrEqual(
                resolved.y,
                highest - 0.12f,
                label + " must stand on the upper plaza walk deck, not brush under the stone cap");
            Assert.Greater(
                resolved.y - lowest,
                0.05f,
                label + " resolved root must be above the lowest walk probe when a raised deck exists");
        }
    }

    void AssertSpawnVisualGrounding(int npcId, string name, string prefabPath, Vector3 retailL2)
    {
        Vector3 retailUnity = VectorUtils.ConvertPosToUnity(retailL2);
        Vector3 spawnPos = WorldPlacement.Resolve(WorldPlacement.PlacementKind.NpcSpawn, retailUnity);

        GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(prefabPath);
        Assert.IsNotNull(prefab, prefabPath);

        GameObject inst = Track(Object.Instantiate(prefab, spawnPos, Quaternion.identity));
        Npcgrp grp = LoadNpcgrpRow(npcId);
        EntitySpawnShared.ApplyNpcClassDrawScale(inst, grp);

        var identity = new EntityIdentity
        {
            Id = 903_547_000 + npcId,
            NpcId = npcId,
            Name = name,
            EntityType = EntityType.NPC,
            Position = spawnPos,
        };
        identity.SetServerPosition(retailUnity);
        inst.transform.position = spawnPos;

        EntitySpawnShared.ReapplyGroundAfterActivate(inst, identity);
        AssertPlazaDeckSnap(name, retailUnity);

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
        Assert.GreaterOrEqual(lift, 0f);

        Assert.IsTrue(PawnPlacement.TryMeasureFootClearance(inst.transform, out float feet));
        Assert.GreaterOrEqual(feet, PawnFeetProfile.MinFootBoneClearanceMeters, name + " feet on walk root");
        Assert.LessOrEqual(feet, PawnFeetProfile.MaxFootBoneClearanceMeters);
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