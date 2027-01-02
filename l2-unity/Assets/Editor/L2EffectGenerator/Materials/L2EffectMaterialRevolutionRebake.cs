#if UNITY_EDITOR
using UnityEditor;
using UnityEngine;

/// <summary>Syncs revolution / revolution-scale shader fields on committed effect materials from UC.</summary>
public static class L2EffectMaterialRevolutionRebake
{
    /// <summary>Returns true if any revolution property value changed.</summary>
    public static bool ApplyRevolutionFieldsOnly(
        Material material,
        UcEmitterDefinition emitter,
        string effectClassName = null)
    {
        if (material == null || emitter == null)
        {
            return false;
        }

        _ = effectClassName;
        var before = SnapshotRevolution(material);
        L2EffectGeneratorMaterialConfigurator.ApplyRevolutionFieldsToMaterial(material, emitter);
        var after = SnapshotRevolution(material);
        if (before.Equals(after))
        {
            return false;
        }

        EditorUtility.SetDirty(material);
        return true;
    }

    struct RevolutionSnapshot
    {
        public float UseRevolution;
        public float UseRevolutionScale;
        public Vector4 RevolutionsPerSecondZ;
        public float RevolutionScaleRepeats;

        public bool Equals(RevolutionSnapshot other)
        {
            return Mathf.Approximately(UseRevolution, other.UseRevolution) &&
                Mathf.Approximately(UseRevolutionScale, other.UseRevolutionScale) &&
                Mathf.Approximately(RevolutionScaleRepeats, other.RevolutionScaleRepeats) &&
                (RevolutionsPerSecondZ - other.RevolutionsPerSecondZ).sqrMagnitude < 1e-8f;
        }
    }

    static RevolutionSnapshot SnapshotRevolution(Material material)
    {
        var snap = new RevolutionSnapshot();
        if (material.HasProperty("_UseRevolution"))
        {
            snap.UseRevolution = material.GetFloat("_UseRevolution");
        }

        if (material.HasProperty("_UseRevolutionScale"))
        {
            snap.UseRevolutionScale = material.GetFloat("_UseRevolutionScale");
        }

        if (material.HasProperty("_RevolutionScaleRepeats"))
        {
            snap.RevolutionScaleRepeats = material.GetFloat("_RevolutionScaleRepeats");
        }

        if (material.HasProperty("_RevolutionsPerSecondRangeZUc"))
        {
            snap.RevolutionsPerSecondZ = material.GetVector("_RevolutionsPerSecondRangeZUc");
        }

        return snap;
    }
}
#endif