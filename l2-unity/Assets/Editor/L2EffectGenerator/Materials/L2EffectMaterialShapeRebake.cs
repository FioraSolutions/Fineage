#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

/// <summary>Updates only start-location shape fields on committed effect materials.</summary>
public static class L2EffectMaterialShapeRebake
{
    public sealed class Report
    {
        public int MatFilesScanned;
        public int ShapeFieldsUpdated;
        public int AlreadyMatched;
        public readonly List<string> MatsWithoutUc = new List<string>();
        public readonly List<string> MatsWithUcButNoEmitter = new List<string>();
        public readonly List<string> Errors = new List<string>();
    }

    /// <summary>
    /// Applies <see cref="L2EffectGeneratorMaterialConfigurator.ApplyStartLocationShapeToMaterial"/>
    /// shape properties only. Idempotent when UC and material are stable.
    /// </summary>
    public static Report RebakeAllCommittedEffectMaterials(bool saveAssets)
    {
        var report = new Report();
        string root = Path.Combine(Application.dataPath, "Resources/Data/Effects");
        if (!Directory.Exists(root))
        {
            report.Errors.Add("missing directory " + root);
            return report;
        }

        string rootAsset = L2EffectMaterialUcResolver.EffectsRoot;
        foreach (string matDisk in Directory.EnumerateFiles(root, "*.mat", SearchOption.AllDirectories))
        {
            string rel = "Assets" + matDisk.Substring(Application.dataPath.Length).Replace('\\', '/');
            report.MatFilesScanned++;
            RebakeOneMatAsset(rel, report, saveAssets);
        }

        if (saveAssets && report.ShapeFieldsUpdated > 0)
        {
            AssetDatabase.SaveAssets();
        }

        return report;
    }

    public static bool RebakeOneMatAsset(string matAssetPath, Report report, bool saveAsset)
    {
        if (report == null)
        {
            throw new ArgumentNullException(nameof(report));
        }

        Material mat = AssetDatabase.LoadAssetAtPath<Material>(matAssetPath);
        if (mat == null)
        {
            report.Errors.Add(matAssetPath + ": could not load material");
            return false;
        }

        if (!TryResolveEmitterForMat(matAssetPath, out UcFileInfo info, out UcEmitterDefinition emitter, out string ucReason))
        {
            if (ucReason != null && ucReason.StartsWith("no matching", StringComparison.Ordinal))
            {
                report.MatsWithoutUc.Add(matAssetPath);
            }
            else
            {
                report.MatsWithUcButNoEmitter.Add(matAssetPath + " (" + ucReason + ")");
            }

            return false;
        }

        bool changed = ApplyShapeFieldsOnly(mat, emitter, info.ClassName);
        if (changed)
        {
            report.ShapeFieldsUpdated++;
            EditorUtility.SetDirty(mat);
            if (saveAsset)
            {
                AssetDatabase.SaveAssetIfDirty(mat);
            }
        }
        else
        {
            report.AlreadyMatched++;
        }

        return changed;
    }

    public static bool TryResolveEmitterForMat(
        string matAssetPath,
        out UcFileInfo fileInfo,
        out UcEmitterDefinition emitter,
        out string failureReason)
    {
        return L2EffectMaterialUcResolver.TryResolveEmitterForMatAsset(
            matAssetPath,
            out fileInfo,
            out emitter,
            out _,
            out failureReason);
    }

    /// <summary>Returns true if any shape property value changed.</summary>
    public static bool ApplyShapeFieldsOnly(
        Material material,
        UcEmitterDefinition emitter,
        string effectClassName)
    {
        if (material == null || emitter == null)
        {
            return false;
        }

        var before = SnapshotShape(material);
        L2EffectGeneratorMaterialConfigurator.ApplyStartLocationShapeToMaterial(
            material,
            emitter,
            effectClassName);
        var after = SnapshotShape(material);
        return !before.Equals(after);
    }

    struct ShapeSnapshot : IEquatable<ShapeSnapshot>
    {
        public bool HasHe;
        public float He;
        public bool HasFullTls;
        public float FullTls;
        public bool HasUsePolar;
        public float UsePolar;
        public bool HasSphere;
        public Vector4 Sphere;

        public bool Equals(ShapeSnapshot other)
        {
            return HasHe == other.HasHe &&
                   (!HasHe || Mathf.Approximately(He, other.He)) &&
                   HasFullTls == other.HasFullTls &&
                   (!HasFullTls || Mathf.Approximately(FullTls, other.FullTls)) &&
                   HasUsePolar == other.HasUsePolar &&
                   (!HasUsePolar || Mathf.Approximately(UsePolar, other.UsePolar)) &&
                   HasSphere == other.HasSphere &&
                   (!HasSphere || (Sphere - other.Sphere).sqrMagnitude < 1e-8f);
        }
    }

    static ShapeSnapshot SnapshotShape(Material material)
    {
        var snap = new ShapeSnapshot();
        if (material.HasProperty("_HeLocationShape"))
        {
            snap.HasHe = true;
            snap.He = material.GetFloat("_HeLocationShape");
        }

        if (material.HasProperty("_FullTlsShape"))
        {
            snap.HasFullTls = true;
            snap.FullTls = material.GetFloat("_FullTlsShape");
        }

        if (material.HasProperty("_UsePolar"))
        {
            snap.HasUsePolar = true;
            snap.UsePolar = material.GetFloat("_UsePolar");
        }

        if (material.HasProperty("_SphereRadiusRangeUc"))
        {
            snap.HasSphere = true;
            snap.Sphere = material.GetVector("_SphereRadiusRangeUc");
        }

        return snap;
    }
}
#endif