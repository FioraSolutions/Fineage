
using UnityEngine;

public partial class MovementTarget
{
    public MovementTarget(object objectPoint , float distance , bool isRunning)
    {
        _objectPoint = objectPoint;
        _distance = distance;
        _isRunning = isRunning;
        _kind = KindFromObject(objectPoint);
    }

    public void Set(object objectPoint, float distance, bool isRunning)
    {
        _objectPoint = objectPoint;
        _distance = distance;
        _isRunning = isRunning;
        _kind = KindFromObject(objectPoint);
    }

    public MovementTarget(Entity entity, float distance)
    {
        _objectPoint = entity.transform;
        _distance = distance;
        _isRunning = true;
        _kind = MovementTargetKind.PawnChase;
    }

    public MovementTargetKind Kind => _kind;

    public bool IsPointTarget() => _kind == MovementTargetKind.Point;

    public bool IsPawnChaseTarget() => _kind == MovementTargetKind.PawnChase;

    public bool IsRunningServer()
    {
        return _isRunning;
    }

    /// <summary>
    /// Whether the pawn should keep locomoting toward <paramref name="targetPosition"/>.
    /// Point goals use <see cref="PointArrivalMeters"/> (no chase slack).
    /// </summary>
    public bool NeedsApproach(Vector3 self, Vector3 targetPosition)
    {
        if (_kind == MovementTargetKind.Point)
            return VectorUtils.Distance2D(self, targetPosition) > PointArrivalMeters;

        return ChaseStopRing.NeedsApproach(self, targetPosition, _distance);
    }

    /// <summary>Wyvern flight uses full 3D distance for click-to-move point goals.</summary>
    public bool NeedsApproachFly(Vector3 self, Vector3 targetPosition)
    {
        if (_kind == MovementTargetKind.Point)
            return (targetPosition - self).sqrMagnitude > PointArrivalMeters * PointArrivalMeters;

        return NeedsApproach(self, targetPosition);
    }

    static MovementTargetKind KindFromObject(object objectPoint)
    {
        if (objectPoint is Transform)
            return MovementTargetKind.PawnChase;
        return MovementTargetKind.Point;
    }
}
