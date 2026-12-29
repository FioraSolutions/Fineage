
using UnityEngine;

public partial class MovementTarget
{
    /// <summary>Ground click arrival: no ring slack; locomotion runs until within this radius.</summary>
    public const float PointArrivalMeters = 0.02f;

    private object _objectPoint;
    private float _distance;
    private bool _isRunning;
    private MovementTargetKind _kind;







}
