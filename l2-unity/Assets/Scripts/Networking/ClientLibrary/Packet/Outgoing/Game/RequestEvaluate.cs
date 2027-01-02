[OutgoingCommandPacket(typeof(RequestEvaluateCommand))]
public sealed class RequestEvaluate : OutgoingWirePacket<RequestEvaluateDto>
{
    protected override byte Opcode => (byte)GameClientPacketType.RequestEvaluate;

    public RequestEvaluate(RequestEvaluateCommand command) : this(command.TargetObjectId) { }

    public RequestEvaluate(int targetObjectId)
    {
        Dto.TargetObjectId = targetObjectId;
    }
}