public sealed class RequestCrystallizeItemDto : IOutgoingDto
{
    public int ObjectId;
    public int Count;

    public void WriteTo(PacketWriter writer)
    {
        writer.WriteI(ObjectId);
        writer.WriteI(Count);
    }
}