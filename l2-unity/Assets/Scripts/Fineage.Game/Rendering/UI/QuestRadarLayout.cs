/// <summary>
/// The compass/radar parts, as the original Interlude client draws them inside
/// <c>RadarContainerWnd</c> (102x102, anchored TOP_RIGHT — <c>docs/ui-original/RadarMapWnd.json</c>).
///
/// Back-to-front layer order, exactly as the engine's <c>UCanvas::DrawRadarBack</c>,
/// <c>DrawRadarTarget</c> and <c>DrawRadarEtc</c> (engine.dll) and <c>NCRadarWnd::OnPaint</c>
/// (nwindow.dll) compose the window:
/// <list type="number">
/// <item><c>radar_back</c> — the metal compass disc with spikes, a 100x100 quad centred at (1,1);</item>
/// <item><c>radar_arrow</c> — the centre quest direction ring + blue arrow, a 100x100 quad centred at (1,1);</item>
/// <item><c>radar_n</c> — the north mark outside the north needle tip (<see cref="QuestRadarOrientation"/>);</item>
/// <item><c>radar_myself</c> — the self silhouette at the shared compass centre, anchored by its feet (bottom edge on the centre, #2933);</item>
/// <item><c>radar_target</c> — the tracked quest blip, <c>TargetTexturePx * DiscScale</c> = 6.72 px.</item>
/// </list>
/// Every part shares <see cref="CenterPx"/> so the disc, quest arrow, player silhouette, north mark,
/// and target blips stay locked to one single origin.
/// </summary>
public static class QuestRadarLayout
{
    /// <summary>Original <c>RadarContainerWnd</c> is 102x102; both disc parts are 100x100 quads centred in it.</summary>
    public const float ContainerPx = 102f;

    /// <summary><c>radar_back</c> and <c>radar_arrow</c> disc quad in the original geometry (100x100, centred at (1,1)).</summary>
    public const float DiscQuadPx = 100f;

    /// <summary>
    /// One shared scale for the disc, the quest arrow, the needle radius and the blip rim.
    /// The committed original composite (<c>docs/ui-original/shots/Radar-original-vs-fineage.png</c>) draws the
    /// disc spike-to-spike at 100 px inside the 102 px container, which leaves 1 px outside each needle tip.
    /// <c>RadarContainerWnd</c> is anchored TOP_RIGHT (0,0), so its top and right edges are the screen edges:
    /// an <c>N</c> placed outside the needle tip would be drawn off-screen when north points up or right.
    /// 0.84 keeps the needle tip and the whole visible <c>N</c> inside [0, 102] at every bearing and disc tilt.
    /// (<c>docs/ui-original/RadarMapWnd-retail-compass.png</c>, cited by #2570, is not present in the repository.)
    /// #2933 draws the <c>N</c> at its native 16x16 again; 0.84 is kept (the disc keeps its size) and the small
    /// right-edge overflow of the native <c>N</c> is handled by <see cref="ScreenEdgeShiftLeftPx"/> instead.
    /// </summary>
    public const float DiscScale = 0.84f;

    /// <summary>Drawn <c>radar_back</c> / <c>radar_arrow</c> quad after <see cref="DiscScale"/>.</summary>
    public const float DrawnDiscQuadPx = DiscQuadPx * DiscScale;

    /// <summary>Distance from the shared centre to the 4 cardinal needle tips of the drawn disc.</summary>
    public const float DiscHalfPx = DrawnDiscQuadPx * 0.5f;

    /// <summary><c>L2UI_CH3.Radar.radar_n</c> source texture (white glyph on transparency, opaque bbox 3..13).</summary>
    public const float NorthTexturePx = 16f;

    /// <summary>
    /// On-screen north-mark quad in the compass HUD (tinted with <see cref="NorthTintColor"/>).
    /// #2933: native 16x16, as the original <c>radar_n</c> quad (<c>UCanvas::DrawRadarEtc</c>). The 12 px quad
    /// from #2572 resampled the 16x16 texture by 0.75 with bilinear filtering, which broke the 1 px strokes
    /// and the diagonal of the <c>N</c> ("damaged" letter).
    /// </summary>
    public const float NorthPx = NorthTexturePx;

    /// <summary>Half-size of the visible opaque <c>N</c> glyph (11x11 inside 16x16) at <see cref="NorthPx"/>.</summary>
    public const float NorthVisibleHalfPx = 11f / NorthTexturePx * NorthPx * 0.5f;

    /// <summary>Opaque glyph centre offset inside <c>radar_n.png</c> (bbox centre (8,8) vs box centre (7.5,7.5)).</summary>
    public const float NorthArtworkOffsetXPx = 0.5f / NorthTexturePx * NorthPx;

    /// <summary>Opaque glyph centre offset inside <c>radar_n.png</c> (bbox centre (8,8) vs box centre (7.5,7.5)).</summary>
    public const float NorthArtworkOffsetYPx = 0.5f / NorthTexturePx * NorthPx;

    /// <summary>Retail compass north letter colour (white <c>radar_n</c> texture × red tint).</summary>
    public static readonly UnityEngine.Color NorthTintColor = new(1f, 0f, 0f, 1f);

    /// <summary><c>radar_myself</c> source texture size (16x16).</summary>
    public const float SelfTexturePx = 16f;

    /// <summary><c>radar_myself</c> quad; the texture is 16x16.</summary>
    public const float SelfPx = 16f;

    /// <summary>
    /// Visible silhouette centre offset inside <c>radar_myself.png</c>: opaque bbox is (4,0)-(12,14),
    /// centre (8.0, 7.0) vs box centre (7.5, 7.5) => (+0.5, -0.5) px in 16x16 texture space.
    /// Compensating this centres the visible player silhouette directly on the radar crosshair.
    /// </summary>
    public const float SelfArtworkOffsetXPx = 0.5f / SelfTexturePx * SelfPx;

    /// <summary>
    /// Vertical pivot of <c>radar_myself</c> as a fraction of its height: 0 = bottom edge (feet), 0.5 = centre.
    /// #2933: the player icon is centred by the feet, so the bottom edge of the 16x16 image sits on the radar
    /// centre. The original <c>.psk</c> / UI anchor of <c>radar_myself</c> was not found in the extracted refs;
    /// the visible feet occupy rows 13..14, about 1 px above the bottom edge of the image.
    /// </summary>
    public const float SelfPivotY = 0f;

    /// <summary>
    /// Outward reach of the visible <c>N</c> beyond the north needle tip along the screen-space needle
    /// direction, at the cardinal bearings: visible half-size plus <see cref="QuestRadarOrientation.NorthTipGapPx"/>.
    /// </summary>
    const float NorthOutwardReachPx = NorthVisibleHalfPx + QuestRadarOrientation.NorthTipGapPx;

    /// <summary>
    /// #2933 screen-edge shift of the whole radar, leftwards, in px. <c>RadarContainerWnd</c> is anchored
    /// TOP_RIGHT (0,0), so its right edge is the screen right edge. With the native 16 px <c>N</c> the visible
    /// glyph reaches <c>CenterPx + DiscHalfPx + NorthVisibleHalfPx + NorthTipGapPx + NorthVisibleHalfPx</c>
    /// = 51 + 42 + 5.5 + 0.5 + 5.5 = 104.5 when north points right, i.e. 2.5 px past the screen edge
    /// (<see cref="DiscScale"/> 0.84 was tuned for the 12 px <c>N</c>). The <c>N</c> is neither slid along the
    /// rim nor pushed inward onto the needle; instead the whole radar moves left by this amount, so the
    /// disc keeps its size and the <c>N</c> keeps its exact north direction. The <c>N</c> may extend past the
    /// 102x102 container, whose overflow is visible.
    /// </summary>
    public static readonly float ScreenEdgeShiftLeftPx = System.Math.Max(0f,
        CenterPx(ContainerPx) + DiscHalfPx + NorthOutwardReachPx + NorthVisibleHalfPx - ContainerPx);

    /// <summary>
    /// #2933 screen-edge shift of the whole radar, downwards, in px. When north points up at the most open
    /// disc tilt (<see cref="QuestRadarOrientation.MaxDiscVerticalScale"/> 0.94) the top of the visible native
    /// <c>N</c> is at <c>51 - 42 * 0.94 - 5.5 - 0.5 - 5.5</c> = 0.02, still on screen, so this shift is 0.
    /// </summary>
    public static readonly float ScreenEdgeShiftDownPx = System.Math.Max(0f,
        -(CenterPx(ContainerPx) - DiscHalfPx * QuestRadarOrientation.MaxDiscVerticalScale
          - NorthOutwardReachPx - NorthVisibleHalfPx));

    /// <summary><c>radar_target</c> source texture size (8x8, opaque full-bleed).</summary>
    public const float TargetTexturePx = 8f;

    /// <summary>
    /// On-screen radar target blip quad: native 8x8 <c>radar_target</c> scaled by the shared
    /// <see cref="DiscScale"/> (6.72 px). The compass HUD has no zoom control, so the size is constant.
    /// </summary>
    public const float TargetPx = TargetTexturePx * DiscScale; // 6.72

    /// <summary>
    /// Blip rim radius in the original 100 px geometry: <c>DiscQuadPx * 0.5 - 16 * 0.5 - 2</c> = 40,
    /// the radius used by <c>tools/ui-extract/compose_radar_reference.py</c> to place <c>radar_target</c>
    /// on the east needle. Scaled by <see cref="DiscScale"/> together with the disc.
    /// </summary>
    public const float OriginalRimRadiusPx = DiscQuadPx * 0.5f - NorthTexturePx * 0.5f - 2f;

    /// <summary>Drawn blip rim radius after <see cref="DiscScale"/>.</summary>
    public const float RimRadiusPx = OriginalRimRadiusPx * DiscScale;

        /// <summary>
    /// Resolves the radar container pixel size without misinterpreting percentage style lengths
    /// (such as <c>width: 100%</c> on the <c>Radar</c> child before first layout pass) as 100 px.
    /// </summary>
    public static float ResolveContainerSizePx(float resolvedWidth, float styleWidthValue, bool styleWidthIsPixels)
    {
        if (!float.IsNaN(resolvedWidth) && resolvedWidth > 1f)
            return resolvedWidth;
        if (styleWidthIsPixels && !float.IsNaN(styleWidthValue) && styleWidthValue > 1f)
            return styleWidthValue;
        return ContainerPx;
    }

    /// <summary>Single shared centre coordinate for every radar part inside <paramref name="containerPx"/>.</summary>
    public static float CenterPx(float containerPx) => containerPx * 0.5f;

    /// <summary>Draw order back-to-front, exactly as <c>UCanvas::DrawRadarBack..DrawRadarEtc</c>.</summary>
    public enum Part
    {
        Back,
        Arrow,
        North,
        Self,
        Target,
    }

    /// <summary>Parts <see cref="QuestRadarHud"/> draws, back-to-front.</summary>
    public static readonly Part[] DrawOrder =
    {
        Part.Back,
        Part.Arrow,
        Part.North,
        Part.Self,
        Part.Target,
    };

    /// <summary>
    /// Original parts Fineage does not draw yet, with the geometry the 2026-12-09 <c>LineageDecos.ukx</c>
    /// export measured. Declared instead of silently skipped so a missing part is a known gap, not a
    /// mystery (AGENTS.md rule 2/4). <c>SizePx</c> is 0 where the export recorded no size.
    /// </summary>
    public static readonly UndrawnPart[] UndrawnParts =
    {
        new UndrawnPart("radar_time", 0f, "clock/ring part, 32 vertices in the .psk export; size not measured"),
        new UndrawnPart("radar_dot_enemy", 5f, "enemy target dot"),
        new UndrawnPart("radar_dot_party", 5f, "party member dot"),
        new UndrawnPart("radar_dot_tutorial1", 5f, "tutorial target dot 1"),
        new UndrawnPart("radar_dot_tutorial2", 5f, "tutorial target dot 2"),
        new UndrawnPart("ln", 0f, "named by the original draw list; absent from the LineageDecos.ukx export index, geometry not extracted"),
    };

    /// <summary>Resource path of a drawn part (textures live in <c>Data/UI/Map/Radar</c>).</summary>
    public static string ResourcePath(Part part) => part switch
    {
        Part.Back => "Data/UI/Map/Radar/radar_back",
        Part.Arrow => "Data/UI/Map/Radar/radar_arrow",
        Part.North => "Data/UI/Map/Radar/radar_n",
        Part.Self => "Data/UI/Map/Radar/radar_myself",
        Part.Target => "Data/UI/Map/Radar/radar_target",
        _ => null,
    };

    /// <summary>Every drawn part's resource path, in draw order (the catalog's validation list).</summary>
    public static string[] ResourcePaths()
    {
        var paths = new string[DrawOrder.Length];
        for (int i = 0; i < DrawOrder.Length; i++)
            paths[i] = ResourcePath(DrawOrder[i]);
        return paths;
    }

    /// <summary>Size of one part's quad in pixels, from the original geometry.</summary>
    public static float SizeOf(Part part) => part switch
    {
        Part.Back => DrawnDiscQuadPx,
        Part.Arrow => DrawnDiscQuadPx,
        Part.North => NorthPx,
        Part.Self => SelfPx,
        Part.Target => TargetPx,
        _ => 0f,
    };

    /// <summary>Rect of one part inside the 102x102 <c>RadarContainerWnd</c>; every part is a centred quad.</summary>
    public static void PartRect(Part part, out float left, out float top, out float sizePx) =>
        PartRect(part, ContainerPx, out left, out top, out sizePx);

    /// <summary>Rect of one part inside a container of <paramref name="containerPx"/>; every part is a centred quad.</summary>
    public static void PartRect(Part part, float containerPx, out float left, out float top, out float sizePx)
    {
        sizePx = SizeOf(part);
        float center = CenterPx(containerPx);
        left = center - sizePx * 0.5f;
        top = center - sizePx * 0.5f;
    }

    /// <summary>
    /// Rect for <c>radar_myself</c> inside <paramref name="containerPx"/>. Horizontally the visible silhouette
    /// is centred on <see cref="CenterPx"/>; vertically the image is anchored by <see cref="SelfPivotY"/>:
    /// #2933 puts the bottom edge (feet) of the 16x16 image on the radar centre, <c>top = center - SelfPx</c>.
    /// </summary>
    public static void SelfRect(float containerPx, out float left, out float top, out float sizePx)
    {
        sizePx = SelfPx;
        float center = CenterPx(containerPx);
        left = center - sizePx * 0.5f - SelfArtworkOffsetXPx;
        top = center - sizePx * (1f - SelfPivotY);
    }

    /// <summary>A part of the original radar that Fineage does not draw yet.</summary>
    public readonly struct UndrawnPart
    {
        public readonly string QuadName;
        public readonly float SizePx;
        public readonly string Note;

        public UndrawnPart(string quadName, float sizePx, string note)
        {
            QuadName = quadName;
            SizePx = sizePx;
            Note = note;
        }
    }
}
