using System.IO;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

/// <summary>
/// #2530: structure and humanoid NPC visuals align to the walk root after spawn grounding.
/// </summary>
public sealed class NpcSpawnVisualGrounding2530EditModeTests
{
    const string CrystalPrefab = "Data/Animations/LineageNPCs/castle_aden_controltower_jewel_m00/castle_aden_controltower_jewel_m00";
    const string OrcAdventureGuildPrefab =
        "Data/Animations/LineageNPCs/e_common_people_MOrc_m00/e_common_people_MOrc_m00";
    const string OrcNewbieGuidePrefab = "Data/Animations/LineageNPCs/e_guard_MOrc_m00/e_guard_MOrc_m00";

    GameObject _go;

    [TearDown]
    public void TearDown()
    {
        if (_go != null)
            Object.DestroyImmediate(_go);
        _go = null;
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
                    grp.CollisionHeight = float.Parse(field.Substring("collision_height=".Length),
                        System.Globalization.CultureInfo.InvariantCulture) / L2WorldUnits.UuPerMeter;
            }
            return grp;
        }

        Assert.Fail("npcgrp row " + npcId + " missing");
        return null;
    }

    GameObject InstantiatePrefab(string resourcesPath)
    {
        GameObject prefab = Resources.Load<GameObject>(resourcesPath);
        Assert.IsNotNull(prefab, "prefab missing: " + resourcesPath);
        _go = Object.Instantiate(prefab);
        return _go;
    }

    [Test]
    public void BroadcastingTower_renderer_bottom_sits_on_root_after_spawn_pipeline()
    {
        GameObject go = InstantiatePrefab(CrystalPrefab);
        Npcgrp grp = NpcgrpRow(31031);
        EntitySpawnShared.ApplyNpcCollisionVisualScale(go, grp);
        EntitySpawnShared.ApplyNpcClassDrawScale(go, grp);

        Assert.IsTrue(
            NpcSpawnVisualGrounding.TryMeasureRendererBottomClearance(go.transform, out float before),
            "tower must have renderer bounds");
        Assert.Less(before, PawnFeetProfile.MinFootBoneClearanceMeters,
            "imported crystal pivot is centered; bottom should hang below the feet root before correction");

        float rootYBefore = go.transform.position.y;
        Assert.IsTrue(NpcSpawnVisualGrounding.TryApply(go, out float lift));
        Assert.AreEqual(rootYBefore, go.transform.position.y, 0.0001f,
            "visual grounding must not move the authoritative pawn root");
        Assert.Greater(lift, 0.05f);
        Assert.IsTrue(
            NpcSpawnVisualGrounding.TryMeasureRendererBottomClearance(go.transform, out float after));
        Assert.GreaterOrEqual(after, PawnFeetProfile.MinFootBoneClearanceMeters);
        Assert.LessOrEqual(after, PawnFeetProfile.MaxFootBoneClearanceMeters);
    }

    [Test]
    public void Orc_Adventure_Guildsman_feet_are_not_below_the_root_after_correction()
    {
        GameObject go = InstantiatePrefab(OrcAdventureGuildPrefab);
        if (!PawnPlacement.TryMeasureFootClearance(go.transform, out float before))
        {
            Assert.Inconclusive("Orc Adventure Guildsman rig has no foot bones in bind pose; cannot verify #2530");
            return;
        }

        if (before >= PawnFeetProfile.MinFootBoneClearanceMeters)
            return;

        float rootYBefore = go.transform.position.y;
        Assert.IsTrue(NpcSpawnVisualGrounding.TryApply(go, out _));
        Assert.AreEqual(rootYBefore, go.transform.position.y, 0.0001f);
        Assert.IsTrue(PawnPlacement.TryMeasureFootClearance(go.transform, out float after));
        Assert.GreaterOrEqual(after, PawnFeetProfile.MinFootBoneClearanceMeters);
        Assert.LessOrEqual(after, PawnFeetProfile.MaxFootBoneClearanceMeters);
    }

    [Test]
    public void Orc_Newbie_Guide_feet_already_on_root_without_lift()
    {
        GameObject go = InstantiatePrefab(OrcNewbieGuidePrefab);
        if (!PawnPlacement.TryMeasureFootClearance(go.transform, out float clearance))
        {
            Assert.Inconclusive("Newbie Guide rig has no foot bones in bind pose");
            return;
        }

        Assert.GreaterOrEqual(clearance, PawnFeetProfile.MinFootBoneClearanceMeters);
        Assert.LessOrEqual(clearance, PawnFeetProfile.MaxFootBoneClearanceMeters);
        Assert.IsFalse(NpcSpawnVisualGrounding.TryApply(go, out _));
    }

    [Test]
    public void BroadcastingTower_stays_grounded_after_Wait_and_death_clip_sampling()
    {
        const string waitClipPath =
            "Assets/Resources/Data/Animations/LineageNPCs/castle_aden_controltower_jewel_m00/Model/"
            + "castle_aden_controltower_jewel_m00.ao_castle_aden_controltower_jewel_m00.ao_ao_Wait.anim";
        const string deathClipPath =
            "Assets/Resources/Data/Animations/LineageNPCs/castle_aden_controltower_jewel_m00/Model/"
            + "castle_aden_controltower_jewel_m00.ao_castle_aden_controltower_jewel_m00.ao_ao_death.anim";

        AnimationClip waitClip = AssetDatabase.LoadAssetAtPath<AnimationClip>(waitClipPath);
        AnimationClip deathClip = AssetDatabase.LoadAssetAtPath<AnimationClip>(deathClipPath);
        Assert.IsNotNull(waitClip, "Wait clip missing at " + waitClipPath);
        Assert.IsNotNull(deathClip, "death clip missing at " + deathClipPath);

        GameObject go = InstantiatePrefab(CrystalPrefab);
        Npcgrp grp = NpcgrpRow(31031);
        EntitySpawnShared.ApplyNpcCollisionVisualScale(go, grp);
        EntitySpawnShared.ApplyNpcClassDrawScale(go, grp);

        float rootYBefore = go.transform.position.y;
        Assert.IsTrue(NpcSpawnVisualGrounding.TryApply(go, out float lift));
        Assert.Greater(lift, 0.5f, "DrawScale=3 crystal needs ~0.60m lift from center pivot");

        Transform armature = go.transform.Find("castle_aden_controltower_jewel_m00.ao");
        Assert.IsNotNull(armature, "expected armature child castle_aden_controltower_jewel_m00.ao");

        // Sampling Wait.anim reproduces Unity Animator writing m_PositionCurves=(0,0,0) onto *.ao (#2610/#2626).
        waitClip.SampleAnimation(go, 0f);
        Assert.AreEqual(0f, armature.localPosition.y, 1e-4f,
            "Wait.anim drives *.ao localPosition to (0,0,0), which previously wiped out visual grounding");

        NpcSpawnVisualGrounding.ReapplyAfterAnimation(go);
        Assert.AreEqual(rootYBefore, go.transform.position.y, 0.0001f);
        Assert.IsTrue(NpcSpawnVisualGrounding.TryMeasureRendererBottomClearance(go.transform, out float afterWait0));
        Assert.GreaterOrEqual(afterWait0, PawnFeetProfile.MinFootBoneClearanceMeters);
        Assert.LessOrEqual(afterWait0, PawnFeetProfile.MaxFootBoneClearanceMeters);

        // Repeated LateUpdate ticks without Animator re-writing must not drift/accumulate.
        float armatureYAfterWait0 = armature.localPosition.y;
        NpcSpawnVisualGrounding.ReapplyAfterAnimation(go);
        NpcSpawnVisualGrounding.ReapplyAfterAnimation(go);
        Assert.AreEqual(armatureYAfterWait0, armature.localPosition.y, 1e-5f,
            "ReapplyAfterAnimation must be idempotent when Animator does not overwrite localPosition");

        // Mid-cycle Wait and death clips must also stay grounded.
        waitClip.SampleAnimation(go, 2.5f);
        NpcSpawnVisualGrounding.ReapplyAfterAnimation(go);
        Assert.IsTrue(NpcSpawnVisualGrounding.TryMeasureRendererBottomClearance(go.transform, out float afterWaitMid));
        Assert.GreaterOrEqual(afterWaitMid, PawnFeetProfile.MinFootBoneClearanceMeters);
        Assert.LessOrEqual(afterWaitMid, PawnFeetProfile.MaxFootBoneClearanceMeters);

        deathClip.SampleAnimation(go, 0.5f);
        NpcSpawnVisualGrounding.ReapplyAfterAnimation(go);
        Assert.IsTrue(NpcSpawnVisualGrounding.TryMeasureRendererBottomClearance(go.transform, out float afterDeath));
        Assert.GreaterOrEqual(afterDeath, PawnFeetProfile.MinFootBoneClearanceMeters);
        Assert.LessOrEqual(afterDeath, PawnFeetProfile.MaxFootBoneClearanceMeters);
    }

    [Test]
    public void BroadcastingTower_pool_reuse_does_not_compound_offset()
    {
        GameObject go = InstantiatePrefab(CrystalPrefab);
        Npcgrp grp = NpcgrpRow(31031);
        EntitySpawnShared.ApplyNpcCollisionVisualScale(go, grp);
        EntitySpawnShared.ApplyNpcClassDrawScale(go, grp);

        Assert.IsTrue(NpcSpawnVisualGrounding.TryApply(go, out float firstLift));
        Assert.IsTrue(NpcSpawnVisualGrounding.TryApply(go, out float secondLift));
        Assert.AreEqual(firstLift, secondLift, 1e-4f, "re-applying on pooled reuse must restore baseline first");
        Assert.IsTrue(NpcSpawnVisualGrounding.TryMeasureRendererBottomClearance(go.transform, out float after));
        Assert.GreaterOrEqual(after, PawnFeetProfile.MinFootBoneClearanceMeters);
        Assert.LessOrEqual(after, PawnFeetProfile.MaxFootBoneClearanceMeters);
    }
}