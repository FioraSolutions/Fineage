/// <summary>Playback importance for world one-shots under load (#3096). Lower numeric value = higher importance.</summary>
public enum WorldClipMixTier
{
    LocalHero = 0,
    CurrentTarget = 1,
    NearbyPlayer = 2,
    DistantCrowd = 3,
    AmbientMob = 4,
}