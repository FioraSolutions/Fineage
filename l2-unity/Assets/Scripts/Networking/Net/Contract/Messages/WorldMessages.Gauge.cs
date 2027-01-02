namespace Fineage.Net.Contract
{
    /// <summary>Interlude SetupGauge colors (SetupGauge.java).</summary>
    public static class SetupGaugeColor
    {
        public const int Blue = 0;
        public const int Red = 1;
        public const int Cyan = 2;
        public const int Green = 3;
    }

    /// <summary>
    /// Mobius SetupGauge (retail 0x6D): color + remaining ms + max ms (Interlude writes the same value twice).
    /// </summary>
    public sealed class SetupGaugeNetMsg
    {
        public int Color { get; set; }
        public int CurrentMs { get; set; }
        public int MaxMs { get; set; }
    }
}