using System;

namespace Fineage.Net.Contract
{
    public static partial class NetCodec
    {
        public static byte[] EncodeSetupGauge(SetupGaugeNetMsg m) => Write(w =>
        {
            w.WriteInt32(m.Color);
            w.WriteInt32(m.CurrentMs);
            w.WriteInt32(m.MaxMs);
        });

        public static SetupGaugeNetMsg DecodeSetupGauge(ReadOnlySpan<byte> p)
        {
            var r = new Reader(p);
            return new SetupGaugeNetMsg
            {
                Color = r.ReadInt32(),
                CurrentMs = r.ReadInt32(),
                MaxMs = r.ReadInt32(),
            };
        }
    }
}