[OutgoingCommandPacket(typeof(RequestCrystallizeItemCommand))]
public sealed class RequestCrystallizeItem : OutgoingWirePacket<RequestCrystallizeItemDto>
{
    protected override byte Opcode => (byte)GameClientPacketType.RequestCrystallizeItem;

    public RequestCrystallizeItem(RequestCrystallizeItemCommand command) : this(command.ObjectId, command.Count) { }

    public RequestCrystallizeItem(int objectId, int count)
    {
        Dto.ObjectId = objectId;
        Dto.Count = count;
    }
}