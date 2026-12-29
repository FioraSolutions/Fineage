public class MyTargetSelectDto : IWireDto
{
    private int _objectId;
    private int _colorHint;
    private string _color;


    public int ObjectId { get => _objectId; }
    /// <summary>Raw Mobius / zone hint: level diff (player − target) when attackable; 0 when not.</summary>
    public int ColorHint { get => _colorHint; }
    /// <summary>Legacy resolved hex for callers that have not wired <see cref="ColorHint"/> yet.</summary>
    public string Color { get => _color; }


    /// <summary>Fineage Net <c>MyTargetSelected</c> (1008) color hint.</summary>
    public static MyTargetSelectDto FromNet(int objectId, int colorHint)
    {
        var dto = new MyTargetSelectDto();
        dto._objectId = objectId;
        dto._colorHint = colorHint;
        dto._color = ColorFromInterludeHint(colorHint);
        return dto;
    }

    /// <summary>
    /// Maps server colour hints (player level − target level when attackable; 0 when equal or not level-tinted)
    /// through the retail seven-band table. Peaceful targets with hint 0 still render white via
    /// <see cref="TargetNameColorResolver.ResolveHex"/>.
    /// </summary>
    public static string ColorFromInterludeHint(int colorHint)
    {
        return InterludeTargetNameColor.GetHexFromLevelDiff(colorHint);
    }

    public void ReadFrom(PacketReader reader)
    {
        _objectId = reader.ReadI();
        _colorHint = reader.ReadSh();
        _color = ColorFromInterludeHint(_colorHint);
        reader.ReadI();
    }
}