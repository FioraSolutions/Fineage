using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.TestTools;

/// <summary>Refs #3052: cast visual director outlive / cancel / supersede ownership.</summary>
public sealed class SkillCastVisualDirector3052EditModeTests
{
    const string AuraBurnCaPrefab =
        "Assets/Resources/Data/Effects/el_aura_burn_v1231/el_aura_burn_ca/el_aura_burn_ca.prefab";

    static readonly FieldInfo LiveByCastIdField = typeof(SkillCastProductionVisualDirector).GetField(
        "LiveByCastId", BindingFlags.NonPublic | BindingFlags.Static);

    [OneTimeSetUp]
    public void BindSkillgrp() => EditModeSkillgrp.Bind();

    [UnityTest]
    public IEnumerator Ten_fast_superseded_casts_each_keep_visual_until_finished()
    {
        MagicSkillUseDto magic = BuildMagic(1231);
        var director = new SkillCastProductionVisualDirector(magic, null, null);
        var live = (IDictionary)LiveByCastIdField.GetValue(null);
        live.Clear();
        var roots = new List<GameObject>();
        try
        {
            for (ulong gen = 1; gen <= 10; gen++)
            {
                GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(AuraBurnCaPrefab);
                GameObject root = UnityEngine.Object.Instantiate(prefab);
                roots.Add(root);
                RegisterHandle(live, new SkillCastId(7001, gen), root, 0.08f, 0.925f, hasReleased: true);
                director.EndCast(new SkillCastId(7001, gen), SkillCastEndReason.Superseded);
                Assert.IsTrue(root.activeInHierarchy, "post-hit superseded cast visual must not be torn down immediately");
            }

            Assert.AreEqual(10, roots.Count);
            for (int i = 0; i < roots.Count; i++)
            {
                Assert.IsNotNull(roots[i].GetComponent<SkillCastVisualOutlive>());
            }

            float deadline = Time.realtimeSinceStartup + 5f;
            while (Time.realtimeSinceStartup < deadline)
            {
                bool anyLive = false;
                for (int i = 0; i < roots.Count; i++)
                {
                    if (roots[i] != null)
                    {
                        anyLive = true;
                    }
                }

                if (!anyLive)
                {
                    break;
                }

                yield return null;
            }

            int survivors = 0;
            for (int i = 0; i < roots.Count; i++)
            {
                if (roots[i] != null)
                {
                    survivors++;
                    UnityEngine.Object.DestroyImmediate(roots[i]);
                }
            }

            Assert.AreEqual(0, survivors, "SkillCastVisualOutlive must destroy every superseded cast without test-driven cleanup");
            Assert.AreEqual(0, live.Count);
        }
        finally
        {
            live.Clear();
        }
    }

    [Test]
    public void Superseded_before_hit_aborts_and_discards_pending()
    {
        MagicSkillUseDto magic = BuildMagic(1231);
        var director = new SkillCastProductionVisualDirector(magic, null, null);
        var live = (IDictionary)LiveByCastIdField.GetValue(null);
        live.Clear();
        SkillCastId castId = new SkillCastId(7004, 3UL);
        SkillCastEndLedger.BindPipelineCast(castId.CasterObjectId, castId.Generation, 1231);
        SkillCastEndLedger.CastEndRecord record = SkillCastEndLedger.ForPipelineCast(castId.CasterObjectId, castId.Generation);
        record.SuppressPendingParts = true;
        GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(AuraBurnCaPrefab);
        GameObject root = UnityEngine.Object.Instantiate(prefab);
        try
        {
            RegisterHandle(live, castId, root, 0.08f, 0.425f, hasReleased: false);
            director.EndCast(castId, SkillCastEndReason.Superseded);
            Assert.IsNull(root);
        }
        finally
        {
            if (root != null)
            {
                UnityEngine.Object.DestroyImmediate(root);
            }

            live.Clear();
            SkillCastEndLedger.ClearAll();
        }
    }

    [Test]
    public void Cancelled_cast_aborts_visual_and_blocks_delayed_emission()
    {
        MagicSkillUseDto magic = BuildMagic(1231);
        var director = new SkillCastProductionVisualDirector(magic, null, null);
        var live = (IDictionary)LiveByCastIdField.GetValue(null);
        live.Clear();
        GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(AuraBurnCaPrefab);
        GameObject root = UnityEngine.Object.Instantiate(prefab);
        try
        {
            RegisterHandle(live, new SkillCastId(7002, 1UL), root, 0.08f, 0.925f, hasReleased: false);
            director.EndCast(new SkillCastId(7002, 1UL), SkillCastEndReason.Cancelled);
            Assert.IsTrue(root == null);
        }
        finally
        {
            if (root != null)
            {
                UnityEngine.Object.DestroyImmediate(root);
            }

            live.Clear();
        }
    }

    [Test]
    public void Interrupted_after_hit_drains_instead_of_aborting()
    {
        MagicSkillUseDto magic = BuildMagic(1231);
        var director = new SkillCastProductionVisualDirector(magic, null, null);
        var live = (IDictionary)LiveByCastIdField.GetValue(null);
        live.Clear();
        GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(AuraBurnCaPrefab);
        GameObject root = UnityEngine.Object.Instantiate(prefab);
        try
        {
            RegisterHandle(live, new SkillCastId(7005, 4UL), root, 0.5f, 1.0f, hasReleased: true);
            director.EndCast(new SkillCastId(7005, 4UL), SkillCastEndReason.Interrupted);
            Assert.IsNotNull(root);
            Assert.IsNotNull(root.GetComponent<SkillCastVisualOutlive>());
        }
        finally
        {
            if (root != null)
            {
                UnityEngine.Object.DestroyImmediate(root);
            }

            live.Clear();
        }
    }

    [Test]
    public void Caster_despawn_while_finishing_tears_down_visual()
    {
        MagicSkillUseDto magic = BuildMagic(1231);
        var director = new SkillCastProductionVisualDirector(magic, null, null);
        var live = (IDictionary)LiveByCastIdField.GetValue(null);
        live.Clear();
        GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(AuraBurnCaPrefab);
        GameObject root = UnityEngine.Object.Instantiate(prefab);
        try
        {
            RegisterHandle(live, new SkillCastId(7003, 2UL), root, 0.5f, 1.0f, hasReleased: true);
            director.EndCast(new SkillCastId(7003, 2UL), SkillCastEndReason.Despawned);
            Assert.IsNull(root);
        }
        finally
        {
            if (root != null)
            {
                UnityEngine.Object.DestroyImmediate(root);
            }

            live.Clear();
        }
    }

    [Test]
    public void Presentation_run_hold_ms_unchanged_for_short_server_hit()
    {
        var lengths = new[] { SkillPlanPhaseLength.Clip(0.5f) };
        var timing = new SkillPlanTiming(80, 0f, lengths, 0f, 0, false, 0, 80);
        Assert.AreEqual(80, SkillExecutionPlanResolver.PresentationRunHoldMs(timing));
    }

    static void RegisterHandle(
        IDictionary live,
        SkillCastId castId,
        GameObject root,
        float serverHit,
        float presentationLife,
        bool hasReleased)
    {
        Type handleType = typeof(SkillCastProductionVisualDirector).GetNestedType(
            "SkillCastVisualHandle",
            BindingFlags.NonPublic);
        object handle = Activator.CreateInstance(handleType, castId);
        handleType.GetField("VisualRoot").SetValue(handle, root);
        handleType.GetField("ServerHitSeconds").SetValue(handle, serverHit);
        handleType.GetField("PresentationLifeSeconds").SetValue(handle, presentationLife);
        live[castId] = handle;
        SkillCastEndLedger.BindPipelineCast(castId.CasterObjectId, castId.Generation, 1231);
        if (hasReleased)
        {
            SkillCastEndLedger.MarkReleased(castId.CasterObjectId);
        }
    }

    static MagicSkillUseDto BuildMagic(int skillId)
    {
        MagicSkillUseDto dto = new MagicSkillUseDto();
        dto.InitFromNet(7001, 0, skillId, 1, 80, 80, 0, 0, 0, 0, 0, 0, 0);
        return dto;
    }
}