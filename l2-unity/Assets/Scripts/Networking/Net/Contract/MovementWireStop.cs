namespace Fineage.Net.Contract
{
    /// <summary>
    /// Mobius / Fineage zone wire: a halt at the current cell is a <c>MoveState</c> with origin == destination
    /// (backend <c>FanoutStopInPlace</c> / pickup <c>StopForGroundPickup</c>, Refs #2973).
    /// </summary>
    public static class MovementWireStop
    {
        public static bool IsInPlaceMoveState(MoveStateMsg move) =>
            move != null
            && move.OriginX == move.DestX
            && move.OriginY == move.DestY
            && move.OriginZ == move.DestZ;
    }
}