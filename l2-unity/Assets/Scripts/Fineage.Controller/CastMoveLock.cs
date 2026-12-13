public static class CastMoveLock
{
    public static bool IsLocked => CastLease.IsHeld || AnimChannel.IsHeld(AnimChannel.Kind.Cast);
}
