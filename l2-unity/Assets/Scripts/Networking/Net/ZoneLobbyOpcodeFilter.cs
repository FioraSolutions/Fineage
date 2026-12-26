using Fineage.Net.Contract;

/// <summary>
/// Zone opcodes allowed while <see cref="NetSession.ZoneLobbyActive"/> (#2915).
/// Late world/gameplay packets are dropped without applying.
/// </summary>
static class ZoneLobbyOpcodeFilter
{
    public static bool IsAllowed(ushort opcode)
    {
        switch (opcode)
        {
            case NetOpcode.HelloAck:
            case NetOpcode.Reject:
            case NetOpcode.CharacterRoster:
            case NetOpcode.CreateResult:
            case NetOpcode.DeleteResult:
            case NetOpcode.Handoff:
            case NetOpcode.RestartResponse:
                return true;
            default:
                return false;
        }
    }
}