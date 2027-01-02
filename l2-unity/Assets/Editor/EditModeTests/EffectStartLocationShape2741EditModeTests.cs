using NUnit.Framework;
using UnityEditor;
using UnityEngine;

/// <summary>Refs #2741: implicit PTLS_Polar from StartLocationPolarRange (Wind Walk m_u010_c bubbles).</summary>
public sealed class EffectStartLocationShape2741EditModeTests
{
    const string WindWalkBubbleUc =
        "Assets/Resources/Data/Effects/m_u010_a_v1204/m_u010_c.uc";
    const string WindWalkBubbleMat =
        "Assets/Resources/Data/Effects/m_u010_a_v1204/m_u010_c/SpriteEmitter1.mat";

    [Test]
    public void Wind_walk_m_u010_c_SpriteEmitter1_is_implicit_polar_per_uc()
    {
        Assert.IsTrue(
            L2EffectUcEmitterParser.TryParseFileInfo(WindWalkBubbleUc, out UcFileInfo info, out string err),
            err);
        UcEmitterDefinition em = info.Emitters.Find(e => e.EmitterName == "SpriteEmitter1");
        Assert.NotNull(em);
        Assert.IsTrue(string.IsNullOrWhiteSpace(em.StartLocationShape));
        Assert.IsTrue(L2EffectStartLocationShapeUtil.StartLocationPolarRangeIsNonempty(em));
        Assert.IsTrue(em.IsPolarShape);
        Assert.AreEqual(5f, em.StartLocationPolarRange.Z.Min, 1e-3f);
    }

    [Test]
    public void Implicit_polar_shape_maps_to_he_two_and_legacy_polar_tls()
    {
        var emitter = new UcEmitterDefinition
        {
            StartLocationShape = string.Empty,
            StartLocationPolarRange = new UcVectorRange
            {
                X = new UcRange(0f, 360f),
                Y = new UcRange(80f, 100f),
                Z = new UcRange(5f, 5f),
            },
        };
        Assert.IsTrue(
            L2EffectStartLocationShapeUtil.TryResolveHeLocationShapeOrdinal(emitter, out int ordinal, out string norm));
        Assert.AreEqual(L2EffectStartLocationShapeUtil.Polar, ordinal);
        Assert.AreEqual("PTLS_Polar", norm);
        Assert.AreEqual(1f, L2EffectStartLocationShapeUtil.LegacyPolarTlsFlag(ordinal), 1e-4f);
    }

    [Test]
    public void Wind_walk_SpriteEmitter1_committed_mat_matches_uc_polar_shape()
    {
        Assert.IsTrue(
            L2EffectMaterialShapeRebake.TryResolveEmitterForMat(
                WindWalkBubbleMat,
                out UcFileInfo info,
                out UcEmitterDefinition emitter,
                out _),
            WindWalkBubbleMat);
        Material committed = AssetDatabase.LoadAssetAtPath<Material>(WindWalkBubbleMat);
        Assert.NotNull(committed);
        Assert.IsTrue(emitter.IsPolarShape);
        Assert.AreEqual(2f, committed.GetFloat("_HeLocationShape"), 1e-4f);
        Assert.AreEqual(1f, committed.GetFloat("_FullTlsShape"), 1e-4f);
        Assert.IsFalse(
            L2EffectMaterialShapeRebake.ApplyShapeFieldsOnly(committed, emitter, info.ClassName),
            "shape rebake must be idempotent after PR update");
    }
}