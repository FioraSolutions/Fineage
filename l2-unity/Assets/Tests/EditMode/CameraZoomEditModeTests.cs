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
    public void ResolveZoomAxis_passes_normalized_scroll_when_not_over_ui()
    {
        Assert.AreEqual(1f, InterludeCameraZoom.ResolveZoomAxis(120f, mouseOverUi: false), 1e-5f);
        Assert.AreEqual(-1f, InterludeCameraZoom.ResolveZoomAxis(-120f, mouseOverUi: false), 1e-5f);
    }

    [Test]
    public void NormalizeScrollDelta_wheel_120_and_trackpad_fractions()
    {
        Assert.AreEqual(1f, InterludeCameraZoom.NormalizeScrollDelta(120f), 1e-5f);
        Assert.AreEqual(-2f, InterludeCameraZoom.NormalizeScrollDelta(-240f), 1e-5f);
        Assert.AreEqual(0.1f, InterludeCameraZoom.NormalizeScrollDelta(12f), 1e-5f);
        Assert.AreEqual(1f / 120f, InterludeCameraZoom.NormalizeScrollDelta(1f), 1e-5f);
        Assert.AreEqual(-0.5f / 120f, InterludeCameraZoom.NormalizeScrollDelta(-0.5f), 1e-5f);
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

    [Test]
    public void AdvanceCatchUpUu_converges_without_overshoot()
    {
        float current = 0f;
        float desired = 200f;
        for (int i = 0; i < 500; i++)
        {
            float next = InterludeCameraZoom.AdvanceCatchUpUu(current, desired, 0.016f);
            Assert.GreaterOrEqual(next, current - 1e-5f);
            Assert.LessOrEqual(next, desired + 1e-5f);
            current = next;
        }

        Assert.AreEqual(desired, current, 0.05f);
    }

    [Test]
    public void AdvanceCatchUpUu_small_delta_uses_scaled_speed()
    {
        // |delta| < 6 uses (temp/6)*50*dt; with dt=0.1 and temp=3 → 2.5 UU (still below overshoot cap).
        float step = InterludeCameraZoom.AdvanceCatchUpUu(0f, 3f, 0.1f);
        Assert.AreEqual(2.5f, step, 1e-4f);
    }
}