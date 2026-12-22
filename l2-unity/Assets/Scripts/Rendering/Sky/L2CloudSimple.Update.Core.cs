using System;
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
        // Sky FBX meshes ship read-only; Instantiate duplicates GPU data without read/write on the import asset (#2503).
        var mesh = UnityEngine.Object.Instantiate(source);
        mesh.name = source.name + "_cloud";
        mesh.hideFlags = HideFlags.DontSave;

        int vertexCount = mesh.vertexCount;
        Color[] colors = mesh.colors;
        if (colors == null || colors.Length != vertexCount)
        {
            colors = new Color[vertexCount];
            for (int i = 0; i < colors.Length; i++)
                colors[i] = Color.white;
            mesh.colors = colors;
        }
        else
        {
            // RenderDoc mesh_out_1.csv: FF in_Color0 is exactly white for every cloud vertex.
            for (int i = 0; i < colors.Length; i++)
                colors[i] = Color.white;
            mesh.colors = colors;
        }

        int[] tris = mesh.triangles;
        if (tris == null || tris.Length < 3)
        {
            for (int i = 0; i < mesh.subMeshCount; i++)
            {
                int[] sub = mesh.GetTriangles(i);
                if (sub != null && sub.Length >= 3)
                {
                    tris = sub;
                    break;
                }
            }
        }

        if (tris == null)
            tris = Array.Empty<int>();

        mesh.subMeshCount = passes;
        for (int i = 0; i < passes; i++)
            mesh.SetTriangles(tris, i, true);
        mesh.RecalculateBounds();
        return mesh;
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
