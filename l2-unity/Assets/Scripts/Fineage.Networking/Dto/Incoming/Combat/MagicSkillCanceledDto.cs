public sealed class MagicSkillCanceledDto : IWireDto
{
    public int ObjectId { get; private set; }

    public static MagicSkillCanceledDto FromNet(int objectId) => new MagicSkillCanceledDto { ObjectId = objectId };

    public void ReadFrom(PacketReader reader)
    {
        ObjectId = reader.ReadI();
    }
}
