/// <summary>
/// The compass/radar parts, as the original Interlude client draws them inside
/// <c>RadarContainerWnd</c> (102x102, anchored TOP_RIGHT — <c>docs/ui-original/RadarMapWnd.json</c>).
///
/// Back-to-front layer order, exactly as the engine's <c>UCanvas::DrawRadarBack</c>,
/// <c>DrawRadarTarget</c> and <c>DrawRadarEtc</c> (engine.dll) and <c>NCRadarWnd::OnPaint</c>
/// (nwindow.dll) compose the window:
/// <list type="number">
/// <item><c>radar_back</c> — the metal compass disc with spikes, a 100x100 quad centred at (1,1);</item>
/// <item><c>radar_n</c> — the north mark on the rim (<see cref="QuestRadarOrientation"/>);</item>
/// <item><c>radar_myself</c> — the self blip at the centre (the <c>radar_center</c> quad in the .psk
/// export is drawn with this texture; there is no separate <c>radar_center</c> image);</item>
/// <item><c>radar_target</c> — the tracked quest blip, 8x8.</item>
/// </list>
/// Consequence: a part list without <c>radar_back</c>, or one that adds the disc after any other part,
/// draws the arrow and blips on the world instead of on the compass. Every part is a flat quad in the
/// XY plane, so its rect is fully described by a size and a centred offset in the container.
/// </summary>
public static class QuestRadarLayout
{
    /// <summary>Original <c>RadarContainerWnd</c> is 102x102; both disc parts are 100x100 quads centred in it.</summary>
    public const float ContainerPx = 102f;

    /// <summary><c>radar_back</c> disc quad (100x100, centred at (1,1)).</summary>
    public const float DiscQuadPx = 100f;

    /// <summary><c>L2UI_CH3.Radar.radar_n</c> source texture (white glyph on transparency).</summary>
    public const float NorthTexturePx = 16f;

    /// <summary>
    /// On-screen north-mark quad in the compass HUD (retail Interlude is red and smaller than the 16px texture;
    /// see <c>docs/ui-original/RadarMapWnd-retail-compass.png</c>). Tinted with <see cref="NorthTintColor"/>.
    /// </summary>
    public const float NorthPx = 12f;

    /// <summary>Retail compass north letter colour (white <c>radar_n</c> texture × red tint).</summary>
    public static readonly UnityEngine.Color NorthTintColor = new(1f, 0f, 0f, 1f);

    /// <summary><c>radar_myself</c> quad; the texture is 16x16.</summary>
    public const float SelfPx = 16f;

    /// <summary><c>radar_target</c> quad; the texture is 8x8.</summary>
    public const float TargetPx = 8f;

    /// <summary>
    /// Blip rim: the disc quad's half size, inset by half the north mark and the original 2 px border
    /// (<c>_sizePx * 0.5 - NorthSize * 0.5 - 2</c> before the disc quad was sourced from the table).
    /// Sourcing it from <see cref="DiscQuadPx"/> instead of the window (102) moves the rim 1 px inward.
    /// </summary>
    public const float RimRadiusPx = DiscQuadPx * 0.5f - NorthPx * 0.5f - 2f;

    /// <summary>Draw order back-to-front, exactly as <c>UCanvas::DrawRadarBack..DrawRadarEtc</c>.</summary>
    public enum Part
    {
        Back,
        Arrow,
        North,
        Self,
        Target,
    }

    /// <summary>
    /// One entry per part, in draw order. Adding a part means adding it here before it is drawn.
    /// </summary>
    /// <summary>Parts <see cref="QuestRadarHud"/> draws, back-to-front (no centre <c>radar_arrow</c> on retail compass).</summary>
    public static readonly Part[] DrawOrder =
    {
        Part.Back,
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
        new UndrawnPart("radar_arrow", DiscQuadPx,
            "centre blue ring+arrow texture; quest-guide effect elsewhere, not the retail compass HUD (#2570)"),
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
        Part.Back => DiscQuadPx,
        Part.Arrow => DiscQuadPx,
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
        left = (containerPx - sizePx) * 0.5f;
        top = left;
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
