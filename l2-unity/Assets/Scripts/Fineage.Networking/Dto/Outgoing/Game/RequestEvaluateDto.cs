public sealed class RequestEvaluateDto : IOutgoingDto
{
    public int TargetObjectId;

    public void WriteTo(PacketWriter writer)
    {
        writer.WriteI(TargetObjectId);
    }
}