using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using Newtonsoft.Json.Linq;
using UnityEngine;
using UnityEngine.Rendering;

/// <summary>Original UE2 SkyZone materials: opacity, ColorModifier and unlit output.</summary>
public static class L2SkyBackdropMaterial
{
    const string SkyPackage = "l2_skies";
    const string SkyLayer = "L2Sky";
    public const string ShaderName = "L2/Sky/BackdropUnlit";
    /// <summary>Lossless umodel export; ships in standalone StreamingAssets.</summary>
    public const string SkiesJsonRelativePath = "Data/Meta/l2_skies.json";

    public static Material Create(string reference, IReadOnlyDictionary<string, string> props)
    {
        if (props == null)
            throw new ArgumentNullException(nameof(props));
        L2Ue2MaterialChain.Eval eval = L2Ue2MaterialChain.Evaluate(reference, props);
        if (eval.Errors.Count > 0)
            throw new InvalidOperationException("[L2Sky] original material failed: " + reference
                + ": " + string.Join("; ", eval.Errors));
        return Create(eval, LoadTexture);
    }

    public static Material Create(L2Ue2MaterialChain.Eval eval, Func<string, Texture> loadTexture)
    {
        if (eval == null)
            throw new ArgumentNullException(nameof(eval));
        if (loadTexture == null)
            throw new ArgumentNullException(nameof(loadTexture));
        if (string.IsNullOrEmpty(eval.DiffuseTexture))
            throw new InvalidOperationException("[L2Sky] material has no texture: " + eval.MaterialName);
        Shader shader = Shader.Find(ShaderName);
        if (shader == null)
            throw new InvalidOperationException("[L2Sky] missing shader " + ShaderName);
        Texture texture = loadTexture(eval.DiffuseTexture);
        if (texture == null)
            throw new InvalidOperationException("[L2Sky] missing texture " + eval.DiffuseTexture);

        var material = new Material(shader) { name = "L2Sky_" + eval.MaterialName };
        material.SetTexture("_BaseMap", texture);
        material.SetTexture("_OpacityMap", texture);
        material.SetFloat("_UseSeparateOpacity", !string.IsNullOrEmpty(eval.OpacityTexture)
            && eval.OpacityTexture != eval.DiffuseTexture ? 1f : 0f);
        if (!string.IsNullOrEmpty(eval.OpacityTexture))
        {
            Texture opacity = loadTexture(eval.OpacityTexture);
            if (opacity == null)
                throw new InvalidOperationException("[L2Sky] missing opacity texture " + eval.OpacityTexture);
            material.SetTexture("_OpacityMap", opacity);
        }
        material.SetColor("_BaseColor", eval.HasColor ? eval.Color : Color.white);
        bool opaque = eval.SrcBlend == (int)BlendMode.One && eval.DstBlend == (int)BlendMode.Zero;
        material.SetFloat("_Opaque", opaque ? 1f : 0f);
        // The sky child's transparent faces composite over SkybackgroundColor;
        // Shader ZWrite=False is the D3DDrv state, not the root's default true.
        material.SetFloat("_SrcBlend", opaque ? (float)BlendMode.One : eval.SrcBlend);
        material.SetFloat("_DstBlend", opaque ? (float)BlendMode.Zero : eval.DstBlend);
        material.SetFloat("_ZWrite", opaque ? 1f : 0f);
        // Far-plane Equal: HazeRing must not composite over lobby_back Jungle03.
        material.SetFloat("_ZTest", (float)CompareFunction.Equal);
        // WhiteRing's U/VClamp are dimensions, not clamp modes. Preserve
        // repeat while sampling its V ramp independently of the diffuse atlas.
        material.SetFloat("_ForceLod0", opaque ? 1f : 0f);
        // Use dedicated draw batches below: URP ignores renderQueue when it
        // orders submeshes of a single MeshRenderer.
        material.renderQueue = opaque ? (int)RenderQueue.Geometry
            : (int)RenderQueue.Transparent;
        L2Ue2MaterialApply.ApplyUv(material, eval, Time.time);
        material.SetInt("_L2SkyOrder", opaque ? 0
            : eval.MaterialName.IndexOf("HazeRing", StringComparison.OrdinalIgnoreCase) >= 0 ? 1 : 2);
        return material;
    }

    public static void SetLayerRecursively(GameObject root)
    {
        if (root == null)
            return;
        int layer = LayerMask.NameToLayer(SkyLayer);
        if (layer < 0)
            throw new InvalidOperationException("[L2Sky] missing layer " + SkyLayer);
        root.layer = layer;
        foreach (Transform child in root.transform)
            SetLayerRecursively(child.gameObject);
    }

    static Texture LoadTexture(string reference)
    {
        string leaf = L2Ue2MaterialChain.ShortName(reference);
        string path = "Data/Textures/" + SkyPackage + "/" + leaf;
        Texture texture = Resources.Load<Texture2D>(path);
        if (texture == null)
            Debug.LogError("[L2Sky] missing original texture " + reference + " (expected Resources/" + path + ")");
        return texture;
    }

    /// <summary>Original Engine.NSun billboard, inside the same fake backdrop.</summary>
    public static Material CreateSkySun(Texture sunTexture)
    {
        if (sunTexture == null)
            throw new InvalidOperationException("[L2Sky] NSun0 requires original Engine.Sun01; texture is missing");
        Shader shader = Shader.Find(ShaderName);
        if (shader == null)
            throw new InvalidOperationException("[L2Sky] missing shader " + ShaderName);
        var material = new Material(shader) { name = "L2Sky_Engine.Sun01" };
        material.SetTexture("_BaseMap", sunTexture);
        material.SetTexture("_OpacityMap", sunTexture);
        material.SetColor("_BaseColor", Color.white);
        material.SetFloat("_UseSeparateOpacity", 0f);
        material.SetFloat("_Opaque", 0f);
        material.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
        material.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
        material.SetFloat("_ZWrite", 0f);
        material.SetFloat("_ZTest", (float)CompareFunction.Equal);
        material.renderQueue = (int)RenderQueue.Transparent;
        material.SetInt("_L2SkyOrder", 3);
        return material;
    }

    public static Mesh CreateSunQuad(float radiusUu, float sunScale)
    {
        if (radiusUu <= 0f || sunScale <= 0f)
            throw new InvalidOperationException("[L2Sky] NSun radius and SunScale must be positive");
        float radius = radiusUu * sunScale * VectorUtils.L2UuToUnity;
        var mesh = new Mesh { name = "Lobby_SkyZone_NSun0" };
        mesh.SetVertices(new List<Vector3>
        {
            new Vector3(-radius, -radius, 0), new Vector3(radius, -radius, 0),
            new Vector3(radius, radius, 0), new Vector3(-radius, radius, 0),
        });
        mesh.SetUVs(0, new List<Vector2>
        {
            new Vector2(0, 0), new Vector2(1, 0), new Vector2(1, 1), new Vector2(0, 1),
        });
        mesh.SetTriangles(new[] { 0, 1, 2, 0, 2, 3 }, 0);
        mesh.RecalculateBounds();
        return mesh;
    }

    public static Dictionary<string, string> LoadProps()
    {
        var props = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        var paths = new List<string>
        {
            Path.Combine(Application.streamingAssetsPath, SkiesJsonRelativePath),
        };
#if UNITY_EDITOR
        paths.Insert(0, Path.Combine(Application.dataPath, "../docs/interlude-ref/world/env/l2_skies.json"));
#endif
        foreach (string path in paths)
        {
            if (!File.Exists(path))
                continue;
            LoadJson(File.ReadAllText(path), props);
            return props;
        }
#if !UNITY_EDITOR
        TextAsset runtimeJson = Resources.Load<TextAsset>("Data/Textures/" + SkyPackage + "/l2_skies");
        if (runtimeJson != null)
        {
            LoadJson(runtimeJson.text, props);
            return props;
        }
#endif
        Debug.LogError("[L2Sky] missing lossless original " + SkiesJsonRelativePath
            + " under StreamingAssets; umodel .props cannot resolve duplicate modifiers");
        return null;
    }

    public static void LoadJson(string json, IDictionary<string, string> props)
    {
        if (props == null)
            throw new ArgumentNullException(nameof(props));
        JObject root = JObject.Parse(json);
        JArray exports = (JArray)root["exports"];
        if (exports == null)
            throw new InvalidDataException("[L2Sky] exports array missing from original package");
        var groups = new Dictionary<int, string>();
        foreach (JObject item in exports)
        {
            if ((string)item["class"] != "Package")
                continue;
            int index = (int)item["export_index"];
            // A top-level package stores its own export index as a string.
            // Subpackages use an object-reference object instead.
            string parent = OuterReference(item);
            if (int.TryParse(parent, out int ownIndex) && ownIndex == index)
                parent = "none";
            if (parent != "none")
                throw new InvalidDataException("[L2Sky] nested package group is unsupported: " + parent);
            groups[index] = (string)item["name"];
        }
        foreach (JObject item in exports)
        {
            string className = (string)item["class"];
            if (className == "Package")
                continue;
            string name = (string)item["name"];
            int exportIndex = (int)item["export_index"];
            string outer = OuterReference(item);
            string qualified = name;
            if (outer != "none")
            {
                string[] parts = outer.Split(':');
                if (parts.Length >= 5 && parts[0] == "export")
                {
                    if (!groups.TryGetValue(int.Parse(parts[2]), out string group))
                        throw new InvalidDataException("[L2Sky] material group is missing: " + outer);
                    qualified = "L2_Skies." + group + "." + name;
                }
                else if (int.TryParse(outer, out int outerIndex) && outerIndex > 0)
                {
                    // The JSON exporter also serializes a raw export index.
                    if (!groups.TryGetValue(outerIndex, out string group))
                        throw new InvalidDataException("[L2Sky] material group export " + outerIndex
                            + " is missing for " + name);
                    qualified = "L2_Skies." + group + "." + name;
                }
                else if (outer != "0")
                    throw new InvalidDataException("[L2Sky] unparseable material outer " + outer);
            }
            string body = ToProps(className, qualified, (JArray)item["properties"]);
            props["export:" + exportIndex] = body;
            if (qualified.Contains("."))
            {
                props[qualified] = body;
                string legacyQualified = qualified.Substring("L2_Skies.".Length);
                props[legacyQualified] = body;
                props[legacyQualified + "/export:" + exportIndex] = body;
            }
            else
            {
                // Only unique top-level names are unqualified roots. Grouped
                // duplicates (TexPanner0) must be addressed through a ref.
                props[name] = body;
                props["L2_Skies." + name] = body;
            }
        }
    }

    static string OuterReference(JObject item)
    {
        JToken outer = item["outer"];
        if (outer is JValue value && value.Value != null)
            return value.Value.ToString();
        string reference = outer?["ref"]?.Value<string>();
        if (!string.IsNullOrEmpty(reference))
            return reference;
        return item["outer_index"]?.Value<string>() ?? "none";
    }

    static string ToProps(string className, string qualified, JArray properties)
    {
        var body = new StringBuilder("Class=").Append(className)
            .Append("\nName=").Append(qualified).Append('\n');
        foreach (JObject property in properties)
        {
            string name = (string)property["name"];
            string value = PropertyValue(property);
            if (value != null)
                body.Append(name).Append('=').Append(value).Append('\n');
        }
        return body.ToString();
    }

    static string PropertyValue(JObject property)
    {
        JToken reference = property["ref"];
        if (reference != null)
        {
            string value = (string)reference;
            if (value == "none")
                return "None";
            string[] parts = value.Split(':');
            if (parts.Length < 5 || parts[0] != "export")
                throw new InvalidDataException("[L2Sky] unresolved external material reference " + value);
            return parts[3] + "'export:" + parts[2] + "'";
        }
        JObject color = (JObject)property["color"];
        if (color != null)
            return "(R=" + color["r"] + ",G=" + color["g"] + ",B=" + color["b"] + ",A=" + color["a"] + ")";
        JObject rotation = (JObject)property["rotator"];
        if (rotation != null)
            return "(Yaw=" + rotation["yaw"] + ",Pitch=" + rotation["pitch"] + ",Roll=" + rotation["roll"] + ")";
        if ((string)property["struct"] == "Matrix")
            return null;
        JToken valueToken = property["value"];
        if (valueToken == null)
            return null;
        if (valueToken.Type == JTokenType.Boolean)
            return (bool)valueToken ? "true" : "false";
        return valueToken.ToString();
    }
}
