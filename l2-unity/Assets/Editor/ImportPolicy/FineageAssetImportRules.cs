#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Newtonsoft.Json.Linq;
using UnityEditor;
using UnityEngine;

/// <summary>
/// Loads <c>l2-unity/ImportPolicy/asset-import-rules.json</c> and resolves per-asset expectations.
/// </summary>
public static class FineageAssetImportRules
{
    const string RulesAssetPath = "Assets/../ImportPolicy/asset-import-rules.json";

    static RulesDocument _cached;
    static DateTime _cachedWriteUtc;

    public sealed class RulesDocument
    {
        public int version;
        public TextureScope textureScope;
        public DurationThresholds audioDurationSeconds;
        public RequiredReadableAsset[] requiredReadableAssets;
        public TextureRule[] textureRules;
        public MeshImporterPolicy meshImporter;
        public AudioRule[] audioRules;
    }

    [Serializable]
    public sealed class MeshImporterPolicy
    {
        public string[] pathGlobs;
        public string[] excludePathGlobs;
        public bool defaultReadable;
        public MeshReadableAllowlistEntry[] allowlist;
    }

    [Serializable]
    public sealed class MeshReadableAllowlistEntry
    {
        public string[] pathGlobs;
        public string reason;
    }

    /// <summary>
    /// The textures the policy governs. Read from the shared rules file so this class and
    /// <c>scripts/lib/asset_import_policy.py</c> cannot disagree about which files are checked (#2211).
    /// </summary>
    [Serializable]
    public sealed class TextureScope
    {
        public string[] pathGlobs;
        /// <summary>Vendor plugins whose metas belong to the plugin, not to this policy.</summary>
        public string[] excludePathGlobs;
        public string reason;
    }

    [Serializable]
    public sealed class DurationThresholds
    {
        public float streamingMin = 30f;
        public float compressedInMemoryMin = 3f;
    }

    [Serializable]
    public sealed class RequiredReadableAsset
    {
        public string assetPath;
        public string yamlField;
        public int expectedValue;
        public string reason;
    }

    [Serializable]
    public sealed class TextureRule
    {
        public string id;
        public string[] pathGlobs;
        public string[] excludePathGlobs;
        public string[] filenameGlobs;
        public bool requiresSourceAlpha;
        public bool readable;
        public bool mipmaps;
        public bool streamingMipmaps;
        public bool mipMapsPreserveCoverage;
        public string filterMode;
        public string npotScale;
        public string wrapMode;
        public PlatformEntry[] platforms;
    }

    [Serializable]
    public sealed class PlatformEntry
    {
        public string name;
        public bool overridden = true;
        public string format;
        public string compression;
        public int maxTextureSize = 2048;
    }

    [Serializable]
    public sealed class AudioRule
    {
        public string id;
        public string[] pathGlobs;
        public string[] excludePathGlobs;
        public string[] filenameGlobs;
        public string loadType;
        public string compressionFormat;
        public float quality;
        public bool loadInBackground;
        public bool forceToMono;
        /// <summary>
        /// Duration thresholds that override <see cref="loadType"/> and <see cref="quality"/>. Null when
        /// the rule does not declare them. <c>JsonUtility</c> always instantiates a nested [Serializable]
        /// object, so an absent key still produced an object carrying the field initializers — every rule
        /// then ran the 30 s/3 s thresholds and 287 clips got audio-default's values (#2211). Presence is
        /// decided from the raw JSON, the same way the Python checker reads it.
        /// </summary>
        public DurationOverrides durationOverrides;
    }

    [Serializable]
    public sealed class DurationOverrides
    {
        public float streamingMinSeconds = 30f;
        public float compressedInMemoryMinSeconds = 3f;
        public float streamingQuality = 0.7f;
        public float compressedInMemoryQuality = 0.65f;
    }

    public sealed class TextureExpectation
    {
        public string RuleId;
        public bool Readable;
        public bool Mipmaps;
        public bool StreamingMipmaps;
        public bool MipMapsPreserveCoverage;
        public FilterMode? FilterMode;
        public TextureImporterNPOTScale? NpotScale;
        public TextureWrapMode? WrapMode;
        public Dictionary<string, PlatformEntry> Platforms = new Dictionary<string, PlatformEntry>();
    }

    public sealed class AudioExpectation
    {
        public string RuleId;
        public AudioClipLoadType LoadType;
        public float Quality;
        public AudioCompressionFormat CompressionFormat;
        public bool LoadInBackground;
        public bool ForceToMono;
    }

    public sealed class MeshReadableExpectation
    {
        public bool Readable;
        public string AllowReason;
    }

    static string RulesPathOnDisk()
    {
        string projectRoot = Path.GetFullPath(Path.Combine(Application.dataPath, ".."));
        return Path.GetFullPath(Path.Combine(projectRoot, "ImportPolicy", "asset-import-rules.json"));
    }

    /// <summary>
    /// Rules JSON uses iPhone; newer Unity versions serialize buildTarget as iOS.
    /// </summary>
    static string TextureImporterPlatformName(string ruleName) =>
        ruleName switch
        {
            "iPhone" => "iPhone",
            "iOS" => "iPhone",
            _ => ruleName,
        };

    public static RulesDocument Load()
    {
        string path = RulesPathOnDisk();
        if (!File.Exists(path))
        {
            Debug.LogError("Fineage import policy rules file missing: " + path);
            return null;
        }

        DateTime writeUtc = File.GetLastWriteTimeUtc(path);
        if (_cached != null && writeUtc == _cachedWriteUtc)
            return _cached;

        string json = File.ReadAllText(path);
        var parsed = JsonUtility.FromJson<RulesWire>(json);
        if (parsed == null)
        {
            Debug.LogError("Fineage import policy rules failed to parse: " + path);
            return null;
        }

        _cached = parsed.ToDocument();
        HydrateTextureRuleMetadata(json, _cached.textureRules);
        HydrateAudioRuleMetadata(json, _cached.audioRules);
        _cachedWriteUtc = writeUtc;
        return _cached;
    }

    /// <summary>
    /// JsonUtility omits some optional texture rule flags; merge them from raw JSON by rule id.
    /// </summary>
    static void HydrateTextureRuleMetadata(string json, TextureRule[] rules)
    {
        if (rules == null || rules.Length == 0 || string.IsNullOrEmpty(json))
            return;
        JObject root;
        try
        {
            root = JObject.Parse(json);
        }
        catch
        {
            return;
        }

        var arr = root["textureRules"] as JArray;
        if (arr == null)
            return;

        var byId = new Dictionary<string, TextureRule>();
        foreach (var rule in rules)
        {
            if (rule != null && !string.IsNullOrEmpty(rule.id))
                byId[rule.id] = rule;
        }

        foreach (var tok in arr)
        {
            if (tok is not JObject obj)
                continue;
            string id = obj.Value<string>("id");
            if (string.IsNullOrEmpty(id) || !byId.TryGetValue(id, out var rule))
                continue;
            JToken requiresAlpha = obj["requiresSourceAlpha"];
            if (requiresAlpha != null && requiresAlpha.Type != JTokenType.Null)
                rule.requiresSourceAlpha = requiresAlpha.Value<bool>();
            JToken mipCov = obj["mipMapsPreserveCoverage"];
            if (mipCov != null && mipCov.Type != JTokenType.Null)
                rule.mipMapsPreserveCoverage = mipCov.Value<bool>();
        }
    }

    /// <summary>
    /// JsonUtility instantiates a nested [Serializable] object even when the key is absent, so
    /// <c>durationOverrides</c> was never null and every audio rule ran the thresholds. Only the raw JSON
    /// knows whether the rule declares them, and the checker reads the same key: clear the object when the
    /// key is missing, so C# and Python decide identically (#2211).
    /// </summary>
    static void HydrateAudioRuleMetadata(string json, AudioRule[] rules)
    {
        if (rules == null || rules.Length == 0 || string.IsNullOrEmpty(json))
            return;
        JObject root;
        try
        {
            root = JObject.Parse(json);
        }
        catch
        {
            return;
        }

        var arr = root["audioRules"] as JArray;
        if (arr == null)
            return;

        var byId = new Dictionary<string, AudioRule>();
        foreach (var rule in rules)
        {
            if (rule != null && !string.IsNullOrEmpty(rule.id))
                byId[rule.id] = rule;
        }

        foreach (var tok in arr)
        {
            if (tok is not JObject obj)
                continue;
            string id = obj.Value<string>("id");
            if (string.IsNullOrEmpty(id) || !byId.TryGetValue(id, out var rule))
                continue;
            JToken overrides = obj["durationOverrides"];
            if (overrides == null || overrides.Type == JTokenType.Null)
                rule.durationOverrides = null;
            JToken forceMono = obj["forceToMono"];
            if (forceMono != null && forceMono.Type != JTokenType.Null)
                rule.forceToMono = forceMono.Value<bool>();
            else
                rule.forceToMono = false;
        }
    }

    /// <summary>
    /// True when <paramref name="assetPath"/> is inside the policy scope declared by the shared rules.
    /// The one explicit exclusion is <c>textureScope.excludePathGlobs</c> (vendor plugins); everything
    /// else under the scope globs must resolve to a rule, and a miss is an error naming the path.
    /// </summary>
    public static bool IsInTextureScope(string assetPath)
    {
        var rules = Load();
        string[] scope = rules?.textureScope?.pathGlobs;
        if (scope == null || scope.Length == 0)
            throw new InvalidOperationException("import policy: textureScope.pathGlobs is missing from the rules file");
        string normalized = assetPath.Replace('\\', '/');
        if (!scope.Any(pattern => GlobMatch(normalized, pattern)))
            return false;
        string[] excluded = rules.textureScope.excludePathGlobs;
        return excluded == null || !excluded.Any(pattern => GlobMatch(normalized, pattern));
    }

    /// <summary>
    /// Resolve the rule for <paramref name="assetPath"/>. There is no "alpha unknown" state: every call
    /// either reads the source through <see cref="SourceAlpha"/> or fails naming the path (see #2211 —
    /// a fallback here silently picked the wrong rule for 1776 metas).
    ///
    /// <para>
    /// <c>null</c> means exactly one thing: the path is outside <c>textureScope</c>, i.e. it matches the
    /// scope's explicit <c>excludePathGlobs</c>. Inside the scope a miss is a concrete error naming the
    /// path and the rule that was rejected — never a silent skip, so a new asset folder cannot sit
    /// unimported until somebody notices the formats by hand.
    /// </para>
    /// </summary>
    public static TextureRule ResolveTextureRule(string assetPath)
    {
        var rules = Load();
        if (rules?.textureRules == null)
            return null;
        assetPath = assetPath.Replace('\\', '/');
        // Outside the shared scope (vendor plugins, non-texture assets): nothing to rule, exactly like
        // scripts/lib/asset_import_policy.in_texture_scope. Inside it, a miss is a concrete error.
        if (!IsInTextureScope(assetPath))
            return null;
        string rejected = null;
        foreach (var rule in rules.textureRules)
        {
            if (!RuleMatches(assetPath, rule.pathGlobs, rule.filenameGlobs, rule.excludePathGlobs))
                continue;
            if (rule.requiresSourceAlpha && !SourceAlphaOf(assetPath))
            {
                rejected ??= rule.id;
                continue;
            }

            return rule;
        }

        throw new InvalidOperationException(
            "import policy: no texture rule matched path=" + assetPath
            + " (scope=textureScope; rejected rule ids=" + (rejected ?? "<none>") + ")");
    }

    /// <summary>
    /// True when the texture behind <paramref name="assetPath"/> has a texel with alpha below 255.
    /// Thin pass-through so every caller goes through the one detector. A missing source is an error
    /// whose message names the asset path: the postprocessor and the tests both print only Message.
    /// </summary>
    public static bool SourceAlphaOf(string assetPath)
    {
        string onDisk = ToAbsoluteAssetPath(assetPath);
        if (string.IsNullOrEmpty(onDisk))
            throw new FileNotFoundException(
                "import policy: texture source is missing: " + assetPath, assetPath);
        try
        {
            return SourceAlpha.HasTransparentTexel(onDisk);
        }
        catch (InvalidDataException ex)
        {
            throw new InvalidDataException(ex.Message + " (import policy rule selection, path=" + assetPath + ")", ex);
        }
    }

    public static AudioRule ResolveAudioRule(string assetPath)
    {
        var rules = Load();
        if (rules?.audioRules == null)
            return null;
        assetPath = assetPath.Replace('\\', '/');
        foreach (var rule in rules.audioRules)
        {
            if (RuleMatches(assetPath, rule.pathGlobs, rule.filenameGlobs, rule.excludePathGlobs))
                return rule;
        }
        // No silent default: the shared rules must name every clip (the postprocessor logs this path).
        throw new InvalidOperationException("import policy: no audio rule matched path=" + assetPath);
    }

    public static TextureExpectation BuildTextureExpectation(TextureRule rule)
    {
        if (rule == null)
            return null;
        var expectation = new TextureExpectation
        {
            RuleId = rule.id,
            Readable = rule.readable,
            Mipmaps = rule.mipmaps,
            StreamingMipmaps = rule.streamingMipmaps,
            MipMapsPreserveCoverage = rule.mipMapsPreserveCoverage,
        };
        if (!string.IsNullOrEmpty(rule.filterMode))
            expectation.FilterMode = ParseFilterMode(rule.filterMode);
        if (!string.IsNullOrEmpty(rule.npotScale))
            expectation.NpotScale = ParseNpotScale(rule.npotScale);
        if (!string.IsNullOrEmpty(rule.wrapMode))
            expectation.WrapMode = ParseWrapMode(rule.wrapMode);
        if (rule.platforms != null)
        {
            foreach (var platform in rule.platforms)
                expectation.Platforms[platform.name] = platform;
        }
        return expectation;
    }

    public static AudioExpectation BuildAudioExpectation(AudioRule rule, string assetPath)
    {
        if (rule == null)
            return null;

        string loadTypeName = rule.loadType;
        float quality = rule.quality;
        bool loadInBackground = rule.loadInBackground;

        if (rule.durationOverrides != null)
        {
            float duration = EstimateAudioDurationSeconds(assetPath);
            if (duration >= 0f)
            {
                if (duration >= rule.durationOverrides.streamingMinSeconds)
                {
                    loadTypeName = "Streaming";
                    quality = rule.durationOverrides.streamingQuality;
                    loadInBackground = true;
                }
                else if (duration >= rule.durationOverrides.compressedInMemoryMinSeconds)
                {
                    loadTypeName = "CompressedInMemory";
                    quality = rule.durationOverrides.compressedInMemoryQuality;
                    loadInBackground = false;
                }
            }
        }

        return new AudioExpectation
        {
            RuleId = rule.id,
            LoadType = ParseAudioLoadType(loadTypeName),
            Quality = quality,
            CompressionFormat = ParseAudioCompression(rule.compressionFormat),
            LoadInBackground = loadInBackground,
            ForceToMono = rule.forceToMono,
        };
    }

    public static bool IsInMeshScope(string assetPath)
    {
        var rules = Load();
        var mesh = rules?.meshImporter;
        if (mesh?.pathGlobs == null || mesh.pathGlobs.Length == 0)
            return false;
        string normalized = assetPath.Replace('\\', '/');
        if (!mesh.pathGlobs.Any(pattern => GlobMatch(normalized, pattern)))
            return false;
        string[] excluded = mesh.excludePathGlobs;
        return excluded == null || !excluded.Any(pattern => GlobMatch(normalized, pattern));
    }

    public static MeshReadableExpectation BuildMeshReadableExpectation(string assetPath)
    {
        var rules = Load();
        var mesh = rules?.meshImporter;
        if (mesh == null)
            throw new InvalidOperationException("import policy: meshImporter section missing from rules file");
        assetPath = assetPath.Replace('\\', '/');
        if (!IsInMeshScope(assetPath))
            throw new InvalidOperationException("import policy: mesh path outside meshImporter scope: " + assetPath);

        if (mesh.allowlist != null)
        {
            foreach (var entry in mesh.allowlist)
            {
                if (entry?.pathGlobs == null)
                    continue;
                if (RuleMatches(assetPath, entry.pathGlobs, null, null))
                {
                    return new MeshReadableExpectation
                    {
                        Readable = true,
                        AllowReason = entry.reason,
                    };
                }
            }
        }

        return new MeshReadableExpectation
        {
            Readable = mesh.defaultReadable,
            AllowReason = null,
        };
    }

    public static void ApplyMeshReadableRule(ModelImporter importer, MeshReadableExpectation expectation)
    {
        importer.isReadable = expectation.Readable;
    }

    public static void ApplyTextureRule(TextureImporter importer, TextureExpectation expectation)
    {
        importer.isReadable = expectation.Readable;
        importer.mipmapEnabled = expectation.Mipmaps;
        importer.streamingMipmaps = expectation.StreamingMipmaps;
        // Coverage follows the rule, exactly like scripts/lib/asset_import_policy.py: a rule that does
        // not ask for it must switch it off. The importer used to leave whatever was there, so a texture
        // that moved off the cutout rule kept preserveCoverage 1 in the meta while the checker said 0
        // (789 metas, #2211).
        bool preserveCoverage = expectation.MipMapsPreserveCoverage && expectation.Mipmaps;
        if (expectation.Mipmaps && preserveCoverage)
        {
            // Coverage is preserved against the AlphaRef the cutout materials of this texture
            // test with (Shader.AlphaRef / 255), not a global 0.5. AlphaRef 0 (AlphaFunc
            // GREATER 0) has no coverage to preserve: the scale search cannot move it and ends
            // at its minimum, so every mip below mip0 quantizes to alpha 0 and the crown
            // vanishes past the first mip. Those textures keep plain mips, like the original.
            bool hasReference = L2AlphaTestReferenceIndex.TryGet(importer.assetPath, out float reference);
            if (!hasReference)
            {
                // Source alpha matched world-alpha-cutout, but no cutout material references
                // this texture — mip coverage is unused and must not stay at the 0.5 rule default (#2025).
                preserveCoverage = false;
            }
            else if (!L2AlphaTestReferenceIndex.PreservesCoverage(reference))
            {
                preserveCoverage = false;
                importer.alphaTestReferenceValue = reference;
            }
            else
            {
                importer.alphaTestReferenceValue = reference;
            }
        }

        importer.mipMapsPreserveCoverage = preserveCoverage;
        if (importer.mipmapEnabled && importer.mipMapsPreserveCoverage && importer.alphaTestReferenceValue <= 0f)
        {
            Debug.LogError("[AlphaRef] texture " + importer.assetPath
                + ": mip coverage preserved against reference 0 zeroes the alpha of every mip below mip0 "
                + "(foliage vanishes past the first mip); turn coverage off or set the material AlphaRef");
        }
        if (expectation.FilterMode.HasValue)
            importer.filterMode = expectation.FilterMode.Value;
        if (expectation.NpotScale.HasValue)
            importer.npotScale = expectation.NpotScale.Value;
        if (expectation.WrapMode.HasValue)
        {
            importer.wrapMode = expectation.WrapMode.Value;
        }

        // Only the platforms the rule declares. importer.textureCompression is deliberately not set: the
        // rule-level compression was written here while the checker never reads that key, so a clean
        // reserialize flipped the Default/Server blocks (0 -> 1 on 7684 textures, #2211). Those blocks
        // belong to the importer, not to the rule, so whatever they hold stays.
        foreach (var kvp in expectation.Platforms)
        {
            var platform = kvp.Value;
            string platformName = TextureImporterPlatformName(kvp.Key);
            var settings = importer.GetPlatformTextureSettings(platformName);
            settings.overridden = platform.overridden;
            settings.maxTextureSize = platform.maxTextureSize;
            settings.format = ParseTextureFormat(platform.format);
            settings.textureCompression = ParseTextureCompression(platform.compression);
            settings.crunchedCompression = false;
            importer.SetPlatformTextureSettings(settings);
        }
    }

    public static void ApplyAudioRule(AudioImporter importer, AudioExpectation expectation)
    {
        var settings = importer.defaultSampleSettings;
        settings.loadType = expectation.LoadType;
        settings.compressionFormat = expectation.CompressionFormat;
        settings.quality = expectation.Quality;
        settings.sampleRateSetting = AudioSampleRateSetting.PreserveSampleRate;
        importer.defaultSampleSettings = settings;
        importer.loadInBackground = expectation.LoadInBackground;
        importer.forceToMono = expectation.ForceToMono;
    }

    static bool RuleMatches(string assetPath, string[] pathGlobs, string[] filenameGlobs, string[] excludePathGlobs = null)
    {
        if (pathGlobs == null || !pathGlobs.Any(g => GlobMatch(assetPath, g)))
            return false;
        if (excludePathGlobs != null && excludePathGlobs.Any(g => GlobMatch(assetPath, g)))
            return false;
        if (filenameGlobs == null || filenameGlobs.Length == 0)
            return true;
        string fileName = Path.GetFileName(assetPath);
        return filenameGlobs.Any(g => GlobMatch(fileName, g));
    }

    static string ToAbsoluteAssetPath(string assetPath)
    {
        if (string.IsNullOrEmpty(assetPath))
            return null;
        string combined = Path.GetFullPath(Path.Combine(Application.dataPath, "..", assetPath));
        return File.Exists(combined) ? combined : null;
    }

    static bool GlobMatch(string text, string pattern)
    {
        // fnmatch-style: * only.
        var rx = "^" + System.Text.RegularExpressions.Regex.Escape(pattern).Replace("\\*", ".*") + "$";
        return System.Text.RegularExpressions.Regex.IsMatch(text, rx, System.Text.RegularExpressions.RegexOptions.IgnoreCase);
    }

    static FilterMode ParseFilterMode(string name) =>
        name switch
        {
            "Point" => FilterMode.Point,
            "Bilinear" => FilterMode.Bilinear,
            "Trilinear" => FilterMode.Trilinear,
            _ => throw new ArgumentException("Unknown filterMode: " + name),
        };

    static TextureImporterNPOTScale ParseNpotScale(string name) =>
        name switch
        {
            "None" => TextureImporterNPOTScale.None,
            "ToNearest" => TextureImporterNPOTScale.ToNearest,
            "ToLarger" => TextureImporterNPOTScale.ToLarger,
            "ToSmaller" => TextureImporterNPOTScale.ToSmaller,
            _ => throw new ArgumentException("Unknown npotScale: " + name),
        };

    static TextureWrapMode ParseWrapMode(string name) =>
        name switch
        {
            "Repeat" => TextureWrapMode.Repeat,
            "Clamp" => TextureWrapMode.Clamp,
            "Mirror" => TextureWrapMode.Mirror,
            "MirrorOnce" => TextureWrapMode.MirrorOnce,
            _ => throw new ArgumentException("Unknown wrapMode: " + name),
        };

    static TextureImporterFormat ParseTextureFormat(string name) =>
        name switch
        {
            "RGBA32" => TextureImporterFormat.RGBA32,
            "DXT1" => TextureImporterFormat.DXT1,
            "DXT5" => TextureImporterFormat.DXT5,
            "BC4" => TextureImporterFormat.BC4,
            "BC5" => TextureImporterFormat.BC5,
            "BC6H" => TextureImporterFormat.BC6H,
            "BC7" => TextureImporterFormat.BC7,
            "ASTC_4x4" => TextureImporterFormat.ASTC_4x4,
            "ASTC_5x5" => TextureImporterFormat.ASTC_5x5,
            "ASTC_6x6" => TextureImporterFormat.ASTC_6x6,
            "ASTC_8x8" => TextureImporterFormat.ASTC_8x8,
            "ETC2_RGBA8" => TextureImporterFormat.ETC2_RGBA8,
            _ => throw new ArgumentException("Unknown texture format: " + name),
        };

    static TextureImporterCompression ParseTextureCompression(string name) =>
        name switch
        {
            "Uncompressed" => TextureImporterCompression.Uncompressed,
            "Compressed" => TextureImporterCompression.Compressed,
            "CompressedHQ" => TextureImporterCompression.CompressedHQ,
            _ => throw new ArgumentException("Unknown texture compression: " + name),
        };

    static AudioClipLoadType ParseAudioLoadType(string name) =>
        name switch
        {
            "DecompressOnLoad" => AudioClipLoadType.DecompressOnLoad,
            "CompressedInMemory" => AudioClipLoadType.CompressedInMemory,
            "Streaming" => AudioClipLoadType.Streaming,
            _ => throw new ArgumentException("Unknown audio loadType: " + name),
        };

    static AudioCompressionFormat ParseAudioCompression(string name) =>
        name switch
        {
            "PCM" => AudioCompressionFormat.PCM,
            "Vorbis" => AudioCompressionFormat.Vorbis,
            "ADPCM" => AudioCompressionFormat.ADPCM,
            _ => throw new ArgumentException("Unknown audio compression: " + name),
        };

    static float EstimateAudioDurationSeconds(string assetPath)
    {
        string fullPath = Path.GetFullPath(assetPath);
        if (!File.Exists(fullPath))
            fullPath = Path.GetFullPath(Path.Combine(Application.dataPath, "..", assetPath));
        if (!File.Exists(fullPath))
            return -1f;

        string ext = Path.GetExtension(fullPath).ToLowerInvariant();
        if (ext == ".wav")
            return ReadWavDurationSeconds(fullPath);
        if (ext == ".ogg")
            return ReadOggDurationSeconds(fullPath);
        return -1f;
    }

    static float ReadWavDurationSeconds(string path)
    {
        try
        {
            using var stream = File.OpenRead(path);
            using var reader = new BinaryReader(stream);
            if (new string(reader.ReadChars(4)) != "RIFF")
                return -1f;
            reader.ReadInt32();
            if (new string(reader.ReadChars(4)) != "WAVE")
                return -1f;
            int sampleRate = 0;
            int channels = 0;
            int bits = 0;
            long dataBytes = 0;
            while (stream.Position < stream.Length)
            {
                string chunkId = new string(reader.ReadChars(4));
                int chunkSize = reader.ReadInt32();
                if (chunkId == "fmt ")
                {
                    reader.ReadInt16();
                    channels = reader.ReadInt16();
                    sampleRate = reader.ReadInt32();
                    reader.ReadInt32();
                    reader.ReadInt16();
                    bits = reader.ReadInt16();
                    int remaining = chunkSize - 16;
                    if (remaining > 0)
                        reader.ReadBytes(remaining);
                }
                else if (chunkId == "data")
                {
                    dataBytes = chunkSize;
                    break;
                }
                else
                {
                    stream.Seek(chunkSize, SeekOrigin.Current);
                }
            }
            if (sampleRate <= 0 || channels <= 0 || bits <= 0 || dataBytes <= 0)
                return -1f;
            double bytesPerSecond = sampleRate * channels * (bits / 8.0);
            return (float)(dataBytes / bytesPerSecond);
        }
        catch
        {
            return -1f;
        }
    }

    static float ReadOggDurationSeconds(string path)
    {
        // Duration decides which duration override applies, so "unknown" cannot silently mean "short".
        // Read the ident header from the first page (offsets are relative to the page, after the 27-byte
        // header and the segment table), and the sample count from the last page's granule position.
        try
        {
            byte[] data = File.ReadAllBytes(path);
            if (data.Length < 28 || data[0] != (byte)'O' || data[1] != (byte)'g' || data[2] != (byte)'g' || data[3] != (byte)'S')
                return -1f;

            int segments = data[26];
            int packet = 27 + segments; // page header (27) + segment table; the ident packet follows
            if (packet + 16 > data.Length)
                return -1f;
            // Vorbis ident packet: 0x01, "vorbis", version(4), channels(1), sample rate(4).
            if (data[packet] != 1
                || data[packet + 1] != (byte)'v' || data[packet + 2] != (byte)'o'
                || data[packet + 3] != (byte)'r' || data[packet + 4] != (byte)'b'
                || data[packet + 5] != (byte)'i' || data[packet + 6] != (byte)'s')
                return -1f;
            long rate = BitConverter.ToUInt32(data, packet + 12);
            if (rate <= 0)
                return -1f;

            long granule = -1;
            for (int i = data.Length - 4; i >= 0; i--)
            {
                if (data[i] != (byte)'O' || data[i + 1] != (byte)'g' || data[i + 2] != (byte)'g' || data[i + 3] != (byte)'S')
                    continue;
                if (i + 14 > data.Length)
                    continue;
                long candidate = BitConverter.ToInt64(data, i + 6);
                if (candidate < 0)
                    continue;
                granule = candidate;
                break;
            }

            if (granule <= 0)
                return -1f;
            return (float)((double)granule / rate);
        }
        catch
        {
            return -1f;
        }
    }

    [Serializable]
    sealed class RulesWire
    {
        public int version;
        // Must be on the wire class too: JsonUtility fills only declared fields, so a member that lives
        // on RulesDocument alone silently loads as null.
        public TextureScope textureScope;
        public DurationThresholds audioDurationSeconds;
        public RequiredReadableAsset[] requiredReadableAssets;
        public TextureRule[] textureRules;
        public MeshImporterPolicy meshImporter;
        public AudioRule[] audioRules;

        public RulesDocument ToDocument() => new RulesDocument
        {
            version = version,
            textureScope = textureScope,
            audioDurationSeconds = audioDurationSeconds,
            requiredReadableAssets = requiredReadableAssets,
            textureRules = textureRules,
            meshImporter = meshImporter,
            audioRules = audioRules,
        };
    }
}
#endif