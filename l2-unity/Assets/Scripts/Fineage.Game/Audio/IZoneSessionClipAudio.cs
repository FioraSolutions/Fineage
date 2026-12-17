/// <summary>
/// Zone clip buses (cast / voice / 2D session SFX) torn down when the net session host ends.
/// </summary>
public interface IZoneSessionClipAudio
{
    void EndZoneSession();
}
