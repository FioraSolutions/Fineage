/// <summary>Mobius <see cref="Fineage.Net.Contract.CrestDataNetMsg"/> / pledge command crest kind.</summary>
public static class L2InterludeCrestKind
{
    public const int Pledge = 0;
    public const int Large = 1;
    public const int Ally = 2;

    /// <summary>Visible pixels (BMP upload / UI draw).</summary>
    public static bool TryGetVisiblePixelSize(int kind, out int width, out int height)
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

    /// <summary>
    /// Interlude / aCis wire DDS surface size (DXT1 block grid): pledge 16×16, ally 8×16, large 64×64.
    /// Visible art is the top <see cref="TryGetVisiblePixelSize"/> rows; lower rows are padding.
    /// </summary>
    public static bool TryGetWireDdsSize(int kind, out int width, out int height)
    {
        if (!TryGetVisiblePixelSize(kind, out int vw, out int vh))
        {
            width = 0;
            height = 0;
            return false;
        }

        width = (vw + 3) / 4 * 4;
        height = (vh + 3) / 4 * 4;
        return true;
    }

    /// <summary>Total file size: 128-byte DDS header + DXT1 payload (w×h/2).</summary>
    public static bool TryGetExpectedWireDdsByteLength(int kind, out int length)
    {
        if (!TryGetWireDdsSize(kind, out int w, out int h))
        {
            length = 0;
            return false;
        }

        length = 128 + w * h / 2;
        return true;
    }

    [System.Obsolete("Use TryGetVisiblePixelSize")]
    public static bool TryGetPixelSize(int kind, out int width, out int height) =>
        TryGetVisiblePixelSize(kind, out width, out height);
}