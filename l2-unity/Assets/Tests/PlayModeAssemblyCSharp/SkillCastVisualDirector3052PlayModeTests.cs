using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

/// <summary>
/// Refs #3052 PlayMode — needs <c>Assembly-CSharp</c> (cast pipeline types have no asmdef) and a
/// non-Editor script path so <c>-testPlatform playmode</c> discovers this fixture
/// (<c>scripts/ci-unity-test-selection.py</c> predefined playmode assemblies).
/// </summary>
public sealed class SkillCastVisualDirector3052PlayModeTests
{
    const string AuraBurnCaResource =
        "Data/Effects/el_aura_burn_v1231/el_aura_burn_ca/el_aura_burn_ca";

    static readonly FieldInfo LiveByCastIdField = typeof(SkillCastProductionVisualDirector).GetField(
        "LiveByCastId", BindingFlags.NonPublic | BindingFlags.Static);

    [OneTimeSetUp]
    public void BindSkillTables()
    {
        var skillGrps = new SkillgrpTable();
        skillGrps.Initialize();
        TablePacketServices.Bind(skillGrps: skillGrps);
        SkillgrpTable.Bind(skillGrps);
        var names = new SkillNameTable();
        names.Initialize();
        TablePacketServices.Bind(skillNames: names);
        SkillNameTable.Bind(names);
    }

    [TearDown]
    public void TearDown()
    {
        var live = (IDictionary)LiveByCastIdField.GetValue(null);
        live?.Clear();
        SkillCastEndLedger.ClearAll();
    }

    [UnityTest]
    public IEnumerator Ten_fast_superseded_casts_each_keep_visual_until_finished()
    {
        MagicSkillUseDto magic = BuildMagic(1231);
        var director = new SkillCastProductionVisualDirector(magic, null, null);
        var live = (IDictionary)LiveByCastIdField.GetValue(null);
        live.Clear();
        var roots = new List<GameObject>();
        for (ulong gen = 1; gen <= 10; gen++)
        {
            GameObject prefab = Resources.Load<GameObject>(AuraBurnCaResource);
            Assert.IsNotNull(prefab, AuraBurnCaResource);
            GameObject root = UnityEngine.Object.Instantiate(prefab);
            roots.Add(root);
            RegisterHandle(live, new SkillCastId(7001, gen), root, 0.08f, 0.925f, hasReleased: true);
            director.EndCast(new SkillCastId(7001, gen), SkillCastEndReason.Superseded);
            Assert.IsTrue(root.activeInHierarchy, "post-hit superseded cast visual must not be torn down immediately");
        }

        for (int i = 0; i < roots.Count; i++)
        {
            Assert.IsNotNull(roots[i].GetComponent<SkillCastVisualOutlive>());
        }

        float deadline = Time.realtimeSinceStartup + 8f;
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
            }
        }

        Assert.AreEqual(0, survivors, "SkillCastVisualOutlive must destroy every superseded cast without test-driven cleanup");
        Assert.AreEqual(0, live.Count);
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