using System;
using Xunit;

namespace Fineage.Client.Domain.Tests;

public sealed class L2MovableStaticMeshMotionTests
{
    [Fact]
    public void Offset_stays_within_rotator_max_on_every_axis()
    {
        var rate = new L2UeRotatorInt { Pitch = 100, Yaw = 80, Roll = 60 };
        var max = new L2UeRotatorInt { Pitch = 200, Yaw = 120, Roll = 80 };
        var accel = new L2RotatorTime { PitchTime = 1f, YawTime = 1f, RollTime = 1f };

        double lastPitch = double.NaN;
        for (double t = 0; t <= 40d; t += 0.05)
        {
            L2UeRotatorInt offset = L2MovableStaticMeshMotion.OffsetAt(t, rate, max, accel, 0.25);
            Assert.InRange(offset.Pitch, -200, 200);
            Assert.InRange(offset.Yaw, -120, 120);
            Assert.InRange(offset.Roll, -80, 80);
            if (!double.IsNaN(lastPitch))
                Assert.True(Math.Abs(offset.Pitch - lastPitch) <= 25,
                    "pitch jump " + Math.Abs(offset.Pitch - lastPitch) + " at t=" + t);
            lastPitch = offset.Pitch;
        }
    }

    [Fact]
    public void Zero_rate_or_max_is_a_no_op()
    {
        var rate = new L2UeRotatorInt { Yaw = 50 };
        var max = new L2UeRotatorInt { Yaw = 100 };
        var accel = L2RotatorTime.DefaultOne;

        Assert.False(L2MovableStaticMeshMotion.HasMotion(rate, new L2UeRotatorInt()));
        Assert.False(L2MovableStaticMeshMotion.HasMotion(new L2UeRotatorInt(), max));

        L2UeRotatorInt offset = L2MovableStaticMeshMotion.OffsetAt(10d, rate, new L2UeRotatorInt(), accel, 0d);
        Assert.Equal(0, offset.Pitch);
        Assert.Equal(0, offset.Yaw);
        Assert.Equal(0, offset.Roll);
    }

    [Fact]
    public void Classifier_treats_MovableStaticMeshActor_as_reconstructed()
    {
        Assert.True(L2WorldExportClassifier.IsReconstructedClass("MovableStaticMeshActor"));
    }
}