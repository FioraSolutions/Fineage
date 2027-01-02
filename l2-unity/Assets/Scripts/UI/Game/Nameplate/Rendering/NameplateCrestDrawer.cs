using System.Collections.Generic;
using UnityEngine;

/// <summary>Draws clan and alliance crest quads on the name line (Interlude C6).</summary>
public sealed class NameplateCrestDrawer : System.IDisposable
{
    readonly Dictionary<Texture2D, L2NameplateScreenBatch> _allyBatches = new Dictionary<Texture2D, L2NameplateScreenBatch>();
    readonly Dictionary<Texture2D, L2NameplateScreenBatch> _clanBatches = new Dictionary<Texture2D, L2NameplateScreenBatch>();
    readonly List<L2NameplateScreenBatch> _allyFrame = new List<L2NameplateScreenBatch>(8);
    readonly List<L2NameplateScreenBatch> _clanFrame = new List<L2NameplateScreenBatch>(16);

    public float PixelScale { get; set; } = 1f;
    public bool SnapAnchorToPixels { get; set; } = true;

    public void EnsureResources()
    {
    }

    public void Draw(Camera cam, List<NameplatePaintItem> paintList, float screenH)
    {
        if (cam == null || paintList == null)
            return;

        _allyFrame.Clear();
        _clanFrame.Clear();
        float scale = PixelScale > 0f ? PixelScale : 1f;

        for (int i = 0; i < paintList.Count; i++)
        {
            NameplatePaintItem item = paintList[i];
            if (!item.ScreenValid || !item.CrestLayoutValid)
                continue;

            L2NameplateCrestLayout.RowLayout row = item.CrestRow;
            float lineH = Mathf.Max(item.YNameBottom - item.YNameTop, L2NameplateCrestLayout.HeightPx * scale);
            float crestH = L2NameplateCrestLayout.HeightPx * scale;
            float yTop = item.YNameTop + (lineH - crestH) * 0.5f;
            float yBottom = yTop + crestH;

            if (row.ShowAlly)
            {
                Texture2D tex = L2InterludeCrestRegistry.GetCachedTexture(L2InterludeCrestKind.Ally, item.AllyCrestId);
                if (tex == null)
                    continue;

                L2NameplateScreenBatch batch = BeginBatch(_allyBatches, tex, _allyFrame);
                float w = L2NameplateCrestLayout.AllyWidthPx * scale;
                batch.AppendQuad(row.AllyLeftPx, yTop, row.AllyLeftPx + w, yBottom, item.Depth, screenH, Color.white, SnapAnchorToPixels);
            }

            if (row.ShowClan)
            {
                Texture2D tex = L2InterludeCrestRegistry.GetCachedTexture(L2InterludeCrestKind.Pledge, item.ClanCrestId);
                if (tex == null)
                    continue;

                L2NameplateScreenBatch batch = BeginBatch(_clanBatches, tex, _clanFrame);
                float w = L2NameplateCrestLayout.ClanWidthPx * scale;
                batch.AppendQuad(row.ClanLeftPx, yTop, row.ClanLeftPx + w, yBottom, item.Depth, screenH, Color.white, SnapAnchorToPixels);
            }
        }

        for (int i = 0; i < _allyFrame.Count; i++)
            _allyFrame[i].UploadAndDraw(cam);

        for (int i = 0; i < _clanFrame.Count; i++)
            _clanFrame[i].UploadAndDraw(cam);
    }

    static L2NameplateScreenBatch BeginBatch(
        Dictionary<Texture2D, L2NameplateScreenBatch> map,
        Texture2D tex,
        List<L2NameplateScreenBatch> frameList)
    {
        if (!map.TryGetValue(tex, out L2NameplateScreenBatch batch))
        {
            batch = new L2NameplateScreenBatch();
            batch.EnsureMaterial(tex);
            map[tex] = batch;
        }

        if (!frameList.Contains(batch))
        {
            batch.BeginFrame();
            frameList.Add(batch);
        }

        return batch;
    }

    public void Dispose()
    {
        foreach (KeyValuePair<Texture2D, L2NameplateScreenBatch> kv in _allyBatches)
            kv.Value.Dispose();
        foreach (KeyValuePair<Texture2D, L2NameplateScreenBatch> kv in _clanBatches)
            kv.Value.Dispose();
        _allyBatches.Clear();
        _clanBatches.Clear();
    }
}