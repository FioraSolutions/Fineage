using NUnit.Framework;
using UnityEngine;

public sealed class CameraZoomEditModeTests
{
    const float WorldScale = 0.85f / 1.6f;

    [Test]
    public void ResolveZoomAxis_zeros_when_mouse_over_ui()
    {
        Assert.AreEqual(0f, InterludeCameraZoom.ResolveZoomAxis(120f, mouseOverUi: true));
        Assert.AreEqual(0f, InterludeCameraZoom.ResolveZoomAxis(-0.5f, mouseOverUi: true));
    }

    [Test]
    public void ResolveZoomAxis_passes_raw_scroll_when_not_over_ui()
    {
        Assert.AreEqual(-6.5f, InterludeCameraZoom.ResolveZoomAxis(-6.5f, mouseOverUi: false), 1e-5f);
        Assert.AreEqual(1f, InterludeCameraZoom.ResolveZoomAxis(1f, mouseOverUi: false), 1e-5f);
        Assert.AreEqual(0f, InterludeCameraZoom.ResolveZoomAxis(0f, mouseOverUi: false), 1e-5f);
    }

    [Test]
    public void One_mac_wheel_gesture_moves_a_fraction_of_the_zoom_range()
    {
        // Measured gestures summed -47..-158 scroll units: 117.5..395 UU of the 1200 UU range.
        Assert.AreEqual(117.5f, 47f * InterludeCameraZoom.ZoomUuPerScrollUnit, 1e-3f);
        Assert.AreEqual(395f, 158f * InterludeCameraZoom.ZoomUuPerScrollUnit, 1e-3f);
    }

    [Test]
    public void ClampOffsetUu_matches_interlude_min_max()
    {
        Assert.AreEqual(InterludeCameraZoom.MinZoomOffsetUu, InterludeCameraZoom.ClampOffsetUu(-500f));
        Assert.AreEqual(InterludeCameraZoom.MaxZoomOffsetUu, InterludeCameraZoom.ClampOffsetUu(2000f));
        Assert.AreEqual(0f, InterludeCameraZoom.ClampOffsetUu(0f));
    }

    [Test]
    public void ViewDistanceMeters_spans_interlude_50_to_1250_uu()
    {
        float minM = InterludeCameraZoom.ViewDistanceMeters(InterludeCameraZoom.MinZoomOffsetUu, WorldScale);
        float maxM = InterludeCameraZoom.ViewDistanceMeters(InterludeCameraZoom.MaxZoomOffsetUu, WorldScale);
        float defaultM = InterludeCameraZoom.ViewDistanceMeters(0f, WorldScale);

        Assert.AreEqual(VectorUtils.ConvertL2UuToMeters(50f) * WorldScale, minM, 1e-4f);
        Assert.AreEqual(VectorUtils.ConvertL2UuToMeters(1250f) * WorldScale, maxM, 1e-4f);
        Assert.AreEqual(VectorUtils.ConvertL2UuToMeters(250f) * WorldScale, defaultM, 1e-4f);
    }

}