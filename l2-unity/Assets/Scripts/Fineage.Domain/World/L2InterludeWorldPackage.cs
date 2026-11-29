using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.IO.Compression;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

/// <summary>
/// One Interlude world package as dumped by <c>ExportPackageProperties.java</c>
/// (<c>l2-unity/docs/interlude-ref/world/**/&lt;package&gt;.unr.json[.gz]</c>). Every export and
/// every property is preserved; this type only adds the lookups the bake needs: the UE2
/// object path of a reference and the scalar/vector reads of a property.
/// Engine-free on purpose (no UnityEngine): the same code runs in the editor bake and in
/// <c>tools/client-domain.Tests</c>, so the classification cannot drift from the tests.
/// </summary>
public sealed class L2InterludeWorldPackage
{
    public string Package;
    public string DumpPath;
    public int ExportCount;
    public int ImportCount;
    public readonly List<L2InterludeWorldExport> Exports = new List<L2InterludeWorldExport>();
    public readonly List<L2InterludeWorldImport> Imports = new List<L2InterludeWorldImport>();

    /// <summary>UE2 object index (1-based) to export. Positive indices address this table.</summary>
    readonly Dictionary<int, L2InterludeWorldExport> _byUeIndex = new Dictionary<int, L2InterludeWorldExport>();

    /// <summary>Loads a lossless world dump. Gzip is detected from the magic bytes, not the extension.</summary>
    public static L2InterludeWorldPackage Load(string path)
    {
        if (string.IsNullOrEmpty(path))
            throw new ArgumentException("world dump path is empty", nameof(path));
        if (!File.Exists(path))
            throw new FileNotFoundException("world dump is missing: " + path, path);

        JObject root;
        using (FileStream fs = File.OpenRead(path))
        using (Stream stream = LooksGzipped(fs)
                   ? (Stream)new GZipStream(fs, CompressionMode.Decompress)
                   : fs)
        using (var reader = new StreamReader(stream))
        using (var json = new JsonTextReader(reader))
        {
            json.DateParseHandling = DateParseHandling.None;
            root = JObject.Load(json);
        }

        var dump = new L2InterludeWorldPackage
        {
            Package = (string)root["package"],
            DumpPath = path,
            ExportCount = (int?)root["export_count"] ?? 0,
            ImportCount = (int?)root["import_count"] ?? 0,
        };

        if (string.IsNullOrEmpty(dump.Package))
            throw new InvalidDataException("world dump has no package name: " + path);

        if (root["imports"] is JArray imports)
        {
            for (int i = 0; i < imports.Count; i++)
                dump.Imports.Add(new L2InterludeWorldImport(imports[i] as JObject, i));
        }

        if (root["exports"] is JArray exports)
        {
            foreach (JToken token in exports)
            {
                if (token is not JObject obj)
                    continue;
                var export = new L2InterludeWorldExport(obj);
                dump.Exports.Add(export);
                dump._byUeIndex[export.ExportIndex + 1] = export;
            }
        }

        if (dump.Exports.Count != dump.ExportCount)
        {
            throw new InvalidDataException(
                "world dump " + dump.Package + " declares export_count " + dump.ExportCount
                + " but carries " + dump.Exports.Count + " exports (" + path + ")");
        }

        return dump;
    }

    static bool LooksGzipped(FileStream fs)
    {
        int a = fs.ReadByte();
        int b = fs.ReadByte();
        fs.Position = 0;
        return a == 0x1f && b == 0x8b;
    }

    /// <summary>Export by UE2 object index (1-based, as stored in object references).</summary>
    public L2InterludeWorldExport FindByUeIndex(int ueIndex)
    {
        _byUeIndex.TryGetValue(ueIndex, out L2InterludeWorldExport export);
        return export;
    }

    public L2InterludeWorldExport FindByName(string name)
    {
        for (int i = 0; i < Exports.Count; i++)
        {
            if (string.Equals(Exports[i].Name, name, StringComparison.Ordinal))
                return Exports[i];
        }

        return null;
    }

    /// <summary>Import by UE2 negative index (-1 is imports[0]).</summary>
    public L2InterludeWorldImport ImportAt(int negativeIndex)
    {
        int slot = -negativeIndex - 1;
        return slot >= 0 && slot < Imports.Count ? Imports[slot] : null;
    }

    /// <summary>
    /// UE2 dotted object path of a reference (<paramref name="objectIndex"/> is 1-based:
    /// positive = export in this package, negative = import). Returns null for 0 (None) and
    /// for an index that does not resolve.
    /// </summary>
    public string ObjectPath(int objectIndex)
    {
        if (objectIndex == 0)
            return null;

        var parts = new List<string>();
        var seen = new HashSet<int>();
        int current = objectIndex;
        while (current != 0 && seen.Add(current))
        {
            if (current > 0)
            {
                L2InterludeWorldExport export = FindByUeIndex(current);
                if (export == null)
                    return null;
                parts.Add(export.Name ?? string.Empty);
                current = export.OuterIndex;
                continue;
            }

            L2InterludeWorldImport import = ImportAt(current);
            if (import == null)
                return null;
            parts.Add(import.ObjectName ?? string.Empty);
            current = import.PackageIndex;
        }

        parts.Reverse();
        var kept = new List<string>(parts.Count);
        for (int i = 0; i < parts.Count; i++)
        {
            if (!string.IsNullOrEmpty(parts[i]))
                kept.Add(parts[i]);
        }

        return string.Join(".", kept);
    }

    /// <summary>
    /// Object path the way <c>tools/interlude-extract/terrain_map_ref.py</c> builds it: an export
    /// is qualified by this package name, an import by its package chain.
    /// </summary>
    public string QualifiedObjectPath(int objectIndex)
    {
        if (objectIndex > 0)
        {
            L2InterludeWorldExport export = FindByUeIndex(objectIndex);
            if (export == null)
                return null;
            var groups = new List<string>();
            var seen = new HashSet<int>();
            int outer = export.OuterIndex;
            while (outer != 0 && seen.Add(outer))
            {
                if (outer > 0)
                {
                    L2InterludeWorldExport parent = FindByUeIndex(outer);
                    if (parent == null)
                        return null;
                    groups.Add(parent.Name ?? string.Empty);
                    outer = parent.OuterIndex;
                    continue;
                }

                string imported = ObjectPath(outer);
                if (string.IsNullOrEmpty(imported))
                    return null;
                string[] importedParts = imported.Split('.');
                for (int i = importedParts.Length - 1; i >= 0; i--)
                    groups.Add(importedParts[i]);
                outer = 0;
            }

            groups.Reverse();
            var parts = new List<string> { Package };
            for (int i = 0; i < groups.Count; i++)
            {
                if (!string.IsNullOrEmpty(groups[i]))
                    parts.Add(groups[i]);
            }

            if (!string.IsNullOrEmpty(export.Name))
                parts.Add(export.Name);
            return string.Join(".", parts);
        }

        return ObjectPath(objectIndex);
    }
}

public sealed class L2InterludeWorldImport
{
    public readonly int ImportIndex;
    public readonly string ObjectName;
    public readonly string ClassName;
    public readonly string Package;
    public readonly int PackageIndex;

    internal L2InterludeWorldImport(JObject obj, int slot)
    {
        ImportIndex = obj == null ? slot : (int?)obj["import_index"] ?? slot;
        ObjectName = (string)obj?["object_name"];
        ClassName = (string)obj?["class_name"];
        Package = (string)obj?["package"];
        PackageIndex = (int?)obj?["package_index"] ?? 0;
    }
}

public sealed class L2InterludeWorldExport
{
    public readonly int ExportIndex;
    public readonly string Class;
    public readonly string Name;
    public readonly int OuterIndex;
    public readonly JObject Raw;

    readonly Dictionary<string, JObject> _properties = new Dictionary<string, JObject>(StringComparer.Ordinal);

    internal L2InterludeWorldExport(JObject obj)
    {
        Raw = obj;
        ExportIndex = (int?)obj["export_index"] ?? 0;
        Class = (string)obj["class"] ?? "None";
        Name = (string)obj["name"] ?? string.Empty;
        OuterIndex = (int?)obj["outer_index"] ?? 0;

        if (obj["properties"] is JArray properties)
        {
            foreach (JToken token in properties)
            {
                if (token is not JObject property)
                    continue;
                string name = (string)property["name"];
                if (name == null)
                    continue;
                // Array element 0 is the head value; later elements are additional array slots,
                // not a second value of the same scalar actor property.
                if ((int?)property["array_index"] is int arrayIndex && arrayIndex != 0)
                    continue;
                _properties[name] = property;
            }
        }
    }

    /// <summary>UE2 object index (1-based) of the export; references use this + 1 form.</summary>
    public int UeIndex => ExportIndex + 1;

    public JObject Property(string name)
    {
        _properties.TryGetValue(name, out JObject property);
        return property;
    }

    public bool HasProperty(string name) => _properties.ContainsKey(name);

    public bool BoolProperty(string name)
    {
        JToken value = Property(name)?["value"];
        return value != null && value.Type == JTokenType.Boolean && value.Value<bool>();
    }

    public bool HasObjectProperty(string name) =>
        string.Equals((string)Property(name)?["type"], "Object", StringComparison.Ordinal);

    public int ObjectReference(string name)
    {
        if (!HasObjectProperty(name))
            return 0;
        return (int?)Property(name)?["index"] ?? 0;
    }

    /// <summary>Raw dump reference text, e.g. <c>import:Engine:StaticMesh:lobby_back</c>.</summary>
    public string ObjectReferenceText(string name) => (string)Property(name)?["ref"];

    public string NameValue(string name) => (string)Property(name)?["value"];

    public float? FloatValue(string name)
    {
        JToken value = Property(name)?["value"];
        return value == null || value.Type == JTokenType.Null
            ? (float?)null
            : Convert.ToSingle(value, CultureInfo.InvariantCulture);
    }

    public int? IntValue(string name)
    {
        JToken value = Property(name)?["value"];
        return value == null || value.Type == JTokenType.Null
            ? (int?)null
            : Convert.ToInt32(value, CultureInfo.InvariantCulture);
    }
}
