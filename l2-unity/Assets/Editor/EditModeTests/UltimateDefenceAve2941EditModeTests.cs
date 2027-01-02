using System.Collections.Generic;
using System.IO;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

/// <summary>
/// Refs #2941: sustained Ultimate Defence abnormal visual must map to mo_ultimate_defence_ta and load cleanly.
/// </summary>
public sealed class UltimateDefenceAve2941EditModeTests
{
    readonly List<Object> _cleanup = new List<Object>();

    [TearDown]
    public void TearDown()
    {
        for (int i = _cleanup.Count - 1; i >= 0; i--)
        {
            if (_cleanup[i] != null)
                Object.DestroyImmediate(_cleanup[i]);
        }

        _cleanup.Clear();
    }

    GameObject Track(GameObject go)
    {
        _cleanup.Add(go);
        return go;
    }

    [Test]
    public void UltimateDefence_catalog_descriptor_points_at_mo_ultimate_defence_ta()
    {
        AbnormalVisualDescriptor desc = AbnormalVisualCatalog.GetDescriptorOrThrow(AbnormalAveFlags.UltimateDefence);
        Assert.AreEqual(AbnormalVisualKind.Prefab, desc.Kind);
        Assert.AreEqual(AbnormalVisualCatalog.UltimateDefenceTaPrefabPath, desc.ResourcePath);
        Assert.AreEqual(AbnormalVisualAttachPoint.PawnRoot, desc.AttachPoint);
        Assert.AreEqual(AbnormalVisualPlayback.PeriodicBurst, desc.Playback);
        Assert.AreEqual(AbnormalVisualCatalog.UltimateDefenceTaBurstIntervalSeconds, desc.PeriodicIntervalSeconds, 0.0001f);

        List<EffectHolder> effects = new List<EffectHolder>
        {
            new EffectHolder(110, 1, 30, "PD_UP_SPECIAL", "ULTIMATE_DEFENCE"),
        };
        Assert.AreNotEqual(AbnormalAveFlags.None, AbnormalVisualCatalog.ResolveFlags(effects) & AbnormalAveFlags.UltimateDefence);
    }

    [Test]
    public void UltimateDefence_ta_prefab_loads_and_matches_uc_emitter_count()
    {
        AbnormalVisualDescriptor desc = AbnormalVisualCatalog.GetDescriptorOrThrow(AbnormalAveFlags.UltimateDefence);
        GameObject prefab = Resources.Load<GameObject>(desc.ResourcePath);
        Assert.IsNotNull(prefab, "Missing Resources prefab at " + desc.ResourcePath);

        string ucPath = Path.Combine(
            Application.dataPath,
            "Resources/Data/Effects/s_u612_ca_a_v110/mo_ultimate_defence_ta.uc");
        Assert.IsTrue(File.Exists(ucPath), "Missing mo_ultimate_defence_ta.uc");

        ParticleGroupV2[] groups = prefab.GetComponentsInChildren<ParticleGroupV2>(true);
        Assert.AreEqual(3, groups.Length, "mo_ultimate_defence_ta emitter count");

        L2Particle particle = prefab.GetComponent<L2Particle>();
        Assert.IsNotNull(particle);
    }

    [Test]
    public void UltimateDefence_abnormal_flag_spawns_periodic_burst_fx_on_pawn()
    {
        GameObject pawn = Track(new GameObject("ud-pawn"));
        Entity entity = pawn.AddComponent<Entity>();
        entity.SetAbnormalEffectMask(0x08000000u, 0u);

        EntityAbnormalVisuals visuals = pawn.GetComponent<EntityAbnormalVisuals>();
        Assert.IsTrue(visuals.TryGetActiveFx(AbnormalAveFlags.UltimateDefence, out GameObject fx));
        Assert.IsNotNull(fx);
        Assert.AreEqual(1, visuals.ActiveFxCount);

        AbnormalVisualDescriptor desc = AbnormalVisualCatalog.GetDescriptorOrThrow(AbnormalAveFlags.UltimateDefence);
        Assert.AreEqual(AbnormalVisualPlayback.PeriodicBurst, desc.Playback);
        Assert.Greater(visuals.GetPeriodicBurstCount(AbnormalAveFlags.UltimateDefence), 0);
    }
}