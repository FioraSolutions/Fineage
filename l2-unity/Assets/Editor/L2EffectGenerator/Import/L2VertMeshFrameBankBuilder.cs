#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

/// <summary>
/// Builds L2VertMeshFrameBank + frame0 Mesh + RGBAHalf VAT Texture2D from a UE2 VertMesh JSON dump.
/// Keeps exact wedge vertex order (no Mesh.Optimize) so SV_VertexID matches VAT X texels 1:1.
/// </summary>
public static class L2VertMeshFrameBankBuilder
{
    private const float UuToMeters = 1f / 52.5f;
    private const string OutputRoot = "Assets/Resources/Data/StaticMeshes/LineageEffectsStaticmeshes";

    [Serializable]
    private sealed class VertMeshJson
    {
        public string name;
        public string sequenceName;
        public int rawVertexCount;
        public int wedgeCount;
        public int frameCount;
        public float sequenceRate;
        public float worldCalibration;
        public bool meshAlphaBlend;
        public bool meshTwoSided;
        public string defaultTextureName;
        public int[] triangles;
    }

    public static void BuildFromEnv()
    {
        string raw = Environment.GetEnvironmentVariable("L2_VERTMESH_JSONS");
        if (string.IsNullOrWhiteSpace(raw))
        {
            Debug.LogError("[L2VertMeshFrameBankBuilder] L2_VERTMESH_JSONS is not set.");
            EditorApplication.Exit(1);
            return;
        }

        string[] paths = raw.Split(new[] { ':' }, StringSplitOptions.RemoveEmptyEntries);
        for (int i = 0; i < paths.Length; i++)
        {
            BuildOne(paths[i].Trim());
        }

        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();
        Debug.Log("[L2VertMeshFrameBankBuilder] Built " + paths.Length + " VertMesh frame bank(s).");
    }

    private static void BuildOne(string jsonPath)
    {
        if (!File.Exists(jsonPath))
        {
            throw new FileNotFoundException("VertMesh JSON not found", jsonPath);
        }

        string text = File.ReadAllText(jsonPath);
        VertMeshJson meta = JsonUtility.FromJson<VertMeshJson>(text);
        List<Vector2> uvs = ParseVec2Array(text, "\"uvs\"");
        List<List<Vector3>> framesUeUu = ParseFramesVec3(text, "\"framesUeUu\"");

        if (meta.wedgeCount <= 0 || meta.frameCount <= 0 ||
            uvs.Count != meta.wedgeCount ||
            framesUeUu.Count != meta.frameCount ||
            framesUeUu[0].Count != meta.wedgeCount)
        {
            throw new InvalidOperationException(
                "Invalid VertMesh JSON " + jsonPath + ": wedges=" + meta.wedgeCount +
                ", uvs=" + uvs.Count + ", frames=" + meta.frameCount + "/" + framesUeUu.Count);
        }

        string folder = OutputRoot + "/" + meta.name + "_frames";
        if (!AssetDatabase.IsValidFolder(folder))
        {
            AssetDatabase.CreateFolder(OutputRoot, meta.name + "_frames");
        }

        string meshPath = folder + "/" + meta.name + "_frame0_mesh.asset";
        var mesh = new Mesh { name = meta.name + "_frame0_mesh" };
        var frame0UnityVerts = new Vector3[meta.wedgeCount];
        List<Vector3> frame0Ue = framesUeUu[0];
        for (int w = 0; w < meta.wedgeCount; w++)
        {
            Vector3 ue = frame0Ue[w];
            frame0UnityVerts[w] = new Vector3(ue.x, ue.z, ue.y) * UuToMeters;
        }

        mesh.SetVertices(frame0UnityVerts);
        mesh.SetUVs(0, uvs);
        mesh.SetTriangles(meta.triangles, 0, true);
        mesh.RecalculateNormals();
        mesh.RecalculateBounds();
        CreateOrReplaceAsset(mesh, meshPath);
        Mesh savedMesh = AssetDatabase.LoadAssetAtPath<Mesh>(meshPath);

        string texPath = folder + "/" + meta.name + "_frame_positions.asset";
        var tex = new Texture2D(meta.wedgeCount, meta.frameCount, TextureFormat.RGBAHalf, false, true)
        {
            name = meta.name + "_frame_positions",
            filterMode = FilterMode.Point,
            wrapMode = TextureWrapMode.Clamp,
            anisoLevel = 0
        };
        var pixels = new Color[meta.wedgeCount * meta.frameCount];
        for (int f = 0; f < meta.frameCount; f++)
        {
            List<Vector3> fv = framesUeUu[f];
            int row = f * meta.wedgeCount;
            for (int w = 0; w < meta.wedgeCount; w++)
            {
                Vector3 ue = fv[w];
                pixels[row + w] = new Color(ue.x, ue.y, ue.z, 1f);
            }
        }

        tex.SetPixels(pixels);
        tex.Apply(false, false);
        CreateOrReplaceAsset(tex, texPath);
        Texture2D savedTex = AssetDatabase.LoadAssetAtPath<Texture2D>(texPath);

        string bankPath = folder + "/" + meta.name + "_VertMeshFrameBank.asset";
        L2VertMeshFrameBank bank = AssetDatabase.LoadAssetAtPath<L2VertMeshFrameBank>(bankPath);
        if (bank == null)
        {
            bank = ScriptableObject.CreateInstance<L2VertMeshFrameBank>();
            AssetDatabase.CreateAsset(bank, bankPath);
        }

        bank.sequenceName = string.IsNullOrWhiteSpace(meta.sequenceName) ? meta.name : meta.sequenceName;
        bank.frameCount = meta.frameCount;
        bank.vertCount = meta.wedgeCount;
        bank.sequenceRate = meta.sequenceRate > 0f ? meta.sequenceRate : 30f;
        bank.worldCalibration = meta.worldCalibration > 0f ? meta.worldCalibration : 1f;
        bank.meshAlphaBlend = meta.meshAlphaBlend;
        bank.meshTwoSided = meta.meshTwoSided;
        bank.defaultTextureName = meta.defaultTextureName ?? string.Empty;
        bank.framePositionTex = savedTex;
        bank.baseMesh = savedMesh;
        EditorUtility.SetDirty(bank);

        Debug.Log(
            "[L2VertMeshFrameBankBuilder] Built " + bankPath + ": verts=" + bank.vertCount +
            " (raw=" + meta.rawVertexCount + "), frames=" + bank.frameCount +
            ", rate=" + bank.sequenceRate + ", K=" + bank.worldCalibration +
            ", alphaBlend=" + bank.meshAlphaBlend + ", twoSided=" + bank.meshTwoSided);
    }

    private static void CreateOrReplaceAsset(UnityEngine.Object asset, string path)
    {
        if (AssetDatabase.LoadMainAssetAtPath(path) != null)
        {
            AssetDatabase.DeleteAsset(path);
        }

        AssetDatabase.CreateAsset(asset, path);
    }

    private static List<Vector2> ParseVec2Array(string json, string key)
    {
        int start = json.IndexOf(key, StringComparison.Ordinal);
        if (start < 0) throw new InvalidOperationException("Missing key " + key);
        int i = json.IndexOf('[', start);
        var result = new List<Vector2>();
        int depth = 0;
        var nums = new List<float>(2);
        while (i < json.Length)
        {
            char c = json[i];
            if (c == '[') { depth++; i++; continue; }
            if (c == ']')
            {
                depth--;
                if (depth == 1 && nums.Count == 2)
                {
                    result.Add(new Vector2(nums[0], nums[1]));
                    nums.Clear();
                }
                if (depth == 0) break;
                i++;
                continue;
            }
            if (depth == 2 && (c == '-' || (c >= '0' && c <= '9')))
            {
                nums.Add(ReadFloat(json, ref i));
                continue;
            }
            i++;
        }
        return result;
    }

    private static List<List<Vector3>> ParseFramesVec3(string json, string key)
    {
        int start = json.IndexOf(key, StringComparison.Ordinal);
        if (start < 0) throw new InvalidOperationException("Missing key " + key);
        int i = json.IndexOf('[', start);
        var frames = new List<List<Vector3>>();
        List<Vector3> currentFrame = null;
        var nums = new List<float>(3);
        int depth = 0;
        while (i < json.Length)
        {
            char c = json[i];
            if (c == '[')
            {
                depth++;
                if (depth == 2) currentFrame = new List<Vector3>();
                i++;
                continue;
            }
            if (c == ']')
            {
                depth--;
                if (depth == 2 && nums.Count == 3)
                {
                    currentFrame.Add(new Vector3(nums[0], nums[1], nums[2]));
                    nums.Clear();
                }
                else if (depth == 1 && currentFrame != null)
                {
                    frames.Add(currentFrame);
                    currentFrame = null;
                }
                if (depth == 0) break;
                i++;
                continue;
            }
            if (depth == 3 && (c == '-' || (c >= '0' && c <= '9')))
            {
                nums.Add(ReadFloat(json, ref i));
                continue;
            }
            i++;
        }
        return frames;
    }

    private static float ReadFloat(string s, ref int i)
    {
        int start = i;
        while (i < s.Length)
        {
            char c = s[i];
            if ((c >= '0' && c <= '9') || c == '-' || c == '+' || c == '.' || c == 'e' || c == 'E')
                i++;
            else
                break;
        }
        return float.Parse(s.Substring(start, i - start), System.Globalization.CultureInfo.InvariantCulture);
    }
}
#endif
