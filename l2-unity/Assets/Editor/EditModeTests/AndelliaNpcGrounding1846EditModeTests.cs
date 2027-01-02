using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text.RegularExpressions;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

/// <summary>
/// Refs #1846: Andellia (30362) must stand on the Elven Village walk mesh at retail spawn with feet
/// aligned after the shared spawn visual-grounding path (Wait-pose clearance, not bind-pose only).
/// </summary>
public sealed class AndelliaNpcGrounding1846EditModeTests
{
    const string TileId = "21_19";
    const string BrushesPath = "Assets/Resources/Data/Maps/21_19/Brushes.prefab";
    const string StaticMeshesPath = "Assets/Resources/Data/Maps/21_19/StaticMeshes.prefab";
    const string AndelliaPrefab =
        "Assets/Resources/Data/Animations/LineageNPCs/a_common_people_FElf_m00/a_common_people_FElf_m00.prefab";
    const string NpcgrpPath = "Assets/StreamingAssets/Data/Meta/Npcgrp.txt";
    const int AndelliaNpcId = 30362;

    /// <summary>Retail coords from Interlude questname (Mother Tree Glade, Elven Village).</summary>
    static readonly Vector3 AndelliaSpawnL2 = new Vector3(46475f, 50495f, -3058f);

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
    public void Andellia_retail_spawn_on_21_19_resolves_to_walkable_floor()
    {
        InstantiateTilePhysics();
        Vector3 retailUnity = VectorUtils.ConvertPosToUnity(AndelliaSpawnL2);
        Assert.IsTrue(
            WorldPlacement.HasAnyWalkableHit(retailUnity),
            "Andellia retail XZ must hit walkable geometry on 21_19");
        Vector3 resolved = WorldPlacement.Resolve(WorldPlacement.PlacementKind.NpcSpawn, retailUnity);
        Assert.AreEqual(retailUnity.y, resolved.y, 0.15f,
            "NpcSpawn resolve must keep Andellia on the Mother Tree Glade floor");
    }

    [Test]
    public void Andellia_spawn_pipeline_wait_pose_feet_within_sole_band_after_visual_grounding()
    {
        InstantiateTilePhysics();
        Vector3 retailUnity = VectorUtils.ConvertPosToUnity(AndelliaSpawnL2);
        Vector3 spawnPos = WorldPlacement.Resolve(WorldPlacement.PlacementKind.NpcSpawn, retailUnity);

        Npcgrp grp = LoadNpcgrpRow(AndelliaNpcId);
        GameObject inst = InstantiatePrefab(AndelliaPrefab, spawnPos, Quaternion.identity);
        EntitySpawnShared.ApplyNpcClassDrawScale(inst, grp);

        NpcEntity entity = inst.GetComponentInChildren<NpcEntity>(true);
        entity.NpcData = new NpcData(new NpcName { Name = "Andellia" }, grp);

        NetworkAnimationController controller = inst.GetComponentInChildren<NetworkAnimationController>(true);
        Assert.IsNotNull(controller, "Andellia prefab needs NetworkAnimationController");
        NpcIdleAnimationBootstrap.Apply(controller, entity);

        float rootYBefore = inst.transform.position.y;
        Assert.IsTrue(NpcSpawnVisualGrounding.TryApply(inst, out float lift),
            "Andellia mesh/feet hang below the pawn root in Wait; visual grounding must lift the rig");
        NpcSpawnVisualGrounding.ReapplyAfterAnimation(inst);
        EntitySpawnShared.RefreshNpcPickVolumeAfterSpawnVisuals(inst, entity);
        Physics.SyncTransforms();

        Assert.AreEqual(rootYBefore, inst.transform.position.y, 0.0001f,
            "visual grounding must not move the authoritative pawn root");
        Assert.Greater(lift, 0.01f, "Andellia requires a non-trivial sole lift from shared mechanism");

        AssertFootClearanceInWaitBand(inst);
    }

    [Test]
    public void Andellia_reapply_after_wait_clip_sampling_restores_grounded_rig()
    {
        Npcgrp grp = LoadNpcgrpRow(AndelliaNpcId);
        GameObject inst = InstantiatePrefab(AndelliaPrefab, Vector3.zero, Quaternion.identity);
        EntitySpawnShared.ApplyNpcClassDrawScale(inst, grp);
        NpcEntity entity = inst.GetComponentInChildren<NpcEntity>(true);
        NetworkAnimationController controller = inst.GetComponentInChildren<NetworkAnimationController>(true);
        NpcIdleAnimationBootstrap.Apply(controller, entity);
        Assert.IsTrue(NpcSpawnVisualGrounding.TryApply(inst, out _));

        const string waitClipPath =
            "Assets/Resources/Data/Animations/LineageNPCs/a_common_people_FElf_m00/Model/"
            + "a_common_people_FElf_m00.ao_wait_Hand.001.anim";
        AnimationClip waitClip = AssetDatabase.LoadAssetAtPath<AnimationClip>(waitClipPath);
        Assert.IsNotNull(waitClip, waitClipPath);

        waitClip.SampleAnimation(inst, 1.2f);
        NpcSpawnVisualGrounding.ReapplyAfterAnimation(inst);
        Physics.SyncTransforms();
        AssertFootClearanceInWaitBand(inst);
    }

    void AssertFootClearanceInWaitBand(GameObject inst)
    {
        Assert.IsTrue(PawnPlacement.TryMeasureFootClearance(inst.transform, out float feet));
        Assert.GreaterOrEqual(feet, PawnFeetProfile.MinFootBoneClearanceMeters,
            "lowest foot bone must sit on the walk root after visual grounding");
        Assert.LessOrEqual(feet, PawnFeetProfile.MaxFootBoneClearanceMeters);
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

    GameObject InstantiatePrefab(string path, Vector3 position, Quaternion rotation)
    {
        GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
        Assert.IsNotNull(prefab, path);
        GameObject inst = Object.Instantiate(prefab, position, rotation);
        inst.SetActive(true);
        Track(inst);
        return inst;
    }

    GameObject Track(GameObject go)
    {
        if (go != null)
            _tearDown.Add(go);
        return go;
    }

    static Npcgrp LoadNpcgrpRow(int npcId)
    {
        foreach (string line in File.ReadAllLines(NpcgrpPath))
        {
            Match id = Regex.Match(line, @"npc_id=(\d+)");
            if (!id.Success || int.Parse(id.Groups[1].Value) != npcId)
                continue;
            var grp = new Npcgrp { NpcId = npcId };
            Match cls = Regex.Match(line, @"class_name=\[([^\]]*)\]");
            grp.ClassName = cls.Success ? cls.Groups[1].Value : null;
            Match r = Regex.Match(line, @"collision_radius=([-\d.]+)");
            Match h = Regex.Match(line, @"collision_height=([-\d.]+)");
            grp.CollisionRadius = r.Success
                ? float.Parse(r.Groups[1].Value, CultureInfo.InvariantCulture) / L2WorldUnits.UuPerMeter
                : 0f;
            grp.CollisionHeight = h.Success
                ? float.Parse(h.Groups[1].Value, CultureInfo.InvariantCulture) / L2WorldUnits.UuPerMeter
                : 0f;
            return grp;
        }

        Assert.Fail("npcgrp row " + npcId + " not found");
        return null;
    }
}