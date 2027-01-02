/// <summary>Interlude C6 overhead name row: ally crest (8×12), clan crest (16×12), then name.</summary>
public static class L2NameplateCrestLayout
{
    public const float AllyWidthPx = 8f;
    public const float ClanWidthPx = 16f;
    public const float HeightPx = 12f;
    public const float GapPx = 2f;
    public const float AllyClanGapPx = 2f;

    public struct RowLayout
    {
        public float TotalWidthPx;
        public float AllyLeftPx;
        public float ClanLeftPx;
        public float NameLeftPx;
        public bool ShowAlly;
        public bool ShowClan;
    }

    public static RowLayout Compute(float anchorX, float nameWidthPx, bool showAlly, bool showClan, float pixelScale = 1f)
    {
        float scale = pixelScale > 0f ? pixelScale : 1f;
        float allyW = showAlly ? AllyWidthPx * scale : 0f;
        float clanW = showClan ? ClanWidthPx * scale : 0f;
        float gaps = 0f;
        if (showAlly && showClan)
            gaps += AllyClanGapPx * scale;
        if ((showAlly || showClan) && nameWidthPx > 0f)
            gaps += GapPx * scale;

        float total = allyW + clanW + gaps + nameWidthPx;
        float left = anchorX - total * 0.5f;
        var layout = new RowLayout
        {
            ShowAlly = showAlly,
            ShowClan = showClan,
            TotalWidthPx = total,
            NameLeftPx = left + allyW + clanW + gaps,
        };
        layout.AllyLeftPx = left;
        layout.ClanLeftPx = showAlly ? left + allyW + AllyClanGapPx * scale : left;
        return layout;
    }
}