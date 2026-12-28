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
    /// Non-zero hints are player level − target level for attackable targets. Zero means no level-diff tint
    /// (self, merchants, guides) — resolved display still uses <see cref="TargetNameColorResolver"/> with entity context.
    /// </summary>
    public static string ColorFromInterludeHint(int colorHint)
    {
        if (colorHint == 0)
            return InterludeTargetNameColor.DefaultWhite;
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