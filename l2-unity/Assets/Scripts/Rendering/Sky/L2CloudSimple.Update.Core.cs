using System;
using Unity.Collections;
using UnityEngine;
using UnityEngine.Rendering;

public partial class L2CloudSimple : MonoBehaviour
{
    static Mesh LoadPackageMesh(string resourcesPath)
    {
        Mesh direct = Resources.Load<Mesh>(resourcesPath);
        if (direct != null)
            return direct;

        Mesh[] all = Resources.LoadAll<Mesh>(resourcesPath);
        if (all == null || all.Length == 0)
            return null;

        Mesh best = null;
        int bestVerts = -1;
        for (int i = 0; i < all.Length; i++)
        {
            if (all[i] == null || all[i].vertexCount <= bestVerts)
                continue;
            best = all[i];
            bestVerts = all[i].vertexCount;
        }

        return best;
    }

    static void Wrap(Texture2D tex, TextureWrapMode u, TextureWrapMode v)
    {
        if (tex == null)
            return;
        tex.wrapModeU = u;
        tex.wrapModeV = v;
    }

    void EnsureChunk(ref CloudChunk chunk, string goName, Mesh source, int materialPasses)
    {
        if (source == null)
            return;

        bool needRebuild = chunk.mesh == null || chunk.mesh.name != source.name + "_cloud";
        if (needRebuild)
        {
            DestroyObj(chunk.mesh);
            chunk.mesh = BuildMultiPassMesh(source, materialPasses);
            if (chunk.mf != null)
                chunk.mf.sharedMesh = chunk.mesh;
        }

        if (chunk.tf != null)
            return;

        var go = new GameObject(goName);
        go.hideFlags = HideFlags.HideAndDontSave;
        ApplyCloudLayer(go);
        chunk.tf = go.transform;
        chunk.tf.SetParent(transform, false);

        chunk.mf = go.AddComponent<MeshFilter>();
        chunk.mf.sharedMesh = chunk.mesh;
        chunk.mr = go.AddComponent<MeshRenderer>();
        chunk.mr.shadowCastingMode = ShadowCastingMode.Off;
        chunk.mr.receiveShadows = false;
        chunk.mr.allowOcclusionWhenDynamic = false;
        chunk.mr.lightProbeUsage = LightProbeUsage.Off;
        chunk.mr.reflectionProbeUsage = ReflectionProbeUsage.Off;
    }

    static Mesh BuildMultiPassMesh(Mesh source, int passes)
    {
        passes = Mathf.Max(1, passes);
        // Sky FBX meshes stay non-readable on import (#2503); never CPU-read mesh.colors/triangles on the asset or Instantiate copy.
        var mesh = UnityEngine.Object.Instantiate(source);
        mesh.name = source.name + "_cloud";
        mesh.hideFlags = HideFlags.DontSave;

        int vertexCount = source.vertexCount;
        var colors = new Color[vertexCount];
        for (int i = 0; i < vertexCount; i++)
            colors[i] = Color.white;
        mesh.SetColors(colors);

        int[] tris = ExtractFirstSolidTriangleList(source);

        mesh.subMeshCount = passes;
        for (int i = 0; i < passes; i++)
            mesh.SetTriangles(tris, i, true);
        mesh.bounds = source.bounds;
        return mesh;
    }

    static int[] ExtractFirstSolidTriangleList(Mesh source)
    {
        if (source == null)
            return Array.Empty<int>();

        using Mesh.MeshDataArray dataArray = Mesh.AcquireReadOnlyMeshData(source);
        if (dataArray.Length == 0)
            return Array.Empty<int>();

        Mesh.MeshData meshData = dataArray[0];
        for (int submesh = 0; submesh < meshData.subMeshCount; submesh++)
        {
            SubMeshDescriptor subDesc = meshData.GetSubMesh(submesh);
            if (subDesc.indexCount < 3)
                continue;
            return ReadTriangleIndices(meshData, subDesc);
        }

        return Array.Empty<int>();
    }

    static int[] ReadTriangleIndices(Mesh.MeshData meshData, SubMeshDescriptor subDesc)
    {
        int triangleCount = subDesc.indexCount;
        var tris = new int[triangleCount];
        if (meshData.indexFormat == IndexFormat.UInt16)
        {
            NativeArray<ushort> indices = meshData.GetIndexData<ushort>();
            int end = subDesc.indexStart + subDesc.indexCount;
            int write = 0;
            for (int i = subDesc.indexStart; i < end; i++)
                tris[write++] = indices[i] + subDesc.baseVertex;
        }
        else
        {
            NativeArray<uint> indices = meshData.GetIndexData<uint>();
            int end = subDesc.indexStart + subDesc.indexCount;
            int write = 0;
            for (int i = subDesc.indexStart; i < end; i++)
                tris[write++] = (int)indices[i] + subDesc.baseVertex;
        }

        return tris;
    }

#if UNITY_EDITOR
    /// <summary>EditMode seam for #2503 — sky cap uses one submesh per material pass.</summary>
    public static Mesh EditorBuildMultiPassMesh(Mesh source, int passes) => BuildMultiPassMesh(source, passes);
#endif

    static Material MakeMat(Shader shader, Texture2D tex, Color tint, int queue, bool alphaBlend, float meshRadius)
    {
        var mat = new Material(shader);
        mat.hideFlags = HideFlags.DontSave;
        mat.SetTexture("_MainTex", tex);
        mat.SetVector(TextureFactorId, new Vector4(tint.r, tint.g, tint.b, tint.a));
        mat.SetVector(SkyParamsId, new Vector4(88f, meshRadius, 0f, 0f));
        mat.SetFloat(SrcBlendId, alphaBlend ? (float)BlendMode.SrcAlpha : (float)BlendMode.One);
        mat.SetFloat(DstBlendId, alphaBlend ? (float)BlendMode.OneMinusSrcAlpha : (float)BlendMode.One);
        mat.renderQueue = queue;
        return mat;
    }

    static void ApplyCloudLayer(GameObject go)
    {
        if (go == null)
            return;
        if (L2FxCompositorRuntime.PreferGpuQueue)
            L2FxCompositorLayers.ApplyL2CloudsLayer(go);
        else
            go.layer = 0;
    }
}
