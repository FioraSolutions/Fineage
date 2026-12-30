/// <summary>
/// Local locomotion goal type. Point clicks use zero chase slack; pawn chase uses <see cref="ChaseStopRing"/>.
/// </summary>
public enum MovementTargetKind
{
    Point = 0,
    PawnChase = 1,
}