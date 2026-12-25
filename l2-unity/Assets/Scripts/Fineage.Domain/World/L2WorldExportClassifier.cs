using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;

public enum L2WorldExportResolution
{
    /// <summary>
    /// Live bake class that the shared bake input carries (Meta/&lt;tile&gt;.t3d or TerrainInfo0.txt).
    /// This is an inventory verdict, not a claim that the Unity scene contains the object: the tile
    /// prefab is written by the bake run, which is a separate step.
    /// </summary>
    Reconstructed,

    /// <summary>Supported feature deferred by design; the reason says why and what carries it instead.</summary>
    IntentionallyUnsupported,

    /// <summary>
    /// Not in the map, legitimately, so the bake has nothing to place and this never fails a tile.
    /// Two UE2 states land here: the editor deleted the object (<c>bDeleteMe</c> /
    /// <c>bPendingDelete</c>), or a property that decides placement is its class default
    /// <c>None</c> (an <c>AmbientSoundObject</c> with no <c>AmbientSound</c>, a <c>Brush</c> with no
    /// <c>CsgOper</c>, i.e. <c>CSG_Active</c>, which UE2 does not build into the BSP).
    /// The dump omits class-default properties and serializes <c>index: 0</c> only when it is
    /// explicit, so an absent property here means the default, not a missing field.
    /// </summary>
    NotInMap,

    /// <summary>Live data the bake cannot use: a dangling reference, or a shape that cannot be built.</summary>
    InvalidSource,
}

/// <summary>Exactly one verdict for one export of one original package.</summary>
public sealed class L2WorldExportClassification
{
    public string Package;
    public int ExportIndex;
    public int UeIndex;
    public string ObjectClass;
    public string Name;
    /// <summary>Property that decided the verdict (empty when the class itself decided it).</summary>
    public string Property;
    /// <summary>UE2 object path or raw dump reference the verdict is about.</summary>
    public string Reference;
    public L2WorldExportResolution Resolution;
    public string Reason;

    public string ToLine() =>
        "package=" + Package + " export=" + ExportIndex + " (" + ObjectClass + " " + Name + ")"
        + " property=" + (string.IsNullOrEmpty(Property) ? "-" : Property)
        + " reference=" + (string.IsNullOrEmpty(Reference) ? "-" : Reference)
        + " resolution=" + Resolution + " reason=" + Reason;
}

/// <summary>Height provenance of a package's TerrainInfo export.</summary>
public sealed class L2WorldTerrainProvenance
{
    public string Package;
    public string TerrainInfoExport;
    public int ExportIndex;
    public int TerrainMapIndex;
    /// <summary>Dotted UE2 path of TerrainMap, e.g. <c>Lobby_terrain_t.Height</c>.</summary>
    public string TerrainMapReference;
    /// <summary><c>import</c> (texture in another package) or <c>export</c> (texture in the level).</summary>
    public string TerrainMapKind;
    /// <summary>Heightmap BMP the bake reads, from the TerrainMap path, e.g. <c>.../lobby_terrain_t/Height.Height.bmp</c>.</summary>
    public string HeightBmpPath;
    public float ScaleX;
    public float ScaleY;
    public float ScaleZ;
    public int Sectors;
}

/// <summary>A <see cref="L2WorldExportResolution.Reconstructed"/> export the tile's bake input does not carry.</summary>
public sealed class L2WorldBakeInputGap
{
    public string Package;
    public int ExportIndex;
    public string ObjectClass;
    public string Name;
    public string Property;
    public string Reference;
    /// <summary>The gap is about live, reconstructed output, so it is never a deferred/deleted verdict.</summary>
    public L2WorldExportResolution Resolution = L2WorldExportResolution.Reconstructed;
    public string Reason;
}

public sealed class L2WorldBakeClassificationResult
{
    public string Package;
    public string DumpPath;
    /// <summary>False when the tile has no Meta t3d yet, so reconstructed exports reached no bake input.</summary>
    public bool BakeInputPresent = true;
    public readonly List<L2WorldExportClassification> Records = new List<L2WorldExportClassification>();
    public L2WorldTerrainProvenance Terrain;
    public readonly List<L2WorldBakeInputGap> InputGaps = new List<L2WorldBakeInputGap>();

    public int Count(L2WorldExportResolution resolution)
    {
        int n = 0;
        for (int i = 0; i < Records.Count; i++)
        {
            if (Records[i].Resolution == resolution)
                n++;
        }

        return n;
    }

    /// <summary>
    /// The one definition of "this tile baked": every export was classified (an unknown class
    /// throws and never reaches a result), no live export is broken, and every reconstructed live
    /// export reached the tile's bake input.
    /// <para>
    /// <see cref="L2WorldExportResolution.NotInMap"/> never fails a tile: the map legitimately has
    /// nothing there. <see cref="L2WorldExportResolution.IntentionallyUnsupported"/> never fails
    /// one either, because it states what carries the feature instead. Only broken live data
    /// (<see cref="L2WorldExportResolution.InvalidSource"/>) and a live export missing from the
    /// bake input do.
    /// </para>
    /// </summary>
    public bool Succeeded => InvalidSourceCount == 0 && InputGaps.Count == 0;

    /// <summary>Why <see cref="Succeeded"/> is false, first problem first; empty when it succeeded.</summary>
    public string FailureReason()
    {
        for (int i = 0; i < Records.Count; i++)
        {
            if (Records[i].Resolution == L2WorldExportResolution.InvalidSource)
                return "live export is broken: " + Records[i].ToLine();
        }

        if (InputGaps.Count > 0)
        {
            L2WorldBakeInputGap gap = InputGaps[0];
            return "reconstructed live export missing from the bake input: export=" + gap.ExportIndex
                + " (" + gap.ObjectClass + " " + gap.Name + ") property="
                + (string.IsNullOrEmpty(gap.Property) ? "-" : gap.Property) + " reference="
                + (string.IsNullOrEmpty(gap.Reference) ? "-" : gap.Reference) + " reason=" + gap.Reason;
        }

        return string.Empty;
    }

    public int InvalidSourceCount => Count(L2WorldExportResolution.InvalidSource);
}

/// <summary>
/// The bake input a tile actually has on disk (Meta/&lt;tile&gt;.t3d, Meta/TerrainInfo0.txt, and the
/// brush polygon file), read only to check that every reconstructed export reached it.
/// </summary>
public sealed class L2WorldBakeInputs
{
    public readonly HashSet<string> ActorNames = new HashSet<string>(StringComparer.Ordinal);
    public readonly HashSet<string> MovableStaticMeshArchiveActorNames =
        new HashSet<string>(StringComparer.Ordinal);
    public readonly HashSet<string> BrushModelNames = new HashSet<string>(StringComparer.Ordinal);
    public readonly List<string> Files = new List<string>();
    public string TerrainInfoText;
    public string T3dPath;
    public string TerrainInfoPath;
    /// <summary>
    /// Repository root when this input was built by <see cref="ForTile"/>. Gap reasons name files
    /// relative to it, so a committed report does not embed the checkout path.
    /// </summary>
    public string RepoRoot;
    /// <summary>Maps folder id (e.g. <c>l2_lobby</c>), not the unr package name.</summary>
    public string TileId;
    /// <summary>Set when <c>&lt;tile&gt;_MovableStaticMesh.bytes</c> exists but L2MS read fails.</summary>
    public string MovableStaticMeshArchiveReadError;
    /// <summary>
    /// The package the committed height sheet lives in, per the M1 manifest
    /// (<c>world/height-sources.tsv</c>), keyed by the official TerrainMap reference. The bake input
    /// may name this Fineage package instead of the official UTX package: e.g. the official
    /// <c>T_17_25.Height.17_25</c> is committed as
    /// <c>Assets/Resources/Data/Textures/T_17_25_Classic/Height.17_25.bmp</c>, so
    /// <c>T_17_25_Classic.Height.17_25</c> is a correct bake input. Empty when the manifest has no
    /// row for the tile.
    /// </summary>
    public string HeightSourcePackage;

    /// <summary>Height provenance rows from the M1 manifest, keyed by the official TerrainMap reference.</summary>
    public static Dictionary<string, string> LoadHeightSources(string manifestPath)
    {
        var rows = new Dictionary<string, string>(StringComparer.Ordinal);
        if (string.IsNullOrEmpty(manifestPath) || !File.Exists(manifestPath))
            return rows;

        using (var reader = new StreamReader(manifestPath))
        {
            string line;
            bool header = true;
            while ((line = reader.ReadLine()) != null)
            {
                if (line.Length == 0)
                    continue;
                if (header)
                {
                    header = false;
                    continue;
                }

                // bmp, reference, utx, utx_export_index, source, source_samples_sha256
                string[] columns = line.Split('\t');
                if (columns.Length < 2)
                    continue;
                string folder = Path.GetFileName(Path.GetDirectoryName(columns[0]) ?? string.Empty);
                if (folder.Length == 0)
                    continue;
                rows[columns[1]] = folder;
            }
        }

        return rows;
    }

    /// <summary>
    /// The tile's bake input exactly as the pipeline sees it. One factory for the editor bake, the
    /// report CLI and the tests, so a freshness check can never judge a different input than the bake.
    /// </summary>
    public static L2WorldBakeInputs ForTile(string repoRoot, string tileId)
    {
        string root = Path.GetFullPath(repoRoot);
        // The t3d path comes from the resolver, the one place a Meta placement dump is located.
        L2MetaDump dump = L2MetaDumpResolver.Resolve(root, tileId);
        string meta = dump.MetaFolder;
        L2WorldBakeInputs inputs = Load(
            dump.T3dPath,
            Path.GetFullPath(Path.Combine(meta, "TerrainInfo0.txt")));
        inputs.RepoRoot = root;
        inputs.TileId = tileId;

        LoadMovableStaticMeshArchive(root, tileId, inputs);

        string manifest = Path.Combine(
            root, "l2-unity", "docs", "interlude-ref", "world", "height-sources.tsv");
        Dictionary<string, string> heightSources = LoadHeightSources(manifest);
        if (heightSources.Count == 0)
            return inputs;

        L2WorldTerrainProvenance terrain = L2WorldExportClassifier.BuildTerrainProvenance(
            L2InterludeWorldPackage.Load(L2InterludeWorldTileCatalog.Resolve(tileId, root).DumpPath));
        if (terrain != null && heightSources.TryGetValue(terrain.TerrainMapReference, out string package))
            inputs.HeightSourcePackage = package;

        return inputs;
    }

    public static L2WorldBakeInputs Load(string t3dPath, string terrainInfoPath)
    {
        var inputs = new L2WorldBakeInputs { T3dPath = t3dPath, TerrainInfoPath = terrainInfoPath };

        if (!string.IsNullOrEmpty(t3dPath) && File.Exists(t3dPath))
        {
            inputs.Files.Add(t3dPath);
            ReadT3d(File.ReadAllText(t3dPath), inputs);
        }

        if (!string.IsNullOrEmpty(terrainInfoPath) && File.Exists(terrainInfoPath))
        {
            inputs.Files.Add(terrainInfoPath);
            inputs.TerrainInfoText = File.ReadAllText(terrainInfoPath);
        }

        return inputs;
    }

    static void LoadMovableStaticMeshArchive(string repoRoot, string tileId, L2WorldBakeInputs inputs)
    {
        string path = Path.Combine(
            repoRoot,
            "l2-unity",
            "Assets",
            "Resources",
            "Data",
            "Maps",
            tileId,
            tileId + "_MovableStaticMesh.bytes");
        if (!File.Exists(path))
            return;

        inputs.Files.Add(path);
        if (!L2MovableStaticMeshArchive.TryRead(File.ReadAllBytes(path), out L2MovableStaticMeshArchive.ReadResult parsed))
        {
            inputs.MovableStaticMeshArchiveReadError = string.IsNullOrEmpty(parsed?.Error)
                ? "L2MS read failed"
                : parsed.Error;
            return;
        }

        for (int i = 0; i < parsed.Records.Count; i++)
        {
            string name = parsed.Records[i].ActorName;
            if (!string.IsNullOrEmpty(name))
                inputs.MovableStaticMeshArchiveActorNames.Add(name);
        }
    }

    /// <summary>
    /// Path as it belongs in a committed reason: relative to the repo when this input knows the
    /// root, otherwise from <c>l2-unity/</c> if the file lives in the Unity tree. Never the
    /// checkout directory. "missing" when the path was not set.
    /// </summary>
    public string DescribePath(string path)
    {
        if (string.IsNullOrEmpty(path))
            return "missing";

        string normalized = path.Replace('\\', '/');
        if (!string.IsNullOrEmpty(RepoRoot))
        {
            string root = RepoRoot.Replace('\\', '/').TrimEnd('/');
            if (normalized.StartsWith(root + "/", StringComparison.Ordinal))
                return normalized.Substring(root.Length + 1);
        }

        const string unityRoot = "/l2-unity/";
        int at = normalized.IndexOf(unityRoot, StringComparison.Ordinal);
        if (at >= 0)
            return normalized.Substring(at + 1);

        return normalized;
    }

    static void ReadT3d(string text, L2WorldBakeInputs inputs)
    {
        using (var reader = new StringReader(text))
        {
            string line;
            while ((line = reader.ReadLine()) != null)
            {
                string trimmed = line.Trim();
                string head = null;
                if (trimmed.StartsWith("Begin Actor Class=", StringComparison.Ordinal))
                    head = "Begin Actor Class=";
                else if (trimmed.StartsWith("Begin LevelObject Class=", StringComparison.Ordinal))
                    head = "Begin LevelObject Class=";

                if (head != null)
                {
                    int nameAt = trimmed.IndexOf(" Name=", head.Length, StringComparison.Ordinal);
                    if (nameAt > 0)
                        inputs.ActorNames.Add(trimmed.Substring(nameAt + " Name=".Length).Trim());
                    continue;
                }

                if (trimmed.StartsWith("Begin Brush Name=", StringComparison.Ordinal))
                    inputs.BrushModelNames.Add(trimmed.Substring("Begin Brush Name=".Length).Trim());
            }
        }
    }

    /// <summary>TerrainMap= line the TerrainInfo parser reads, or null.</summary>
    public string TerrainMapReference()
    {
        if (string.IsNullOrEmpty(TerrainInfoText))
            return null;
        using (var reader = new StringReader(TerrainInfoText))
        {
            string line;
            while ((line = reader.ReadLine()) != null)
            {
                line = line.Trim();
                if (!line.StartsWith("TerrainMap=", StringComparison.Ordinal))
                    continue;
                string value = line.Substring("TerrainMap=".Length).Trim();
                value = value.Replace("Texture'", string.Empty).Replace("'", string.Empty);
                return value;
            }
        }

        return null;
    }
}

/// <summary>
/// One verdict per original export, from the lossless dump alone, so nothing can be dropped
/// quietly: the pipeline's consumable classes must carry their required references, deferred
/// classes must state a reason, and a class outside the table is a hard error naming the class.
/// Engine-free: the editor bake and <c>tools/client-domain.Tests</c> run this same code.
/// </summary>
public static class L2WorldExportClassifier
{
    enum Policy
    {
        Reconstructed,
        Unsupported,
    }

    sealed class ClassPolicy
    {
        public Policy Policy;
        public string Reason;
    }

    /// <summary>
    /// Class to how the shared tile bake treats it. A class that is not here throws: the table is
    /// the mechanism, so an unknown class means the table is stale and must be extended.
    /// </summary>
    static readonly Dictionary<string, ClassPolicy> PolicyByClass =
        new Dictionary<string, ClassPolicy>(StringComparer.Ordinal)
        {
            // --- carried by the shared bake (validated further per class below) ---
            { "StaticMeshActor", Reconstructed() },
            { "TerrainInfo", Reconstructed() },
            { "InterpolationPoint", Reconstructed() },
            { "AmbientSoundObject", Reconstructed() },
            { "MovableStaticMeshActor", Reconstructed() },
            { "Brush", Reconstructed() },
            { "Model", Reconstructed() },

            // --- UE2 payload the bake input already carries ---
            {
                "Polys", Unsupported(
                    "UE2 BSP polygon payload. The brush t3d block (Begin Brush/Begin PolyList) "
                    + "carries the polygon list from the owning Model; a separate Polys export has "
                    + "no actor reference and no bake consumer.")
            },
            {
                "StaticMeshInstance", Unsupported(
                    "UE2 per-actor static mesh instance descriptor (native render cache). "
                    + "Geometry comes from the StaticMeshActor's StaticMesh property and the FBX.")
            },
            {
                "TerrainSector", Unsupported(
                    "UE2 native terrain sector grid. The bake reads TerrainInfo (TerrainMap heightmap, "
                    + "TerrainScale, Layers, GeneratedSectorCounter) and builds one 256x256 terrain.")
            },

            // --- world presentation applied at runtime from the dump, not from the tile prefab ---
            {
                "LevelInfo", Unsupported(
                    "Level metadata (ambient vector/brightness). LoginVista.json carries it; "
                    + "L2LoginVista applies RenderSettings.ambient.")
            },
            {
                "LevelSummary", Unsupported(
                    "Map title string for the UnrealEd browser; the client shows its own window title.")
            },
            {
                "Level", Unsupported(
                    "Package-root actor that owns the level; it is the container, not geometry.")
            },
            {
                "ZoneInfo", Unsupported(
                    "Zone distance fog and terrain assignment. LoginVista.json carries the login zone; "
                    + "L2LoginVista applies RenderSettings fog.")
            },
            {
                "SkyZoneInfo", Unsupported(
                    "Sky zone camera state (pan speeds, lens flares, sky box). The sky mesh is placed "
                    + "by its StaticMeshActor; the runtime vista keeps the Unity skybox.")
            },
            {
                "NMovableSunLight", Unsupported(
                    "Directional sun. LoginVista.json carries rotation/hue/brightness; "
                    + "L2LoginVista applies them to the scene's directional light.")
            },
            {
                "NSun", Unsupported(
                    "Sun billboard actor. The sky is the Unity skybox plus the baked sky StaticMeshActor; "
                    + "a second sun sprite would be an invented HUD element.")
            },
            {
                "NMoon", Unsupported(
                    "Moon billboard actor. Same sky decision as NSun: no second billboard is spawned.")
            },

            // --- lighting / particles / animation state: deferred out of the tile prefab ---
            {
                "Light", Unsupported(
                    "Static light actor baked into UE2 lightmaps. The tile is lit by the scene sun/"
                    + "ambient; per-light Unity lights would not match the original lightmap.")
            },
            {
                "Spotlight", Unsupported(
                    "Static spotlight baked into UE2 lightmaps; same decision as Light.")
            },
            {
                "Emitter", Unsupported(
                    "Particle emitter actor. Deferred out of the tile prefab; OfficialWorldEmitterPlayback "
                    + "plays the official emitter assets at runtime.")
            },
            {
                "SpriteEmitter", Unsupported(
                    "Sprite particle sub-emitter. Deferred with Emitter; OfficialWorldEmitterPlayback "
                    + "plays the official emitter assets at runtime.")
            },
            {
                "BeamEmitter", Unsupported(
                    "Beam particle sub-emitter. Deferred with Emitter; OfficialWorldEmitterPlayback "
                    + "plays the official emitter assets at runtime.")
            },
            {
                "MeshEmitter", Unsupported(
                    "Mesh particle sub-emitter. Deferred with Emitter; OfficialWorldEmitterPlayback "
                    + "plays the official emitter assets at runtime.")
            },
            {
                "VertMeshEmitter", Unsupported(
                    "Vertex-mesh particle sub-emitter. Deferred with Emitter; "
                    + "OfficialWorldEmitterPlayback plays the official emitter assets at runtime.")
            },
            {
                "Mover", Unsupported(
                    "UE2 keyframed mover. Deferred: the bake does not generate mover animation.")
            },
            {
                "SceneManager", Unsupported(
                    "Matinee scene manager. The login camera is resolved through SceneManager Tag=Logon_Warp "
                    + "-> Actions[0] -> IntPoint by build_login_vista.py; no cutscene playback is baked.")
            },
            {
                "ActionMoveCamera", Unsupported(
                    "Matinee camera path action. Not played at login; the login camera is a single IntPoint.")
            },
            {
                "ActionWarp", Unsupported(
                    "Matinee warp action. Its IntPoint is resolved by build_login_vista.py into "
                    + "LoginVista.json; the action itself is not baked.")
            },

            // --- volumes, navigation and editor-only actors ---
            {
                "BlockingVolume", Unsupported(
                    "CSG blocking volume. Collision comes from the baked brushes; a second invisible "
                    + "collider set is not generated.")
            },
            {
                "PhysicsVolume", Unsupported(
                    "UE2 physics volume (water/gravity region). Runtime volumes are rebuilt from "
                    + "watervolumes.json by L2InterludeWaterVolumes, not from the tile prefab.")
            },
            {
                "DefaultPhysicsVolume", Unsupported(
                    "UE2 default physics volume for the level; no geometry and no bake consumer.")
            },
            {
                "WaterVolume", Unsupported(
                    "UE2 water volume. Runtime water is rebuilt from Meta/watervolumes.json by "
                    + "L2InterludeWaterVolumes.")
            },
            {
                "MusicVolume", Unsupported(
                    "Music trigger volume. Town music is chosen by zone in L2TownMusic, not by a baked "
                    + "trigger.")
            },
            {
                "ConvexVolume", Unsupported(
                    "UE2 convex visibility volume; render optimization state, not world geometry.")
            },
            {
                "AntiPortalActor", Unsupported(
                    "UE2 anti-portal used by the visibility system; render optimization state.")
            },
            {
                "ReachSpec", Unsupported(
                    "UE2 navigation reach spec between path nodes; the client has no UE2 navigation graph.")
            },
            {
                "PathNode", Unsupported(
                    "UE2 navigation path node; the client has no UE2 navigation graph.")
            },
            {
                "L2FogInfo", Unsupported(
                    "Lineage fog region. The login fog is the ZoneInfo distance fog in LoginVista.json.")
            },
            {
                "L2SeamlessInfo", Unsupported(
                    "Lineage seamless-zone marker; not present in Interlude gameplay content.")
            },
            {
                "LineagePlayerController", Unsupported(
                    "Serialized player controller state (camera/view target), not world content.")
            },
            {
                "Camera", Unsupported(
                    "UE2 viewport/player camera view state. The login camera is resolved from "
                    + "SceneManager Logon_Warp -> IntPoint (LoginVista.json); editor viewports are not baked.")
            },
            {
                "PlayerStart", Unsupported(
                    "UE2 spawn marker. The login spawn is the vista camera; the client spawns the "
                    + "character from server data.")
            },
            {
                "Projector", Unsupported(
                    "UE2 projector (decal/shadow texture). Deferred: the bake has no projector pass.")
            },
            {
                "AmbientSound", Unsupported(
                    "Sound cue object inside a sound package; the AmbientSoundObject that references it "
                    + "is baked, the cue itself is an audio asset.")
            },
        };

    static ClassPolicy Reconstructed() => new ClassPolicy { Policy = Policy.Reconstructed };

    static ClassPolicy Unsupported(string reason) =>
        new ClassPolicy { Policy = Policy.Unsupported, Reason = reason };

    /// <summary>Class names the table covers (for gap tests against the dump inventory).</summary>
    public static IReadOnlyCollection<string> KnownClasses => PolicyByClass.Keys;

    /// <summary>True when the bake claims to translate this class into a Unity asset.</summary>
    public static bool IsReconstructedClass(string objectClass)
    {
        return PolicyByClass.TryGetValue(objectClass, out ClassPolicy policy)
            && policy.Policy == Policy.Reconstructed;
    }

    /// <summary>
    /// Classifies every export of <paramref name="package"/> exactly once, then checks the tile's
    /// bake inputs (<paramref name="inputs"/>, may be null) carry every reconstructed export.
    /// </summary>
    public static L2WorldBakeClassificationResult Classify(
        L2InterludeWorldPackage package,
        L2WorldBakeInputs inputs)
    {
        if (package == null)
            throw new ArgumentNullException(nameof(package));

        var result = new L2WorldBakeClassificationResult
        {
            Package = package.Package,
            DumpPath = package.DumpPath,
        };

        // Model payload verdicts depend on the Brush that references them, so brush verdicts first.
        var brushVerdict = new Dictionary<int, L2WorldExportClassification>();
        for (int i = 0; i < package.Exports.Count; i++)
        {
            L2InterludeWorldExport export = package.Exports[i];
            if (string.Equals(export.Class, "Brush", StringComparison.Ordinal))
                brushVerdict[export.ExportIndex] = ClassifyBrush(package, export);
        }

        for (int i = 0; i < package.Exports.Count; i++)
        {
            L2InterludeWorldExport export = package.Exports[i];
            L2WorldExportClassification record;

            if (IsDeleted(export, out string deleteFlag))
            {
                record = NotInMap(package, export, deleteFlag,
                    "UE2 editor state (" + deleteFlag + "): the object was deleted from the map, "
                    + "so the bake has nothing to place");
            }
            else if (string.Equals(export.Class, "Brush", StringComparison.Ordinal))
            {
                record = brushVerdict[export.ExportIndex];
            }
            else if (string.Equals(export.Class, "Model", StringComparison.Ordinal))
            {
                record = ClassifyModel(package, export, brushVerdict);
            }
            else
            {
                record = ClassifyByPolicy(package, export);
            }

            result.Records.Add(record);
        }

        if (result.Records.Count != package.Exports.Count)
        {
            throw new InvalidOperationException(
                "classifier produced " + result.Records.Count + " verdicts for " + package.Exports.Count
                + " exports of " + package.Package + " (" + package.DumpPath + ")");
        }

        result.Terrain = BuildTerrainProvenance(package);
        if (inputs != null)
            FindInputGaps(package, result, inputs);

        return result;
    }

    static L2WorldExportClassification ClassifyByPolicy(
        L2InterludeWorldPackage package,
        L2InterludeWorldExport export)
    {
        if (!PolicyByClass.TryGetValue(export.Class, out ClassPolicy policy))
        {
            throw new InvalidOperationException(
                "no bake policy for class " + export.Class + " (package " + package.Package
                + ", export " + export.ExportIndex + " " + export.Name + "): add it to "
                + nameof(PolicyByClass) + " instead of dropping the export");
        }

        if (policy.Policy == Policy.Unsupported)
            return Unsupported(package, export, policy.Reason);

        switch (export.Class)
        {
            case "StaticMeshActor":
                return RequireObjectRef(package, export, "StaticMesh",
                    "a StaticMeshActor needs its StaticMesh property to place geometry");

            case "MovableStaticMeshActor":
                return RequireObjectRef(package, export, "StaticMesh",
                    "a MovableStaticMeshActor needs its StaticMesh property to place geometry");

            case "AmbientSoundObject":
                // AActor's AmbientSound property defaults to None; the dump omits class defaults, so
                // an absent AmbientSound is the default, not a broken field: the object contributes
                // no sound and the official ambient table simply has no row for it.
                if (!export.HasObjectProperty("AmbientSound") || export.ObjectReference("AmbientSound") == 0)
                {
                    return NotInMap(package, export, "AmbientSound",
                        "AmbientSoundObject has no AmbientSound (class default None): it places no "
                        + "sound, so the official ambient table has no row for it");
                }

                return RequireObjectRef(package, export, "AmbientSound",
                    "an AmbientSoundObject needs its AmbientSound property to place a sound");

            case "TerrainInfo":
                if (!export.HasObjectProperty("TerrainMap"))
                {
                    return Invalid(package, export, "TerrainMap", null,
                        "TerrainInfo has no TerrainMap property, so the heightmap is unknown");
                }

                if (export.ObjectReference("TerrainMap") == 0)
                {
                    return Invalid(package, export, "TerrainMap", export.ObjectReferenceText("TerrainMap"),
                        "TerrainMap is None, so the heightmap is unknown");
                }

                if (!HasVector(export, "TerrainScale"))
                {
                    return Invalid(package, export, "TerrainScale", null,
                        "TerrainInfo has no TerrainScale vector, so the terrain size is unknown");
                }

                if (export.IntValue("GeneratedSectorCounter") is int sectors && sectors <= 0)
                {
                    return Invalid(package, export, "GeneratedSectorCounter", null,
                        "GeneratedSectorCounter is " + sectors + ", so the 256-sector terrain grid is empty");
                }

                return Reconstructed(package, export, null,
                    "TerrainInfo0.txt: TerrainMap heightmap, TerrainScale, layers and sectors");

            case "InterpolationPoint":
                if (!HasVector(export, "Location"))
                {
                    return Invalid(package, export, "Location", null,
                        "an InterpolationPoint needs its Location to pose the camera");
                }

                return Reconstructed(package, export, null,
                    "t3d InterpolationPoint block (L2CameraBuilder builds the camera host from it)");

            default:
                return Reconstructed(package, export, null, "shared bake class");
        }
    }

    static L2WorldExportClassification ClassifyBrush(
        L2InterludeWorldPackage package,
        L2InterludeWorldExport export)
    {
        if (!export.HasProperty("CsgOper") || export.IntValue("CsgOper") is null)
        {
            // ABrush::CsgOper defaults to CSG_Active (0): the brush exists as a volume but UE2 does
            // not build it into the BSP, so there is no geometry to write. The dump omits defaults.
            return NotInMap(package, export, "CsgOper",
                "Brush has no CsgOper, i.e. the class default CSG_Active: it is a volume, not BSP "
                + "geometry, so the map does not contain it and the brush writer skips it");
        }

        if (!export.HasObjectProperty("Brush"))
        {
            return Invalid(package, export, "Brush", null,
                "Brush has no Brush (Model) reference, so its polygon list cannot be written");
        }

        int modelIndex = export.ObjectReference("Brush");
        string modelPath = package.ObjectPath(modelIndex);
        if (string.IsNullOrEmpty(modelPath))
        {
            return Invalid(package, export, "Brush", export.ObjectReferenceText("Brush"),
                "Brush references model index " + modelIndex + " which does not resolve in this package");
        }

        return Reconstructed(package, export, null,
            "brush t3d block (Begin Brush " + modelPath + "/Begin PolyList)");
    }

    static L2WorldExportClassification ClassifyModel(
        L2InterludeWorldPackage package,
        L2InterludeWorldExport export,
        Dictionary<int, L2WorldExportClassification> brushVerdict)
    {
        int ownerIndex = 0;
        for (int i = 0; i < package.Exports.Count; i++)
        {
            L2InterludeWorldExport candidate = package.Exports[i];
            if (!string.Equals(candidate.Class, "Brush", StringComparison.Ordinal))
                continue;
            if (candidate.ObjectReference("Brush") != export.UeIndex)
                continue;
            ownerIndex = candidate.ExportIndex;
            break;
        }

        if (ownerIndex == 0)
        {
            return Unsupported(package, export,
                "BSP model payload not referenced by any Brush actor in this package; nothing places it");
        }

        L2WorldExportClassification owner = brushVerdict[ownerIndex];
        if (owner.Resolution == L2WorldExportResolution.Reconstructed)
        {
            return Reconstructed(package, export, null,
                "BSP payload carried inside its Brush actor's t3d block (" + owner.Name + ")");
        }

        if (owner.Resolution != L2WorldExportResolution.InvalidSource)
        {
            // The owning brush is not in the map (deleted, or CSG_Active), so its BSP payload is
            // not in the map either: a consequence, not a second defect.
            return NotInMap(package, export, "Brush",
                "owned by " + owner.Name + ", which is not in the map (" + owner.Reason
                + "), so this payload is not written");
        }

        return Invalid(package, export, "Brush", owner.Name,
            "owned by " + owner.Name + ", which is broken (" + owner.Reason + "), so this payload is not written");
    }

    static L2WorldExportClassification RequireObjectRef(
        L2InterludeWorldPackage package,
        L2InterludeWorldExport export,
        string property,
        string why)
    {
        if (!export.HasObjectProperty(property))
        {
            return Invalid(package, export, property, null, why);
        }

        int index = export.ObjectReference(property);
        if (index == 0)
        {
            return Invalid(package, export, property, export.ObjectReferenceText(property),
                why + " (property is None)");
        }

        string path = package.QualifiedObjectPath(index);
        if (string.IsNullOrEmpty(path))
        {
            return Invalid(package, export, property, export.ObjectReferenceText(property),
                why + " (index " + index + " does not resolve in this package or its imports)");
        }

        return Reconstructed(package, export, path, "placed by the shared t3d static mesh path");
    }

    static bool IsDeleted(L2InterludeWorldExport export, out string flag)
    {
        if (export.BoolProperty("bDeleteMe"))
        {
            flag = "bDeleteMe";
            return true;
        }

        if (export.BoolProperty("bPendingDelete"))
        {
            flag = "bPendingDelete";
            return true;
        }

        flag = null;
        return false;
    }

    static bool HasVector(L2InterludeWorldExport export, string property)
    {
        return string.Equals((string)export.Property(property)?["struct"], "Vector", StringComparison.Ordinal)
               && export.Property(property)?["vector"] is Newtonsoft.Json.Linq.JObject;
    }

    static L2WorldExportClassification Reconstructed(
        L2InterludeWorldPackage package,
        L2InterludeWorldExport export,
        string reference,
        string reason)
    {
        return new L2WorldExportClassification
        {
            Package = package.Package,
            ExportIndex = export.ExportIndex,
            UeIndex = export.UeIndex,
            ObjectClass = export.Class,
            Name = export.Name,
            Reference = reference,
            Resolution = L2WorldExportResolution.Reconstructed,
            Reason = reason,
        };
    }

    static L2WorldExportClassification Unsupported(
        L2InterludeWorldPackage package,
        L2InterludeWorldExport export,
        string reason)
    {
        return new L2WorldExportClassification
        {
            Package = package.Package,
            ExportIndex = export.ExportIndex,
            UeIndex = export.UeIndex,
            ObjectClass = export.Class,
            Name = export.Name,
            Resolution = L2WorldExportResolution.IntentionallyUnsupported,
            Reason = reason,
        };
    }

    static L2WorldExportClassification Invalid(
        L2InterludeWorldPackage package,
        L2InterludeWorldExport export,
        string property,
        string reference,
        string reason)
    {
        return new L2WorldExportClassification
        {
            Package = package.Package,
            ExportIndex = export.ExportIndex,
            UeIndex = export.UeIndex,
            ObjectClass = export.Class,
            Name = export.Name,
            Property = property,
            Reference = reference,
            Resolution = L2WorldExportResolution.InvalidSource,
            Reason = reason,
        };
    }

    /// <summary>
    /// An object that is not in the map by design: the editor deleted it, or a placement property is
    /// its <c>None</c> default. Reported so the inventory stays complete; never an error.
    /// </summary>
    static L2WorldExportClassification NotInMap(
        L2InterludeWorldPackage package,
        L2InterludeWorldExport export,
        string property,
        string reason)
    {
        return new L2WorldExportClassification
        {
            Package = package.Package,
            ExportIndex = export.ExportIndex,
            UeIndex = export.UeIndex,
            ObjectClass = export.Class,
            Name = export.Name,
            Property = property,
            Resolution = L2WorldExportResolution.NotInMap,
            Reason = reason,
        };
    }

    /// <summary>
    /// Heightmap provenance of the package's TerrainInfo. The BMP path follows
    /// <c>TextureUtils.GetHeightMapPath</c> (package folder, <c>Height.&lt;name&gt;.bmp</c>), so a
    /// report shows the exact sheet the bake reads.
    /// </summary>
    public static L2WorldTerrainProvenance BuildTerrainProvenance(L2InterludeWorldPackage package)
    {
        L2InterludeWorldExport terrain = null;
        for (int i = 0; i < package.Exports.Count; i++)
        {
            if (!string.Equals(package.Exports[i].Class, "TerrainInfo", StringComparison.Ordinal))
                continue;
            if (terrain != null)
            {
                throw new InvalidOperationException(
                    "package " + package.Package + " has more than one TerrainInfo ("
                    + terrain.Name + ", " + package.Exports[i].Name + ") in " + package.DumpPath);
            }

            terrain = package.Exports[i];
        }

        if (terrain == null)
            return null;

        int index = terrain.ObjectReference("TerrainMap");
        string reference = package.QualifiedObjectPath(index);
        if (string.IsNullOrEmpty(reference))
        {
            throw new InvalidDataException(
                "package " + package.Package + ": TerrainInfo " + terrain.Name
                + " TerrainMap index " + index + " does not resolve to an object path (" + package.DumpPath + ")");
        }

        string[] parts = reference.Split('.');
        if (parts.Length < 2)
        {
            throw new InvalidDataException(
                "package " + package.Package + ": TerrainMap " + reference
                + " has no package.name, cannot derive the heightmap file (" + package.DumpPath + ")");
        }

        var provenance = new L2WorldTerrainProvenance
        {
            Package = package.Package,
            TerrainInfoExport = terrain.Name,
            ExportIndex = terrain.ExportIndex,
            TerrainMapIndex = index,
            TerrainMapReference = reference,
            TerrainMapKind = index > 0 ? "export" : "import",
            HeightBmpPath = "Assets/Resources/Data/Textures/" + parts[0] + "/Height." + parts[parts.Length - 1] + ".bmp",
            Sectors = terrain.IntValue("GeneratedSectorCounter") ?? 0,
        };

        if (terrain.Property("TerrainScale")?["vector"] is Newtonsoft.Json.Linq.JObject scale)
        {
            provenance.ScaleX = (float?)scale["x"] ?? 0f;
            provenance.ScaleY = (float?)scale["y"] ?? 0f;
            provenance.ScaleZ = (float?)scale["z"] ?? 0f;
        }

        return provenance;
    }

    static void FindInputGaps(
        L2InterludeWorldPackage package,
        L2WorldBakeClassificationResult result,
        L2WorldBakeInputs inputs)
    {
        if (inputs.Files.Count == 0)
        {
            throw new InvalidOperationException(
                "package " + package.Package + " has no bake input to check against (" + package.DumpPath + ")");
        }

        // Only the shared t3d is a completeness claim: the bake parses that file for every
        // reconstructed class. (The tile's Brush payload is written by the extract step, not
        // parsed by the tile bake, so a missing brush block is reported but not gated.)
        // No t3d at all is not "nothing to check": the tile has no bake input, so every
        // reconstructed live export is unreachable and the tile must fail rather than pass empty.
        if (string.IsNullOrEmpty(inputs.T3dPath) || !File.Exists(inputs.T3dPath))
        {
            result.BakeInputPresent = false;
            for (int i = 0; i < result.Records.Count; i++)
            {
                if (result.Records[i].Resolution != L2WorldExportResolution.Reconstructed)
                    continue;

                result.InputGaps.Add(Gap(package, result.Records[i], null,
                    "the tile has no Meta t3d at all (" + inputs.DescribePath(inputs.T3dPath)
                    + "): the shared bake has no input for this export"));
            }

            return;
        }

        // A gap means an object that IS in the map but did not reach the bake input. Every record
        // here is Reconstructed, i.e. live; NotInMap and deferred classes are not live output
        // and can never be a gap, which is why this only has to filter on the one resolution.
        for (int i = 0; i < result.Records.Count; i++)
        {
            L2WorldExportClassification record = result.Records[i];
            if (record.Resolution != L2WorldExportResolution.Reconstructed)
                continue;

            if (string.Equals(record.ObjectClass, "Model", StringComparison.Ordinal))
            {
                // The BSP payload is carried by the brush block named after the model export.
                if (!inputs.BrushModelNames.Contains(record.Name))
                {
                    result.InputGaps.Add(Gap(package, record, "Brush",
                        "the t3d has no Begin Brush " + record.Name
                        + "; the BSP payload of this brush would not be written"));
                }

                continue;
            }

            if (string.Equals(record.ObjectClass, "TerrainInfo", StringComparison.Ordinal))
            {
                string expected = result.Terrain?.TerrainMapReference;
                string actual = inputs.TerrainMapReference();
                if (string.IsNullOrEmpty(actual))
                {
                    result.InputGaps.Add(Gap(package, record, "TerrainMap",
                        "the TerrainInfo input has no TerrainMap= line (" + inputs.DescribePath(inputs.TerrainInfoPath)
                        + "); the terrain cannot be generated"));
                }
                else if (!TerrainMapMatches(inputs, expected, actual, out string why))
                {
                    result.InputGaps.Add(Gap(package, record, "TerrainMap", why));
                }

                continue;
            }

            if (string.Equals(record.ObjectClass, "MovableStaticMeshActor", StringComparison.Ordinal))
            {
                if (inputs.MovableStaticMeshArchiveActorNames.Contains(record.Name))
                    continue;

                string tile = string.IsNullOrEmpty(inputs.TileId) ? package.Package : inputs.TileId;
                string bytesFile = tile + "_MovableStaticMesh.bytes";
                string detail = !string.IsNullOrEmpty(inputs.MovableStaticMeshArchiveReadError)
                    ? bytesFile + " is unreadable (" + inputs.MovableStaticMeshArchiveReadError + ")"
                    : bytesFile + " has no row for " + record.Name;
                result.InputGaps.Add(Gap(package, record, null,
                    detail + "; the movable mesh would not spawn"));
                continue;
            }

            if (!inputs.ActorNames.Contains(record.Name))
            {
                result.InputGaps.Add(Gap(package, record, null,
                    "the t3d has no Begin Actor/LevelObject " + record.Name
                    + "; the shared bake would drop this export without a diagnostic"));
            }
        }
    }

    /// <summary>
    /// Whether the TerrainInfo input's TerrainMap names the sheet the dump's TerrainMap resolves to.
    /// Two names are legitimate: the dump's own reference, and the Fineage height package recorded in
    /// the M1 manifest for that sheet (<c>T_17_25.Height.17_25</c> decoded into
    /// <c>T_17_25_Classic</c>). Anything else means the terrain would come from another package.
    /// </summary>
    static bool TerrainMapMatches(
        L2WorldBakeInputs inputs,
        string dumpReference,
        string inputReference,
        out string why)
    {
        why = null;
        if (string.Equals(inputReference, dumpReference, StringComparison.Ordinal))
            return true;

        if (!string.IsNullOrEmpty(inputs.HeightSourcePackage))
        {
            // The input may name the Fineage height package: same "Height.<tile>" object, different
            // package folder (the official UTX sheet committed under Textures/<package>/).
            string inputPackage = PackageOf(inputReference);
            string dumpName = NameOf(dumpReference);
            if (string.Equals(inputPackage, inputs.HeightSourcePackage, StringComparison.Ordinal)
                && string.Equals(NameOf(inputReference), dumpName, StringComparison.Ordinal))
            {
                return true;
            }
        }

        why = "the bake input names TerrainMap '" + inputReference + "' but the dump names '"
            + dumpReference + "'"
            + (string.IsNullOrEmpty(inputs.HeightSourcePackage)
                ? string.Empty
                : " and the M1 height manifest records package '" + inputs.HeightSourcePackage + "'")
            + "; the heightmap would come from the wrong package";
        return false;
    }

    static string PackageOf(string reference)
    {
        int at = reference.IndexOf('.');
        return at > 0 ? reference.Substring(0, at) : reference;
    }

    static string NameOf(string reference)
    {
        int at = reference.LastIndexOf('.');
        return at >= 0 && at + 1 < reference.Length ? reference.Substring(at + 1) : reference;
    }

    static L2WorldBakeInputGap Gap(
        L2InterludeWorldPackage package,
        L2WorldExportClassification record,
        string property,
        string reason)
    {
        return new L2WorldBakeInputGap
        {
            Package = package.Package,
            ExportIndex = record.ExportIndex,
            ObjectClass = record.ObjectClass,
            Name = record.Name,
            Property = property,
            Reference = record.Reference,
            Reason = reason,
        };
    }

    /// <summary>Human-readable report (one line per export plus the terrain and input-gap sections).</summary>
    public static string Format(L2WorldBakeClassificationResult result)
    {
        var text = new StringBuilder();
        text.Append("package=").Append(result.Package)
            .Append(" exports=").Append(result.Records.Count)
            .Append(" reconstructed=").Append(result.Count(L2WorldExportResolution.Reconstructed))
            .Append(" unsupported=").Append(result.Count(L2WorldExportResolution.IntentionallyUnsupported))
            .Append(" not_in_map=").Append(result.Count(L2WorldExportResolution.NotInMap))
            .Append(" invalid=").Append(result.Count(L2WorldExportResolution.InvalidSource))
            .Append(" input_gaps=").Append(result.InputGaps.Count)
            .Append(" success=").Append(result.Succeeded ? "yes" : "no")
            .AppendLine();

        if (result.Terrain != null)
        {
            text.Append("terrain export=").Append(result.Terrain.ExportIndex)
                .Append(" ").Append(result.Terrain.TerrainInfoExport)
                .Append(" map=").Append(result.Terrain.TerrainMapReference)
                .Append(" (").Append(result.Terrain.TerrainMapKind).Append(')')
                .Append(" height=").Append(result.Terrain.HeightBmpPath)
                .Append(" scale=(")
                .Append(result.Terrain.ScaleX.ToString("0.###", CultureInfo.InvariantCulture)).Append(',')
                .Append(result.Terrain.ScaleY.ToString("0.###", CultureInfo.InvariantCulture)).Append(',')
                .Append(result.Terrain.ScaleZ.ToString("0.###", CultureInfo.InvariantCulture)).Append(')')
                .Append(" sectors=").Append(result.Terrain.Sectors)
                .AppendLine();
        }

        for (int i = 0; i < result.Records.Count; i++)
            text.AppendLine(result.Records[i].ToLine());

        for (int i = 0; i < result.InputGaps.Count; i++)
        {
            L2WorldBakeInputGap gap = result.InputGaps[i];
            text.Append("INPUT-GAP package=").Append(gap.Package)
                .Append(" export=").Append(gap.ExportIndex)
                .Append(" (").Append(gap.ObjectClass).Append(' ').Append(gap.Name).Append(')')
                .Append(" property=").Append(string.IsNullOrEmpty(gap.Property) ? "-" : gap.Property)
                .Append(" reference=").Append(string.IsNullOrEmpty(gap.Reference) ? "-" : gap.Reference)
                .Append(" reason=").Append(gap.Reason)
                .AppendLine();
        }

        return text.ToString();
    }
}
