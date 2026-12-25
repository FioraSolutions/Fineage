using System;
using UnityEngine;

/// <summary>UE2 <c>FRotator</c> as packed integers (65536 per turn).</summary>
public struct L2UeRotatorInt : IEquatable<L2UeRotatorInt>
{
    public int Pitch;
    public int Yaw;
    public int Roll;

    public static L2UeRotatorInt Zero => default;

    public bool Equals(L2UeRotatorInt other) =>
        Pitch == other.Pitch && Yaw == other.Yaw && Roll == other.Roll;

    public override bool Equals(object obj) => obj is L2UeRotatorInt other && Equals(other);

    public override int GetHashCode() => Pitch ^ (Yaw << 8) ^ (Roll << 16);

    public Vector3 ToPitchYawRollUu() => new Vector3(Pitch, Yaw, Roll);
}

/// <summary>Engine.u <c>L2RotatorTime</c> (PitchTime / YawTime / RollTime).</summary>
public struct L2RotatorTime : IEquatable<L2RotatorTime>
{
    public float PitchTime;
    public float YawTime;
    public float RollTime;

    public static L2RotatorTime DefaultOne => new L2RotatorTime { PitchTime = 1f, YawTime = 1f, RollTime = 1f };

    public bool Equals(L2RotatorTime other) =>
        PitchTime.Equals(other.PitchTime) && YawTime.Equals(other.YawTime) && RollTime.Equals(other.RollTime);

    public override bool Equals(object obj) => obj is L2RotatorTime other && Equals(other);

    public override int GetHashCode() =>
        PitchTime.GetHashCode() ^ (YawTime.GetHashCode() << 2) ^ (RollTime.GetHashCode() << 4);
}

/// <summary>One <c>MovableStaticMeshActor</c> placement and L2 swing parameters.</summary>
public sealed class L2MovableStaticMeshRecord
{
    public string ActorName;
    public string MeshRef;
    public Vector3 LocationUu;
    public L2UeRotatorInt RotationUu;
    public bool HasRotation;
    public float DrawScale = 1f;
    public Vector3 DrawScale3D = Vector3.one;
    public bool HasDrawScale3D;
    public L2UeRotatorInt RotatorRate;
    public L2UeRotatorInt RotatorMax;
    public L2RotatorTime AccelRatio = L2RotatorTime.DefaultOne;
    public float PhaseOffsetSeconds;
    public Vector3 PrePivotUu;
    /// <summary>False when loaded from a v1 L2MS archive (which had no PrePivot field).</summary>
    public bool HasPrePivot = true;

    public string ResourcesMeshPath =>
        L2MovableStaticMeshResources.ResourcesPathFromMeshRef(MeshRef);
}