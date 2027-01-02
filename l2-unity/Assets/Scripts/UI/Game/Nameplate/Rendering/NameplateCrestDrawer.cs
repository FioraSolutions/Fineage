using System.Collections.Generic;
using UnityEngine;

/// <summary>Draws clan and alliance crest quads on the name line (Interlude C6).</summary>
public sealed class NameplateCrestDrawer : System.IDisposable
{
    readonly L2NameplateScreenBatch _batchAlly = new L2NameplateScreenBatch();
    readonly L2NameplateScreenBatch _batchClan = new L2NameplateScreenBatch();
    Texture2D _allyPlaceholder;
    Texture2D _clanPlaceholder;
    bool _ready;

    public float PixelScale { get; set; } = 1f;
    public bool SnapAnchorToPixels { get; set; } = true;

    public void EnsureResources()
    {
        if (_ready)
            return;
        _allyPlaceholder = Texture2D.whiteTexture;
        _clanPlaceholder = Texture2D.whiteTexture;
        _batchAlly.EnsureMaterial(_allyPlaceholder);
        _batchClan.EnsureMaterial(_clanPlaceholder);
        _ready = true;
    }

    public void Draw(Camera cam, List<NameplatePaintItem> paintList, float screenH)
    {
        if (cam == null || paintList == null || !_ready)
            return;

        _batchAlly.BeginFrame();
        _batchClan.BeginFrame();

        for (int i = 0; i < paintList.Count; i++)
        {
            NameplatePaintItem item = paintList[i];
            if (!item.ScreenValid)
                continue;

            bool showAlly = item.AllyCrestId > 0;
            bool showClan = item.ClanCrestId > 0;
            if (!showAlly && !showClan)
                continue;

            L2NameplateCrestLayout.RowLayout row = L2NameplateCrestLayout.Compute(
                item.AnchorX, item.NameW, showAlly, showClan);
            float scale = PixelScale > 0f ? PixelScale : 1f;
            float lineH = Mathf.Max(item.YNameBottom - item.YNameTop, L2NameplateCrestLayout.HeightPx * scale);
            float crestH = L2NameplateCrestLayout.HeightPx * scale;
            float yTop = item.YNameTop + (lineH - crestH) * 0.5f;
            float yBottom = yTop + crestH;

            if (showAlly)
            {
                Texture2D tex = L2InterludeCrestRegistry.GetTexture(L2InterludeCrestKind.Ally, item.AllyCrestId) ?? _allyPlaceholder;
                _batchAlly.EnsureMaterial(tex);
                float w = L2NameplateCrestLayout.AllyWidthPx * scale;
                _batchAlly.AppendQuad(row.AllyLeftPx, yTop, row.AllyLeftPx + w, yBottom, item.Depth, screenH, Color.white, SnapAnchorToPixels);
            }

            if (showClan)
            {
                Texture2D tex = L2InterludeCrestRegistry.GetTexture(L2InterludeCrestKind.Pledge, item.ClanCrestId) ?? _clanPlaceholder;
                _batchClan.EnsureMaterial(tex);
                float w = L2NameplateCrestLayout.ClanWidthPx * scale;
                _batchClan.AppendQuad(row.ClanLeftPx, yTop, row.ClanLeftPx + w, yBottom, item.Depth, screenH, Color.white, SnapAnchorToPixels);
            }
        }

        _batchAlly.UploadAndDraw(cam);
        _batchClan.UploadAndDraw(cam);
    }

    public void Dispose()
    {
        _batchAlly.Dispose();
        _batchClan.Dispose();
    }
}