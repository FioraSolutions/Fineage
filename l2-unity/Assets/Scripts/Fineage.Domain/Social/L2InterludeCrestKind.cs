/// <summary>Mobius <see cref="Fineage.Net.Contract.CrestDataNetMsg"/> / pledge command crest kind.</summary>
public static class L2InterludeCrestKind
{
    public const int Pledge = 0;
    public const int Large = 1;
    public const int Ally = 2;

    public static bool TryGetPixelSize(int kind, out int width, out int height)
    {
        switch (kind)
        {
            case Pledge:
                width = 16;
                height = 12;
                return true;
            case Ally:
                width = 8;
                height = 12;
                return true;
            case Large:
                width = 64;
                height = 64;
                return true;
            default:
                width = 0;
                height = 0;
                return false;
        }
    }
}