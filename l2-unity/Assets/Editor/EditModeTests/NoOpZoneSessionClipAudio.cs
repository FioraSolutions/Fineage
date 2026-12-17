/// <summary>EditMode hosts that tear down <see cref="NetSession"/> without playing clip audio.</summary>
public sealed class NoOpZoneSessionClipAudio : IZoneSessionClipAudio
{
    public static readonly NoOpZoneSessionClipAudio Instance = new NoOpZoneSessionClipAudio();

    public void EndZoneSession()
    {
    }
}
