using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Loads <c>MovableStaticMeshActor</c> rows from committed lossless world dumps
/// (<c>docs/interlude-ref/world/...</c>).
/// </summary>
public static class L2MovableStaticMeshCatalog
{
    public static IReadOnlyList<L2MovableStaticMeshRecord> FromPackage(L2InterludeWorldPackage package)
    {
        var list = new List<L2MovableStaticMeshRecord>();
        if (package?.Exports == null)
            return list;

        for (int i = 0; i < package.Exports.Count; i++)
        {
            L2InterludeWorldExport export = package.Exports[i];
            if (!string.Equals(export.Class, "MovableStaticMeshActor", System.StringComparison.Ordinal))
                continue;
            if (TryParseRecord(package, export, out L2MovableStaticMeshRecord record))
                list.Add(record);
        }

        return list;
    }

    public static IReadOnlyList<L2MovableStaticMeshRecord> FromLobbyDump(string repoRoot)
    {
        L2WorldTilePackage tile = L2InterludeWorldTileCatalog.Resolve(L2InterludeWorldTileCatalog.LobbyTileId, repoRoot);
        L2InterludeWorldPackage package = L2InterludeWorldPackage.Load(tile.DumpPath);
        return FromPackage(package);
    }

    public static bool TryParseRecord(
        L2InterludeWorldPackage package,
        L2InterludeWorldExport export,
        out L2MovableStaticMeshRecord record)
    {
        record = null;
        if (export == null)
            return false;

        string meshRef = L2InterludeWorldExportGeometry.ResolveStaticMeshRef(package, export);
        if (string.IsNullOrEmpty(meshRef))
            return false;
        if (!L2InterludeWorldExportGeometry.TryReadVectorUu(export, "Location", out Vector3 locationUu))
            return false;

        record = new L2MovableStaticMeshRecord
        {
            ActorName = export.Name,
            MeshRef = meshRef,
            LocationUu = locationUu,
            DrawScale = export.FloatValue("DrawScale") ?? 1f,
        };

        if (L2InterludeWorldExportGeometry.TryReadRotator(export, "Rotation", out L2UeRotatorInt rot))
        {
            record.RotationUu = rot;
            record.HasRotation = true;
        }

        if (L2InterludeWorldExportGeometry.TryReadVectorUu(export, "DrawScale3D", out Vector3 ds3))
        {
            record.DrawScale3D = ds3;
            record.HasDrawScale3D = true;
        }

        if (L2InterludeWorldExportGeometry.TryReadRotator(export, "L2RotatorRate", out L2UeRotatorInt rate))
            record.RotatorRate = rate;
        if (L2InterludeWorldExportGeometry.TryReadRotator(export, "L2RotatorMax", out L2UeRotatorInt max))
            record.RotatorMax = max;
        if (L2InterludeWorldExportGeometry.TryReadL2RotatorTime(export, "L2AccelRatio", out L2RotatorTime accel))
            record.AccelRatio = accel;

        bool useRandomStart = !export.HasProperty("bUseL2RotatorRandomStart")
            || export.BoolProperty("bUseL2RotatorRandomStart");
        if (useRandomStart)
            record.PhaseOffsetSeconds = DeterministicPhaseOffsetSeconds(export.Name);

        return true;
    }

    /// <summary>Stable phase seed from the actor name (class default enables random start).</summary>
    internal static float DeterministicPhaseOffsetSeconds(string actorName)
    {
        unchecked
        {
            int hash = 23;
            if (!string.IsNullOrEmpty(actorName))
            {
                for (int i = 0; i < actorName.Length; i++)
                    hash = hash * 31 + actorName[i];
            }

            hash &= 0x7FFFFFFF;
            return hash % 1000 / 1000f;
        }
    }
}