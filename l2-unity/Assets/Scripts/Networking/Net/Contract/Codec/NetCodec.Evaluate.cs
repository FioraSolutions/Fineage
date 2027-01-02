using System;

namespace Fineage.Net.Contract
{
    public static partial class NetCodec
    {
        public static byte[] EncodeEvaluateRequest(EvaluateRequestNetMsg m) =>
            Write(w => w.WriteInt32(m.TargetObjectId));

        public static EvaluateRequestNetMsg DecodeEvaluateRequest(ReadOnlySpan<byte> p) =>
            new EvaluateRequestNetMsg { TargetObjectId = new Reader(p).ReadInt32() };
    }
}