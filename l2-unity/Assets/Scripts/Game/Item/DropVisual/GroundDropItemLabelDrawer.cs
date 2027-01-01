using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// Screen-space labels above ground drops (retail HideDropItem off). Shares the nameplate font pipeline.
/// </summary>
public sealed class GroundDropItemLabelDrawer : IDisposable
{
    const float LabelHeightAboveDropMeters = 0.35f;
    static readonly Color DropLabelColor = new Color(0.85f, 0.92f, 1f, 1f);

    readonly L2NameplateScreenBatch _batch = new L2NameplateScreenBatch();
    readonly List<GroundDropPaintRow> _rows = new List<GroundDropPaintRow>(32);

    L2BitmapFont _font;
    string _atlasResourcePath;
    string _csvResourcePath;
    float _pixelScale = 1f;
    bool _resourcesReady;

    struct GroundDropPaintRow
    {
        public Vector3 World;
        public string Text;
    }

    public void ConfigurePaths(string atlasResourcePath, string csvResourcePath, float pixelScale)
    {
        _atlasResourcePath = atlasResourcePath;
        _csvResourcePath = csvResourcePath;
        _pixelScale = pixelScale > 0f ? pixelScale : 1f;
        _resourcesReady = false;
    }

    public void EnsureResources()
    {
        if (_resourcesReady)
            return;

        if (string.IsNullOrEmpty(_atlasResourcePath) || string.IsNullOrEmpty(_csvResourcePath))
        {
            Debug.LogError("[GroundDropLabel] font resource paths are not configured.");
            return;
        }

        _font = L2BitmapFont.LoadFromResources(_atlasResourcePath, _csvResourcePath);
        if (_font == null)
        {
            Debug.LogError("[GroundDropLabel] failed to load L2 bitmap font for drop labels.");
            return;
        }

        _batch.EnsureMaterial(_font.Atlas);
        _resourcesReady = _batch.IsReady;
    }

    public bool IsReady => _resourcesReady && _font != null && _batch.IsReady;

    public void Draw(Camera cam, Transform playerTransform, float viewDistanceMeters)
    {
        if (!IsReady || cam == null || playerTransform == null)
            return;

        if (AppliedGameOptions.HideDroppedItems())
            return;

        World world = WorldApplyPacketServices.GameWorld;
        if (world == null)
            return;

        float maxSq = viewDistanceMeters > 0f ? viewDistanceMeters * viewDistanceMeters : 0f;
        Vector3 playerPos = playerTransform.position;
        _rows.Clear();

        world.ForEachEntity(entity =>
        {
            if (entity is not ItemEntity item || item == null || !item.gameObject.activeInHierarchy)
                return;

            if (maxSq > 0f && (item.transform.position - playerPos).sqrMagnitude > maxSq)
                return;

            string label = GroundDropItemLabelText.Format(item);
            if (string.IsNullOrEmpty(label))
                return;

            Vector3 world = item.transform.position + Vector3.up * LabelHeightAboveDropMeters;
            _rows.Add(new GroundDropPaintRow { World = world, Text = label });
        });

        if (_rows.Count == 0)
            return;

        _batch.BeginFrame();
        float scale = _pixelScale;
        float screenH = cam.pixelHeight;
        float lineH = _font.MeasureHeight(scale);

        for (int i = 0; i < _rows.Count; i++)
        {
            GroundDropPaintRow row = _rows[i];
            Vector3 screen = cam.WorldToScreenPoint(row.World);
            if (screen.z <= 0f)
                continue;

            float depth = L2NameplateScreenBatch.ClipNdcZ(cam, row.World);
            float textW = _font.MeasureWidth(row.Text, scale);
            float x = screen.x - textW * 0.5f;
            float yTop = L2NameplateScreenLayout.ComputeYNameTop(screenH, screen.y, lineH);
            _batch.AppendLine(_font, row.Text, x, yTop, scale, DropLabelColor, depth, screenH, discardSubpixelFrac: true);
        }

        _batch.UploadAndDraw(cam);
    }

    public void Dispose()
    {
        _batch?.Dispose();
        _font = null;
        _resourcesReady = false;
    }
}