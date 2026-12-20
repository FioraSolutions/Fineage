using NUnit.Framework;
using UnityEngine;

/// <summary>
/// #2290 — standing pawns must not get root transform ping-pong from idle gravity settle.
/// </summary>
public sealed class IdlePawnGroundStability2290EditModeTests
{
    [Test]
    public void Idle_dead_zone_rejects_sub_centimeter_vertical_snap()
    {
        Vector3 feet = new Vector3(10f, 5f, 20f);
        Vector3 stood = new Vector3(10f, 5.01f, 20f);
        Assert.IsFalse(PawnGrounding.ShouldApplyGravitySnap(feet, stood, isMoving: false));
        Assert.IsTrue(PawnGrounding.ShouldApplyGravitySnap(feet, stood, isMoving: true));
    }

    [Test]
    public void Idle_dead_zone_allows_meaningful_vertical_correction()
    {
        Vector3 feet = new Vector3(0f, 1f, 0f);
        Vector3 stood = new Vector3(0f, 1.04f, 0f);
        Assert.IsTrue(PawnGrounding.ShouldApplyGravitySnap(feet, stood, isMoving: false));
    }

    [Test]
    public void Hysteresis_holds_previous_deck_when_probe_flickers()
    {
        const float serverY = 10f;
        float prev = 10.02f;
        float flickA = 10.05f;
        float flickB = 10.03f;

        Assert.AreEqual(prev, WorldGrounding.StabilizePickedHeight(serverY, flickA, prev), 1e-6f);
        Assert.AreEqual(prev, WorldGrounding.StabilizePickedHeight(serverY, flickB, prev), 1e-6f);

        float bigShift = 10.5f;
        Assert.AreEqual(bigShift, WorldGrounding.StabilizePickedHeight(serverY, bigShift, prev), 1e-6f);
    }

    [Test]
    public void Simulated_idle_frames_keep_stable_root_y()
    {
        Vector3 feet = new Vector3(100f, 12.01f, -50f);
        float serverY = 12f;
        float settledY = feet.y;
        bool hasSettled = true;

        float[] probeYs = { 12.012f, 12.018f, 12.009f, 12.016f, 12.011f };

        for (int frame = 0; frame < probeYs.Length; frame++)
        {
            Vector3 stood = new Vector3(feet.x, probeYs[frame], feet.z);
            if (hasSettled)
                stood.y = WorldGrounding.StabilizePickedHeight(serverY, stood.y, settledY);

            if (!PawnGrounding.ShouldApplyGravitySnap(feet, stood, isMoving: false))
                continue;

            feet = new Vector3(stood.x, stood.y, stood.z);
            settledY = feet.y;
            hasSettled = true;
        }

        Assert.AreEqual(12.01f, feet.y, 1e-5f, "Idle root Y must not walk across probe noise");
    }
}