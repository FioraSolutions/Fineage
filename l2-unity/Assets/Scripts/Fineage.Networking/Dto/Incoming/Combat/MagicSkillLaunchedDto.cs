public class MagicSkillLaunchedDto : IWireDto
{
    private int _objectId;
    private int _skillId;
    private int _skillLvl;
    private int[] _targetArray;
    private Hit[] _hits = System.Array.Empty<Hit>();

    public int ObjectId { get => _objectId; }
    public int SkillId { get => _skillId; }
    public int SkillLvl { get => _skillLvl; }
    public int[] TargetArray { get => _targetArray; }
    /// <summary>Server-rolled damage rows of a damage skill (empty otherwise).</summary>
    public Hit[] Hits { get => _hits; }

    public void InitFromNet(int objectId, int skillId, int skillLvl, int[] targets, Hit[] hits)
    {
        _objectId = objectId;
        _skillId = skillId;
        _skillLvl = skillLvl;
        _targetArray = targets ?? System.Array.Empty<int>();
        _hits = hits ?? System.Array.Empty<Hit>();
    }

    public void ReadFrom(PacketReader reader)
    {
         _objectId = reader.ReadI();
         _skillId = reader.ReadI();
         _skillLvl = reader.ReadI();
        int _targetSize = reader.ReadI();
        _targetArray = new int[_targetSize];
        for (int i = 0; i < _targetSize; i++)
        {
            _targetArray[i] = reader.ReadI();
        }
        // Debug.Log("");
    }
}
