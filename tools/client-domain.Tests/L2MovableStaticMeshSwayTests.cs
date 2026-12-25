using System;
using UnityEngine;
using Xunit;

namespace Fineage.Client.Domain.Tests;

public sealed class L2MovableStaticMeshSwayTests
{
    static L2MovableStaticMeshRecord MakeVine(int rollRate = 200, int rollMax = 1000, float accel = 1f, bool hasPrePivot = true) =>
        new L2MovableStaticMeshRecord
        {
            ActorName = "MovableStaticMeshActor0",
            MeshRef = "Primitive_INDeco_Long003",
            LocationUu = new Vector3(100f, 200f, 300f),
            HasRotation = true,
            RotationUu = new L2UeRotatorInt { Pitch = 10, Yaw = 20, Roll = 30 },
            RotatorRate = new L2UeRotatorInt { Pitch = 0, Yaw = 0, Roll = rollRate },
            RotatorMax = new L2UeRotatorInt { Pitch = 0, Yaw = 0, Roll = rollMax },
            AccelRatio = new L2RotatorTime { PitchTime = accel, YawTime = accel, RollTime = accel },
            PrePivotUu = hasPrePivot ? new Vector3(0f, 0f, 3000f) : new Vector3(0f, 0f, 0f),
            HasPrePivot = hasPrePivot,
        };

    [Fact]
    public void EvaluateAxis_is_continuous_across_0_05_accelTime()
    {
        float below = L2MovableStaticMeshSway.EvaluateAxis(200, 1000, 0.0499f, 0.2f);
        float at = L2MovableStaticMeshSway.EvaluateAxis(200, 1000, 0.0500f, 0.2f);
        float above = L2MovableStaticMeshSway.EvaluateAxis(200, 1000, 0.0501f, 0.2f);

        Assert.True(Math.Abs(at - below) < 10f, $"Jump below 0.05: {below} -> {at}");
        Assert.True(Math.Abs(above - at) < 10f, $"Jump above 0.05: {at} -> {above}");
    }

    [Fact]
    public void EvaluateAxis_returns_zero_when_rate_or_max_is_zero()
    {
        Assert.Equal(0f, L2MovableStaticMeshSway.EvaluateAxis(0, 1000, 1f, 1.5f));
        Assert.Equal(0f, L2MovableStaticMeshSway.EvaluateAxis(200, 0, 1f, 1.5f));
        Assert.Equal(0f, L2MovableStaticMeshSway.EvaluateAxis(0, 0, 1f, 1.5f));
    }

    [Fact]
    public void EvaluateAxis_respects_sign_of_rate()
    {
        float pos = L2MovableStaticMeshSway.EvaluateAxis(200, 1000, 1f, 1.0f);
        float neg = L2MovableStaticMeshSway.EvaluateAxis(-200, 1000, 1f, 1.0f);
        Assert.True(pos > 0f);
        Assert.Equal(-pos, neg, precision: 3);
    }

    [Fact]
    public void EvaluateAxis_non_positive_accelTime_defaults_to_one()
    {
        float zero = L2MovableStaticMeshSway.EvaluateAxis(200, 1000, 0f, 1.25f);
        float negative = L2MovableStaticMeshSway.EvaluateAxis(200, 1000, -0.5f, 1.25f);
        float one = L2MovableStaticMeshSway.EvaluateAxis(200, 1000, 1f, 1.25f);
        Assert.Equal(one, zero, precision: 4);
        Assert.Equal(one, negative, precision: 4);
    }

    [Fact]
    public void V1_record_without_PrePivot_does_not_sway()
    {
        L2MovableStaticMeshRecord v1 = MakeVine(hasPrePivot: false);
        Assert.True(L2MovableStaticMeshSway.HasSwayParameters(v1));
        Assert.False(L2MovableStaticMeshSway.CanSway(v1));

        Vector3 rot = L2MovableStaticMeshSway.EvaluateRotationPitchYawRollUu(v1, 2.5f, 0.3f);
        Assert.Equal(10f, rot.x);
        Assert.Equal(20f, rot.y);
        Assert.Equal(30f, rot.z);
    }

    [Fact]
    public void V2_record_with_PrePivot_sways_around_base_rotation()
    {
        L2MovableStaticMeshRecord v2 = MakeVine(hasPrePivot: true);
        Assert.True(L2MovableStaticMeshSway.CanSway(v2));
        Assert.Equal(3000f, v2.PrePivotUu.z);

        Vector3 rot = L2MovableStaticMeshSway.EvaluateRotationPitchYawRollUu(v2, 2.5f, 0f);
        Assert.Equal(10f, rot.x);
        Assert.Equal(20f, rot.y);
        Assert.NotEqual(30f, rot.z);
    }

    [Fact]
    public void Default_phase_offset_spreads_indices_across_period_using_golden_ratio()
    {
        L2MovableStaticMeshRecord v2 = MakeVine(rollRate: 200, rollMax: 1000, accel: 1f);
        float period = L2MovableStaticMeshSway.ComputeAxisPeriodSeconds(200, 1000, 1f);
        Assert.Equal(20f, period, precision: 3);

        float p0 = L2MovableStaticMeshSway.ComputeDefaultPhaseOffsetSeconds(v2, 0);
        float p1 = L2MovableStaticMeshSway.ComputeDefaultPhaseOffsetSeconds(v2, 1);
        float p2 = L2MovableStaticMeshSway.ComputeDefaultPhaseOffsetSeconds(v2, 2);

        Assert.Equal(0f, p0, precision: 4);
        Assert.InRange(p1, 0f, period);
        Assert.InRange(p2, 0f, period);
        Assert.NotEqual(p1, p2);
    }
}
