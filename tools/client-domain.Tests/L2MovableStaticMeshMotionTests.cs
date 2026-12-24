using Xunit;

namespace Fineage.Client.Domain.Tests;

public sealed class L2MovableStaticMeshMotionTests
{
    [Fact]
    public void Motion_fields_are_preserved_for_future_engine_dll_verification()
    {
        var rate = new L2UeRotatorInt { Pitch = 100, Yaw = 80, Roll = 60 };
        var max = new L2UeRotatorInt { Pitch = 200, Yaw = 120, Roll = 80 };
        Assert.True(L2MovableStaticMeshMotion.HasMotion(rate, max));

        var record = new L2MovableStaticMeshRecord
        {
            RotatorRate = rate,
            RotatorMax = max,
            AccelRatio = L2RotatorTime.DefaultOne,
        };
        Assert.True(record.HasMotion);
    }

    [Fact]
    public void Zero_rate_or_max_means_no_motion_flag()
    {
        var rate = new L2UeRotatorInt { Yaw = 50 };
        var max = new L2UeRotatorInt { Yaw = 100 };

        Assert.False(L2MovableStaticMeshMotion.HasMotion(rate, new L2UeRotatorInt()));
        Assert.False(L2MovableStaticMeshMotion.HasMotion(new L2UeRotatorInt(), max));
    }

    [Fact]
    public void Classifier_treats_MovableStaticMeshActor_as_reconstructed()
    {
        Assert.True(L2WorldExportClassifier.IsReconstructedClass("MovableStaticMeshActor"));
    }
}