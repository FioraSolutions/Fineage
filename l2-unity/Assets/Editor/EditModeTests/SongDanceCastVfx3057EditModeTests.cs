using NUnit.Framework;
using UnityEditor;
using UnityEngine;

/// <summary>Refs #3057: Song/Dance cast VFX must outlive server cast hit through fixed-duration emitters.</summary>
public sealed class SongDanceCastVfx3057EditModeTests
{
    const float RetailSongCastHitSeconds = 2.5f;

    static readonly (int SkillId, string PrefabPath)[] SongCastPrefabs =
    {
        (264, "Assets/Resources/Data/Effects/viz_264/ph_song_of_earth_ta/ph_song_of_earth_ta.prefab"),
        (265, "Assets/Resources/Data/Effects/viz_265/ph_song_of_life_ta/ph_song_of_life_ta.prefab"),
        (267, "Assets/Resources/Data/Effects/viz_267/ph_song_of_warding_ta/ph_song_of_warding_ta.prefab"),
        (268, "Assets/Resources/Data/Effects/viz_268/ph_song_of_wind_ta/ph_song_of_wind_ta.prefab"),
        (269, "Assets/Resources/Data/Effects/viz_269/ph_song_of_hunter_ta/ph_song_of_hunter_ta.prefab"),
        (270, "Assets/Resources/Data/Effects/viz_270/ph_song_of_invocation_ta/ph_song_of_invocation_ta.prefab"),
    };

    [Test]
    public void Song_cast_prefabs_extend_presentation_past_server_hit()
    {
        foreach ((int skillId, string path) in SongCastPrefabs)
        {
            GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            Assert.IsNotNull(prefab, "skill " + skillId + " prefab at " + path);
            float presentation =
                CastEmitterPlaybackWindow.MaxCastPresentationSeconds(RetailSongCastHitSeconds, prefab.transform);
            Assert.Greater(presentation, RetailSongCastHitSeconds + 1f,
                "skill " + skillId + " must keep sword/ring VFX after cast ends");
        }
    }

    [Test]
    public void Skill_visual_lifetime_for_song_of_earth_outlives_cast_hit()
    {
        SkillVisualCatalog catalog = SkillVisualRuntime.Catalog();
        SkillVisualResolution resolution = catalog.Resolve(264, 1, HasPrefab);
        float life = SkillVisualPlayback.ResolveCastPresentationLifeSeconds(
            RetailSongCastHitSeconds,
            resolution);
        Assert.Greater(life, RetailSongCastHitSeconds + 1f);
        Assert.GreaterOrEqual(life, 11f);
    }

    static bool HasPrefab(string assetKey)
    {
        return SkillVisualRuntime.TryLoadPrefab(assetKey, out _, out _);
    }
}