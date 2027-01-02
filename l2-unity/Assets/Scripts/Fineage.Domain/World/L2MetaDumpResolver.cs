using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;

/// <summary>Which Meta placement dump a tile carries.</summary>
public enum L2MetaDumpSource
{
    /// <summary>The tile has no t3d: it places no static mesh actors.</summary>
    None,

    /// <summary>The tile's <c>Meta/&lt;tile&gt;.t3d</c>, the only placement dump a tile keeps.</summary>
    T3d,
}

/// <summary>
/// One static mesh actor as a placement dump describes it. Only the fields that decide whether the
/// two dumps describe the same level are kept: the mesh the actor places, where it sits, and its
/// yaw. Scale, PrePivot and the flags are read by the bake from the chosen dump, not compared.
/// </summary>
public sealed class L2MetaDumpActor
{
    /// <summary>Canonical <c>package.mesh</c>, lowercased (a 3-segment group ref keeps package + leaf).</summary>
    public string Mesh;

    /// <summary>StaticMesh reference exactly as the t3d writes it (for <c>ue2-staticmesh-sway.tsv</c> lookup).</summary>
    public string MeshReference;

    public float X;
    public float Y;
    public float Z;

    /// <summary>Yaw in UE rotator units, reduced to one turn so two representations of a pose match.</summary>
    public int Yaw;

    /// <summary>Actor name as the dump writes it (the t3d actor name, or <c>json#N</c> for a JSON row).</summary>
    public string Name;

    /// <summary>Human-readable placement used by the conflict diff.</summary>
    public string Placement =>
        Mesh + " @(" + F(X) + "," + F(Y) + "," + F(Z) + ") yaw=" + Yaw.ToString(CultureInfo.InvariantCulture);

    static string F(float v) => v.ToString("0.###", CultureInfo.InvariantCulture);
}

/// <summary>
/// The single answer to "which Meta dump does this tile have", for every consumer: the editor
/// tile bake, <c>L2TileFaceAudit</c>, the material binder, <c>world-export-report</c>, the sway TSV
/// generator and the render parity report. No other code builds a path to a tile's Meta dump.
///
/// The t3d is the only placement dump. A tile that still carries the retired
/// <c>StaticMeshActor.json</c> sidecar <b>throws</b>, naming the tile, both paths and the actor
/// diff: a leftover sidecar is a second read path, not a fallback, so it can never silently win or
/// lose to the full level dump (#2064: `17_25` shipped 984 JSON rows against 981 t3d actors, and
/// the four actors the t3d was missing were the `SI_CH_ALL` torch posts and their flames).
/// </summary>
public sealed class L2MetaDump
{
    /// <summary>Two exports of one UWorld round differently (floats print ~1e-4 relative), so
    /// "same actor" is one world unit, not exact equality.</summary>
    public const float MatchToleranceUu = 1.0f;

    /// <summary>UE rotators are ints with 65536 per full turn and exporters disagree on the wrap.</summary>
    public const int RotatorUnits = 65536;

    /// <summary>
    /// A rotator that round-tripped through degrees (Phase A wrote <c>yaw</c> in degrees) is the
    /// same pose within ~3 units. Beyond this the actor really faces another way, so it is a
    /// conflict.
    /// </summary>
    public const int YawToleranceUnits = 4;

    public string TileId;
    public string MetaFolder;

    /// <summary>
    /// Absolute path of <c>Meta/&lt;tile&gt;.t3d</c>; null when the tile has none.
    /// </summary>
    public string T3dPath;

    /// <summary>
    /// Where <c>Meta/&lt;tile&gt;.t3d</c> would be, whether or not it exists. Only for a
    /// diagnostic ("tile has no dump at ..."): a reader uses <see cref="DumpPath"/>.
    /// </summary>
    public string ExpectedT3dPath;

    public L2MetaDumpSource DumpSource;

    /// <summary>
    /// The dump every consumer parses: the tile's t3d.
    /// Null when the tile has none (<c>DumpSource == None</c>).
    /// </summary>
    public string DumpPath;

    /// <summary>Actors the chosen dump describes, in dump order.</summary>
    public readonly List<L2MetaDumpActor> Actors = new List<L2MetaDumpActor>();

    /// <summary>Absolute path of the tile's <c>Meta</c> folder for a given sidecar file name.</summary>
    public string SidecarPath(string fileName) => Path.Combine(MetaFolder, fileName);

    /// <summary>True when the tile's bake input is the full level dump.</summary>
    public bool HasT3d => T3dPath != null;

    /// <summary>True when the tile carries a placement dump at all.</summary>
    public bool HasActors => DumpSource != L2MetaDumpSource.None;

    /// <summary>Package names the tile's actors reference, for a tile-scoped material bind.</summary>
    public HashSet<string> MeshPackages()
    {
        var packages = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        for (int i = 0; i < Actors.Count; i++)
        {
            string mesh = Actors[i].Mesh;
            int at = mesh.IndexOf('.');
            if (at > 0)
                packages.Add(mesh.Substring(0, at));
        }

        return packages;
    }

    public override string ToString() => TileId + " <- " + DumpSource;
}

/// <summary>
/// Resolves a tile's Meta placement dump and refuses a tile whose two dumps disagree.
/// Engine-free so the editor bake, <c>world-export-report</c> and the .NET tests share one rule.
/// </summary>
public static class L2MetaDumpResolver
{
    public const string T3dExtension = ".t3d";
    public const string LegacyJsonName = "StaticMeshActor.json";

    /// <summary>
    /// Resolves the tile's dump from the repository root. Throws
    /// <see cref="InvalidDataException"/> when both dumps exist and their actors differ.
    /// </summary>
    public static L2MetaDump Resolve(string repositoryRoot, string tileId)
    {
        if (string.IsNullOrEmpty(repositoryRoot))
            throw new ArgumentException("repository root is empty", nameof(repositoryRoot));
        if (string.IsNullOrEmpty(tileId))
            throw new ArgumentException("tile id is empty", nameof(tileId));

        string meta = Path.Combine(
            Path.GetFullPath(repositoryRoot), "l2-unity", "Assets", "Resources", "Data", "Maps", tileId, "Meta");
        return ResolveFromMetaFolder(meta, tileId);
    }

    /// <summary>
    /// Where the tile's dump is, without parsing it. Callers that only need the path (the editor
    /// asset-path helper, a manifest, a "does this tile have a dump" test) ask this instead of
    /// <see cref="ResolveFromMetaFolder"/>, which reads up to 3.4 MB of actors for a tile like
    /// <c>20_20</c>; the auto-bake window walks every tile, so that cost was paid per tile several
    /// times over. Still refuses a leftover sidecar, so a broken tile fails here too.
    /// </summary>
    public static L2MetaDump Locate(string metaFolder, string tileId)
    {
        if (string.IsNullOrEmpty(metaFolder))
            throw new ArgumentException("Meta folder is empty", nameof(metaFolder));
        if (string.IsNullOrEmpty(tileId))
            throw new ArgumentException("tile id is empty", nameof(tileId));

        string meta = Path.GetFullPath(metaFolder);
        string t3d = Path.Combine(meta, tileId + T3dExtension);
        string json = Path.Combine(meta, LegacyJsonName);

        var dump = new L2MetaDump
        {
            TileId = tileId,
            MetaFolder = meta,
            ExpectedT3dPath = t3d,
            T3dPath = File.Exists(t3d) ? t3d : null,
        };

        if (File.Exists(json))
            ThrowSidecarStillPresent(dump, json);

        dump.DumpSource = dump.T3dPath != null ? L2MetaDumpSource.T3d : L2MetaDumpSource.None;
        dump.DumpPath = dump.T3dPath;
        return dump;
    }

    /// <summary>
    /// Resolves from an already-known <c>.../Data/Maps/&lt;tile&gt;/Meta</c> folder. The single entry
    /// point for callers that work in asset paths (the editor) and for the tests.
    /// </summary>
    public static L2MetaDump ResolveFromMetaFolder(string metaFolder, string tileId)
    {
        L2MetaDump dump = Locate(metaFolder, tileId);
        if (dump.T3dPath != null)
        {
            string meshSwayPath = L2MetaDumpActorRotation.MeshSwayTablePathFromMetaFolder(metaFolder);
            var meshSways = L2MetaDumpActorRotation.LoadMeshSwayFlags(meshSwayPath, null);
            dump.Actors.AddRange(ReadT3dActors(dump.T3dPath, meshSways));
        }

        return dump;
    }

    /// <summary>
    /// The tile's t3d path, or a throw naming the tile and the path it expected. A baked tile
    /// always has its dump: "no file" is a missing bake input, never an empty level. Callers that
    /// legitimately have no dump (a tile that places no actors) must say so in data, not by
    /// omitting the file.
    /// </summary>
    public static string RequireT3dPath(L2MetaDump dump)
    {
        if (dump == null)
            throw new ArgumentNullException(nameof(dump));
        if (dump.T3dPath == null)
        {
            throw new FileNotFoundException(
                "tile '" + dump.TileId + "' has no Meta placement dump at '" + dump.ExpectedT3dPath
                + "'. Every baked tile keeps its actors in Meta/<tile>.t3d (#2064).",
                dump.ExpectedT3dPath);
        }

        return dump.T3dPath;
    }

    /// <summary>
    /// The actor diff between two dumps, or null when they describe the same placements.
    /// Public so the guard and the tests can report the same diff the resolver would throw.
    /// </summary>
    public static string DescribeActorDiff(
        IReadOnlyList<L2MetaDumpActor> left,
        IReadOnlyList<L2MetaDumpActor> right)
    {
        var unmatchedLeft = new List<L2MetaDumpActor>();
        var usedRight = new bool[right.Count];
        for (int i = 0; i < left.Count; i++)
        {
            int hit = -1;
            for (int j = 0; j < right.Count; j++)
            {
                if (usedRight[j] || !SamePlacement(left[i], right[j]))
                    continue;
                hit = j;
                break;
            }

            if (hit < 0)
                unmatchedLeft.Add(left[i]);
            else
                usedRight[hit] = true;
        }

        var unmatchedRight = new List<L2MetaDumpActor>();
        for (int j = 0; j < right.Count; j++)
        {
            if (!usedRight[j])
                unmatchedRight.Add(right[j]);
        }

        if (unmatchedLeft.Count == 0 && unmatchedRight.Count == 0)
            return null;

        var text = new StringBuilder();
        text.Append(left.Count).Append(" vs ").Append(right.Count).Append(" actor(s): ")
            .Append(unmatchedLeft.Count).Append(" only on the left, ")
            .Append(unmatchedRight.Count).Append(" only on the right");
        for (int i = 0; i < unmatchedLeft.Count; i++)
            text.Append("\n  left-only  ").Append(unmatchedLeft[i].Name).Append(": ").Append(unmatchedLeft[i].Placement);
        for (int i = 0; i < unmatchedRight.Count; i++)
            text.Append("\n  right-only ").Append(unmatchedRight[i].Name).Append(": ").Append(unmatchedRight[i].Placement);
        return text.ToString();
    }

    /// <summary>
    /// Refuses a tile that still carries the retired <c>Meta/StaticMeshActor.json</c> sidecar,
    /// naming the tile, both paths and the actor diff against the t3d. Public so the CI guard can
    /// report the same message the resolver throws.
    /// </summary>
    static void ThrowSidecarStillPresent(L2MetaDump dump, string jsonPath)
    {
        List<L2MetaDumpActor> fromJson = ReadJsonActors(jsonPath);
        string detail;
        if (dump.T3dPath != null)
        {
            string diff = DescribeActorDiff(ReadT3dActors(dump.T3dPath), fromJson);
            detail = diff != null
                ? "actor diff (t3d vs json): " + diff
                : "the sidecar describes the same actors as the t3d, so it is a redundant second "
                  + "read path";
        }
        else
        {
            detail = "the sidecar has " + fromJson.Count.ToString(CultureInfo.InvariantCulture)
                + " actor(s) but the tile has no t3d, so the bake input is missing";
        }

        throw new InvalidDataException(
            "tile '" + dump.TileId + "' still carries the retired Meta placement sidecar. "
            + "A tile keeps one dump: the t3d the bake parses. Delete the JSON and regenerate the "
            + "reports:\n"
            + "  t3d : " + (dump.T3dPath ?? "(missing)") + "\n"
            + "  json: " + jsonPath + "\n"
            + detail);
    }

    /// <summary>
    /// Same placement: same mesh (canonical <c>package.mesh</c>, case-insensitive), location within
    /// <see cref="L2MetaDump.MatchToleranceUu"/>, and the same yaw.
    ///
    /// Only yaw is compared: the bake poses an actor with <c>SwayRotationOrig</c> when its mesh has
    /// <c>bSwayObject</c> and <c>Rotation</c> otherwise (#2095), so the two dumps agree when their
    /// poses agree. Pitch and roll are not compared for the same reason a rotator may have
    /// round-tripped through degrees - and neither is compared to another actor's.
    /// </summary>
    public static bool SamePlacement(L2MetaDumpActor a, L2MetaDumpActor b)
    {
        if (!string.Equals(a.Mesh, b.Mesh, StringComparison.OrdinalIgnoreCase))
            return false;
        if (Math.Abs(a.X - b.X) > L2MetaDump.MatchToleranceUu
            || Math.Abs(a.Y - b.Y) > L2MetaDump.MatchToleranceUu
            || Math.Abs(a.Z - b.Z) > L2MetaDump.MatchToleranceUu)
            return false;
        return YawClose(a.Yaw, b.Yaw);
    }

    /// <summary>Two yaw values within <see cref="L2MetaDump.YawToleranceUnits"/> of one turn.</summary>
    public static bool YawClose(int a, int b)
    {
        int delta = Math.Abs(ReduceYaw(a) - ReduceYaw(b));
        if (delta > L2MetaDump.RotatorUnits / 2)
            delta = L2MetaDump.RotatorUnits - delta;
        return delta <= L2MetaDump.YawToleranceUnits;
    }

    static int ReduceYaw(int yaw)
    {
        int r = yaw % L2MetaDump.RotatorUnits;
        return r < 0 ? r + L2MetaDump.RotatorUnits : r;
    }

    /// <summary>Canonical <c>package.mesh</c> from a UE2 mesh reference (<c>Pkg.Group.Mesh</c> or <c>Pkg.Mesh</c>).</summary>
    public static string CanonicalMesh(string reference)
    {
        if (string.IsNullOrEmpty(reference))
            return string.Empty;

        string[] parts = reference.Split('.');
        if (parts.Length == 1)
            return parts[0].Trim().ToLowerInvariant();
        return (parts[0] + "." + parts[parts.Length - 1]).Trim().ToLowerInvariant();
    }

    // ---- t3d -------------------------------------------------------------------------------

    /// <summary>Static mesh actors of a full level dump, in file order.</summary>
    public static List<L2MetaDumpActor> ReadT3dActors(string t3dPath)
    {
        string metaFolder = Path.GetDirectoryName(t3dPath);
        string meshSwayPath = L2MetaDumpActorRotation.MeshSwayTablePathFromMetaFolder(metaFolder);
        var meshSways = L2MetaDumpActorRotation.LoadMeshSwayFlags(meshSwayPath, null);
        return ReadT3dActors(t3dPath, meshSways);
    }

    /// <summary>Static mesh actors of a full level dump, in file order.</summary>
    public static List<L2MetaDumpActor> ReadT3dActors(
        string t3dPath,
        IReadOnlyDictionary<string, bool> meshSways)
    {
        if (!File.Exists(t3dPath))
            throw new FileNotFoundException("tile t3d is missing: " + t3dPath, t3dPath);

        var actors = new List<L2MetaDumpActor>();
        using (var reader = new StreamReader(t3dPath))
        {
            string line;
            L2MetaDumpActor current = null;
            bool hasRotation = false;
            bool hasSwayRotationOrig = false;
            int rotationYaw = 0;
            int swayYaw = 0;
            int lineNumber = 0;
            while ((line = reader.ReadLine()) != null)
            {
                lineNumber++;
                string trimmed = line.Trim();

                if (trimmed.StartsWith("Begin Actor Class=StaticMeshActor Name=", StringComparison.Ordinal))
                {
                    current = new L2MetaDumpActor
                    {
                        Name = trimmed.Substring("Begin Actor Class=StaticMeshActor Name=".Length).Trim(),
                    };
                    hasRotation = false;
                    hasSwayRotationOrig = false;
                    rotationYaw = 0;
                    swayYaw = 0;
                    continue;
                }

                if (current == null)
                    continue;

                if (trimmed.StartsWith("End Actor", StringComparison.Ordinal))
                {
                    L2MetaDumpActorRotation.TryGetMeshSways(
                        meshSways,
                        current.MeshReference,
                        null,
                        out bool meshSwaysObject);
                    current.Yaw = L2MetaDumpActorRotation.ResolveBakeYaw(
                        meshSwaysObject,
                        hasRotation,
                        rotationYaw,
                        hasSwayRotationOrig,
                        swayYaw);
                    if (!string.IsNullOrEmpty(current.Mesh))
                        actors.Add(current);
                    current = null;
                    continue;
                }

                if (trimmed.StartsWith("StaticMesh=", StringComparison.Ordinal))
                {
                    string reference = ParseStaticMeshReference(trimmed, t3dPath, lineNumber);
                    current.MeshReference = reference;
                    current.Mesh = reference != null ? CanonicalMesh(reference) : null;
                }
                else if (trimmed.StartsWith("Location=", StringComparison.Ordinal))
                {
                    ReadVector(trimmed, out current.X, out current.Y, out current.Z);
                }
                else if (trimmed.StartsWith("SwayRotationOrig=", StringComparison.Ordinal))
                {
                    swayYaw = ReadYaw(trimmed);
                    hasSwayRotationOrig = true;
                }
                else if (trimmed.StartsWith("Rotation=", StringComparison.Ordinal))
                {
                    rotationYaw = ReadYaw(trimmed);
                    hasRotation = true;
                }
            }

            if (current != null)
            {
                throw new InvalidDataException(
                    "tile t3d " + t3dPath + " ends inside actor '" + current.Name
                    + "': the actor has no End Actor");
            }
        }

        return actors;
    }

    static string ParseStaticMeshReference(string line, string path, int lineNumber)
    {
        const string prefix = "StaticMesh=StaticMesh'";
        if (line == "StaticMesh=None")
            return null;
        if (line.StartsWith(prefix, StringComparison.Ordinal) && line.EndsWith("'", StringComparison.Ordinal))
            return line.Substring(prefix.Length, line.Length - prefix.Length - 1);

        throw new InvalidDataException(
            path + ":" + lineNumber + ": unparsed StaticMesh line: " + line);
    }

    static void ReadVector(string line, out float x, out float y, out float z)
    {
        x = y = z = 0f;
        int at = line.IndexOf("X=", StringComparison.Ordinal);
        if (at >= 0) x = ParseFloat(line, at + 2);
        at = line.IndexOf("Y=", StringComparison.Ordinal);
        if (at >= 0) y = ParseFloat(line, at + 2);
        at = line.IndexOf("Z=", StringComparison.Ordinal);
        if (at >= 0) z = ParseFloat(line, at + 2);
    }

    static int ReadYaw(string line)
    {
        int at = line.IndexOf("Yaw=", StringComparison.Ordinal);
        if (at < 0)
            return 0;
        int start = at + 4;
        int end = start;
        if (end < line.Length && (line[end] == '-' || line[end] == '+'))
            end++;
        while (end < line.Length && char.IsDigit(line[end]))
            end++;
        return int.TryParse(line.Substring(start, end - start), NumberStyles.Integer,
            CultureInfo.InvariantCulture, out int yaw)
            ? yaw
            : 0;
    }

    static float ParseFloat(string line, int start)
    {
        int end = start;
        if (end < line.Length && (line[end] == '-' || line[end] == '+'))
            end++;
        while (end < line.Length && (char.IsDigit(line[end]) || line[end] == '.'))
            end++;
        return float.TryParse(line.Substring(start, end - start), NumberStyles.Float,
            CultureInfo.InvariantCulture, out float value)
            ? value
            : 0f;
    }

    // ---- legacy JSON -----------------------------------------------------------------------

    /// <summary>
    /// Static mesh actors of the legacy <c>StaticMeshActor.json</c> sidecar. Its locations are
    /// tile-relative, so the file's own <c>x/y/z</c> origin is added: a reader that forgets the shift
    /// compares two different coordinate systems and sees a false conflict.
    /// </summary>
    public static List<L2MetaDumpActor> ReadJsonActors(string jsonPath)
    {
        if (!File.Exists(jsonPath))
            throw new FileNotFoundException("legacy placement sidecar is missing: " + jsonPath, jsonPath);

        Newtonsoft.Json.Linq.JObject root;
        using (var reader = new StreamReader(jsonPath))
        using (var json = new Newtonsoft.Json.JsonTextReader(reader))
        {
            json.DateParseHandling = Newtonsoft.Json.DateParseHandling.None;
            root = Newtonsoft.Json.Linq.JObject.Load(json);
        }

        float ox = (float?)root["x"] ?? 0f;
        float oy = (float?)root["y"] ?? 0f;
        float oz = (float?)root["z"] ?? 0f;

        var actors = new List<L2MetaDumpActor>();
        var meshes = root["staticMeshes"] as Newtonsoft.Json.Linq.JArray;
        if (meshes == null)
        {
            throw new InvalidDataException(
                "legacy placement sidecar " + jsonPath + " has no staticMeshes array");
        }

        for (int i = 0; i < meshes.Count; i++)
        {
            var mesh = meshes[i] as Newtonsoft.Json.Linq.JObject;
            if (mesh == null)
                continue;

            string reference = (string)mesh["staticMesh"];
            if (string.IsNullOrEmpty(reference))
                continue;

            actors.Add(new L2MetaDumpActor
            {
                // The sidecar keeps the actor name when it emitted one; index otherwise, so a
                // conflict diff still points at a concrete row.
                Name = (string)mesh["name"] ?? ("json#" + i.ToString(CultureInfo.InvariantCulture)),
                Mesh = CanonicalMesh(reference),
                X = ((float?)mesh["x"] ?? 0f) + ox,
                Y = ((float?)mesh["y"] ?? 0f) + oy,
                Z = ((float?)mesh["z"] ?? 0f) + oz,
                Yaw = (int?)mesh["yaw"] ?? 0,
            });
        }

        return actors;
    }
}
