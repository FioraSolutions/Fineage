using Fineage.TerrainBsp;
using Xunit;

namespace Fineage.Client.Domain.Tests;

public sealed class L2BspPolyFlagsNotSolidTests
{
    [Fact]
    public void NotSolid_polygon_renders_but_does_not_collide()
    {
        string[] flags = L2BspPolyFlags.Decode(L2BspPolyFlags.NotSolid | L2BspPolyFlags.TwoSided);
        Assert.True(L2BspPolyFlags.ShouldRenderPolygon(flags, "Castle_Kent_t.Kent_capet_m"));
        Assert.False(L2BspPolyFlags.ShouldCollide(flags));
    }

    [Fact]
    public void NotSolid_brush_renders()
    {
        string[] flags = L2BspPolyFlags.Decode(L2BspPolyFlags.NotSolid);
        Assert.True(L2BspPolyFlags.ShouldRenderBrush(flags));
    }

    [Fact]
    public void Invisible_and_portal_polygons_still_do_not_render()
    {
        Assert.False(L2BspPolyFlags.ShouldRenderPolygon(L2BspPolyFlags.Decode(L2BspPolyFlags.Invisible | L2BspPolyFlags.NotSolid), "Castle_Kent_t.Kent_capet_m"));
        Assert.False(L2BspPolyFlags.ShouldRenderPolygon(L2BspPolyFlags.Decode(L2BspPolyFlags.Portal), "Castle_Kent_t.Kent_capet_m"));
        Assert.False(L2BspPolyFlags.ShouldRenderBrush(L2BspPolyFlags.Decode(L2BspPolyFlags.Invisible)));
    }
}
