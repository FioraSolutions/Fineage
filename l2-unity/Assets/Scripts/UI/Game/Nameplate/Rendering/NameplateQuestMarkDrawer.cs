using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Retail overhead quest mark ("!") drawn in the nameplate pass.
/// <para>
/// Engine.dll: CreateOverHeadAlarm 0x10625d70 spawns mesh LineageDecos.e_mark_m00 with skin e_t01 (IsShowQuestMark 0)
/// or e_t00 (1). DrawTargetName calls UCanvas::DrawActor 0x10548b40 at x = name left + width/2, y = name top − 34.
/// DrawActor sets DrawScale = 900.1 / |viewport actor − alarm| + 0.87 (DAT_108ae5b0), zeroes the alarm Location, keeps
/// Rotation 0 and renders through FActorSceneNode 0x1064fee0 → FCameraSceneNode 0x1064fbd0 → UpdateMatrices 0x1064b8e0
/// with RendMap 0xe (orthographic XZ: screen right = world X, screen up = world Z) and ortho scale 1.0, so
/// 1 UU of the mesh = 1 pixel × DrawScale. The "!" therefore never spins and only shrinks with distance.
/// </para>
/// <para>
/// Mesh: e_mark_m00.psk → psk_to_fbx.py (ue_units) → FBX; Unity mesh vertices are (−UE X, UE Z, ±UE Y) in UU.
/// Unknown from RE: the sign of viewport +0x9c/+0xa0 in the RendMap 0xe matrix (mirroring / which face is front) and
/// whether the mesh RotOrigin (Yaw 49152) is applied before the ortho view; the glyph is drawn face-on, dot down,
/// far faces first. Left for the visual check against retail.
/// </para>
/// </summary>
public sealed class NameplateQuestMarkDrawer : IDisposable
{
    public const string MeshResourcePath = "Data/StaticMeshes/LineageDecos/e_mark_m00";
    public const string TextureNormalPath = "Data/SysTextures/LineageDecos/e_t01";
    public const string TextureMarkType1Path = "Data/SysTextures/LineageDecos/e_t00";

    /// <summary>DAT_108ae5b0 numerator and the constant term in UCanvas::DrawActor's DrawScale.</summary>
    public const float DrawScaleNumerator = 900.1f;
    public const float DrawScaleBias = 0.87f;
    /// <summary>DrawTargetName: actor y = name top − 34 px.</summary>
    public const float AboveNameTopPx = 34f;
    /// <summary>e_mark_m00 is 12.52 UU tall (psk Z extent); anything else means the FBX was imported with another scale.</summary>
    const float ExpectedMeshHeightUu = 12.52f;

    readonly L2NameplateScreenBatch _batchNormal = new L2NameplateScreenBatch();
    readonly L2NameplateScreenBatch _batchType1 = new L2NameplateScreenBatch();

    Vector2[] _glyph;   // per triangle corner: (UE X, UE Z) in UU, far triangles first
    Vector2[] _uv;
    bool _loaded;
    bool _failed;

    public bool IsReady => _loaded && _batchNormal.IsReady && _batchType1.IsReady;

    public static float DrawScale(float distanceUu) => DrawScaleNumerator / Mathf.Max(distanceUu, 1f) + DrawScaleBias;

    public void EnsureResources()
    {
        if (_loaded || _failed)
            return;

        // Missing data throws once with the id/path; the drawer then stays off so the rest of the nameplate pass keeps drawing.
        _failed = true;
        Texture2D normal = LoadTexture(TextureNormalPath);
        Texture2D type1 = LoadTexture(TextureMarkType1Path);
        Mesh mesh = Resources.Load<Mesh>(MeshResourcePath);
        if (mesh == null)
            throw new InterludeDataMissingException("mesh", "LineageDecos.e_mark_m00", "Resources/" + MeshResourcePath + ".fbx", "[QuestMark] overhead quest mark mesh.");
        if (!mesh.isReadable)
            throw new InvalidOperationException($"[QuestMark] {MeshResourcePath}.fbx must import with Read/Write enabled (isReadable).");
        if (Mathf.Abs(mesh.bounds.size.y - ExpectedMeshHeightUu) > 0.25f)
            throw new InvalidOperationException($"[QuestMark] {MeshResourcePath}.fbx height {mesh.bounds.size.y:0.###} ≠ {ExpectedMeshHeightUu} UU; the FBX must keep UE units (psk_to_fbx.py ue_units, useFileScale 0).");

        BuildGlyph(mesh);
        _batchNormal.EnsureMaterial(normal);
        _batchType1.EnsureMaterial(type1);
        _loaded = true;
        _failed = false;
    }

    static Texture2D LoadTexture(string path)
    {
        Texture2D tex = Resources.Load<Texture2D>(path);
        if (tex == null)
            throw new InterludeDataMissingException("texture", path, "Resources/" + path + ".png", "[QuestMark] overhead quest mark skin.");
        return tex;
    }

    void BuildGlyph(Mesh mesh)
    {
        Vector3[] v = mesh.vertices;
        Vector2[] uv = mesh.uv;
        int[] tri = mesh.triangles;
        if (uv == null || uv.Length != v.Length)
            throw new InvalidOperationException($"[QuestMark] {MeshResourcePath} has no UV0.");

        int n = tri.Length / 3;
        var order = new List<int>(n);
        var depth = new float[n];
        for (int t = 0; t < n; t++)
        {
            order.Add(t);
            depth[t] = v[tri[3 * t]].z + v[tri[3 * t + 1]].z + v[tri[3 * t + 2]].z;
        }
        // Painter's order along the view axis (UE Y): far faces first so the front skin ends on top.
        order.Sort((a, b) => depth[b].CompareTo(depth[a]));

        _glyph = new Vector2[n * 3];
        _uv = new Vector2[n * 3];
        for (int i = 0; i < n; i++)
        {
            int t = order[i];
            for (int k = 0; k < 3; k++)
            {
                Vector3 p = v[tri[3 * t + k]];
                _glyph[3 * i + k] = new Vector2(-p.x, p.y); // (UE X, UE Z)
                _uv[3 * i + k] = uv[tri[3 * t + k]];
            }
        }
    }

    public void Draw(Camera cam, List<NameplatePaintItem> paintList)
    {
        if (cam == null || paintList == null || !IsReady)
            return;

        _batchNormal.BeginFrame();
        _batchType1.BeginFrame();
        float screenH = cam.pixelHeight;
        Vector3 camPos = cam.transform.position;
        bool anyNormal = false, anyType1 = false;

        for (int i = 0; i < paintList.Count; i++)
        {
            NameplatePaintItem item = paintList[i];
            if (!item.ScreenValid || item.QuestMark == QuestMarkKind.None)
                continue;

            float distUu = Vector3.Distance(camPos, item.QuestMarkWorld) / L2WorldUnits.UuToUnity;
            float s = DrawScale(distUu);
            float cx = item.XName + item.NameW * 0.5f;
            float cy = item.YNameTop - AboveNameTopPx;
            L2NameplateScreenBatch batch = item.QuestMark == QuestMarkKind.AllMarkType1 ? _batchType1 : _batchNormal;

            for (int k = 0; k < _glyph.Length; k += 3)
            {
                batch.AppendTriangle(
                    Canvas(_glyph[k], cx, cy, s), _uv[k],
                    Canvas(_glyph[k + 1], cx, cy, s), _uv[k + 1],
                    Canvas(_glyph[k + 2], cx, cy, s), _uv[k + 2],
                    item.Depth, screenH, Color.white);
            }

            if (batch == _batchType1)
                anyType1 = true;
            else
                anyNormal = true;
        }

        if (anyNormal)
            _batchNormal.UploadAndDraw(cam);
        if (anyType1)
            _batchType1.UploadAndDraw(cam);
    }

    // Canvas is top-down: UE Z up → canvas y decreases.
    static Vector2 Canvas(Vector2 ueXz, float cx, float cy, float s) => new Vector2(cx + ueXz.x * s, cy - ueXz.y * s);

    public void Dispose()
    {
        _batchNormal.Dispose();
        _batchType1.Dispose();
    }
}
