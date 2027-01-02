/// <summary>Mobius / Interlude mount type byte on UserInfo and Ride packets.</summary>
public static class InterludeMountKind
{
    public const byte None = 0;
    public const byte Strider = 1;
    public const byte Wyvern = 2;

    public static bool IsGroundMount(byte mountKind) => mountKind == Strider;

    public static bool IsFlyingMount(byte mountKind) => mountKind == Wyvern;

    public static bool IsRiding(byte mountKind) => mountKind != None;
}