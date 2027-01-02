using System;

namespace Fineage.Net.Contract
{
    public static partial class NetCodec
    {
        public static byte[] EncodeDoorGateAnswer(DoorGateAnswerNetMsg m) =>
            Write(w => w.WriteInt32(m.Response));

        public static bool TryDecodeDoorGateAnswer(ReadOnlySpan<byte> p, out DoorGateAnswerNetMsg message)
        {
            if (p.Length < sizeof(int))
            {
                message = default!;
                return false;
            }

            message = new DoorGateAnswerNetMsg { Response = new Reader(p).ReadInt32() };
            return true;
        }

        public static DoorGateAnswerNetMsg DecodeDoorGateAnswer(ReadOnlySpan<byte> p) =>
            TryDecodeDoorGateAnswer(p, out var message)
                ? message
                : throw new InvalidDataException("DoorGateAnswer payload too short.");
    }
}
