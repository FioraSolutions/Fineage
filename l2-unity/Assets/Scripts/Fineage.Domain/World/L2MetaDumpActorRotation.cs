using System;
using System.Collections.Generic;
using System.IO;

/// <summary>
/// Which UE2 rotator field a StaticMeshActor bake poses with: retail uses
/// <c>SwayRotationOrig</c> when the mesh has <c>UStaticMesh.bSwayObject</c>, otherwise <c>Rotation</c>
/// (#2095). Legacy Phase A <c>.t3d</c> files that only wrote <c>SwayRotationOrig=</c> with the
/// <c>Rotation</c> export value fall back to that lone field.
/// </summary>
public static class L2MetaDumpActorRotation
{
    public const string MeshSwayTableFileName = "ue2-staticmesh-sway.tsv";
    static readonly string[] MeshSwayTableRelativeParts =
    {
        "StreamingAssets", "Data", "Meta", "World", MeshSwayTableFileName,
    };

    /// <summary>Absolute path of <c>ue2-staticmesh-sway.tsv</c> next to a tile's <c>Meta</c> folder.</summary>
    public static string MeshSwayTablePathFromMetaFolder(string metaFolder)
    {
        if (string.IsNullOrEmpty(metaFolder))
            throw new ArgumentException("Meta folder is empty", nameof(metaFolder));

        string mapsData = Path.GetFullPath(Path.Combine(metaFolder, "..", "..", ".."));
        string assets = Path.GetFullPath(Path.Combine(mapsData, "..", ".."));
        string root = Path.Combine(assets, Path.Combine(MeshSwayTableRelativeParts));
        return Path.GetFullPath(root);
    }

    /// <summary>
    /// Lowercased <c>package.mesh</c> → <c>bSwayObject</c>. Missing table or mesh names are errors
    /// (caller logs); a missing mesh row is treated as non-sway when <paramref name="logMissingRow"/> is null.
    /// </summary>
    public static Dictionary<string, bool> LoadMeshSwayFlags(string tablePath, Action<string> logMissingRow)
    {
        if (!File.Exists(tablePath))
            throw new FileNotFoundException("ue2 staticmesh sway table is missing: " + tablePath, tablePath);

        var flags = new Dictionary<string, bool>(StringComparer.OrdinalIgnoreCase);
        using (var reader = new StreamReader(tablePath))
        {
            string header = reader.ReadLine();
            if (header == null || !header.StartsWith("mesh\tpackage\tbSwayObject", StringComparison.Ordinal))
                throw new InvalidDataException("unexpected header in " + tablePath + ": " + header);

            int lineNumber = 1;
            string line;
            while ((line = reader.ReadLine()) != null)
            {
                lineNumber++;
                if (line.Length == 0)
                    continue;
                string[] cells = line.Split('\t');
                if (cells.Length != 5 || (cells[2] != "0" && cells[2] != "1"))
                    throw new InvalidDataException(tablePath + ":" + lineNumber + " unparseable row: " + line);
                string key = cells[0].Trim().ToLowerInvariant();
                flags[key] = cells[2] == "1";
            }
        }

        return flags;
    }

    public static bool TryGetMeshSways(
        IReadOnlyDictionary<string, bool> meshSways,
        string canonicalMesh,
        Action<string> logMissingRow,
        out bool meshSwaysObject)
    {
        meshSwaysObject = false;
        if (meshSways == null)
            return false;
        if (string.IsNullOrEmpty(canonicalMesh))
            return false;
        string key = canonicalMesh.Trim().ToLowerInvariant();
        if (meshSways.TryGetValue(key, out bool sways))
        {
            meshSwaysObject = sways;
            return true;
        }

        logMissingRow?.Invoke(
            "mesh " + canonicalMesh + " has no row in " + MeshSwayTableFileName + "; treating as non-sway");
        return false;
    }

    /// <summary>
    /// Bake rotator in UE units: <c>bSwayObject ? SwayRotationOrig : Rotation</c> with legacy single-field
    /// fallback when the generator only wrote one property (#2095).
    /// </summary>
    public static void ResolveBakeRotator(
        bool meshSways,
        bool hasRotation,
        int rotationPitch,
        int rotationYaw,
        int rotationRoll,
        bool hasSwayRotationOrig,
        int swayPitch,
        int swayYaw,
        int swayRoll,
        out int pitch,
        out int yaw,
        out int roll)
    {
        if (meshSways)
        {
            if (hasSwayRotationOrig)
            {
                pitch = swayPitch;
                yaw = swayYaw;
                roll = swayRoll;
                return;
            }

            if (hasRotation)
            {
                pitch = rotationPitch;
                yaw = rotationYaw;
                roll = rotationRoll;
                return;
            }
        }
        else
        {
            if (hasRotation)
            {
                pitch = rotationPitch;
                yaw = rotationYaw;
                roll = rotationRoll;
                return;
            }

            if (hasSwayRotationOrig)
            {
                pitch = swayPitch;
                yaw = swayYaw;
                roll = swayRoll;
                return;
            }
        }

        pitch = rotationPitch;
        yaw = rotationYaw;
        roll = rotationRoll;
    }

    public static int ResolveBakeYaw(
        bool meshSways,
        bool hasRotation,
        int rotationYaw,
        bool hasSwayRotationOrig,
        int swayYaw)
    {
        ResolveBakeRotator(
            meshSways,
            hasRotation,
            0,
            rotationYaw,
            0,
            hasSwayRotationOrig,
            0,
            swayYaw,
            0,
            out _,
            out int yaw,
            out _);
        return yaw;
    }
}