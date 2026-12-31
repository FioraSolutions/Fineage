using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.TestTools;

/// <summary>Refs #3057: bard song/dance cast VFX outlive short cast bar via authored UC duration.</summary>
public sealed class SongCastVfxLifetime3057EditModeTests
{
    const string SongOfEarthTaPrefab =
        "Assets/Resources/Data/Effects/viz_264/ph_song_of_earth_ta/ph_song_of_earth_ta.prefab";

    static readonly FieldInfo OutlivesField = typeof(StationaryPart).GetField(
        "_outlivesForAuthoredCastTail",
        BindingFlags.Instance | BindingFlags.NonPublic);

    static readonly FieldInfo LiveByCastIdField = typeof(SkillCastProductionVisualDirector).GetField(
        "LiveByCastId",
        BindingFlags.NonPublic | BindingFlags.Static);

    static readonly int[] SongDanceCastingSkillIds =
    {
        264, 265, 266, 267, 268, 269, 270, 363,
        271, 272, 273, 274, 275, 276, 277, 367,
        5103,
    };

    [OneTimeSetUp]
    public void BindSkillgrp() => EditModeSkillgrp.Bind();

    [Test]
    public void Song_of_earth_cast_presentation_is_eleven_seconds_at_typical_hit()
    {
        SkillVisualResolution resolution = ResolveSongOfEarthRow();
        const float serverHit = 2.5f;
        float life = SkillVisualPlayback.ResolveCastPresentationLifeSeconds(serverHit, resolution);
        Assert.GreaterOrEqual(life, 11f - 0.05f, "ph_song_of_earth_ta authored timeline must outlive the cast bar");
        Assert.LessOrEqual(life, 11.5f);
    }

    [Test]
    public void Authored_tail_exceeds_cast_bound_for_song_prefab()
    {
        GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(SongOfEarthTaPrefab);
        Assert.IsNotNull(prefab);
        const float serverHit = 2.5f;
        BaseEffect effect = prefab.GetComponent<BaseEffect>();
        Assert.IsNotNull(effect);
        float authored = CastEmitterPlaybackWindow.MaxAuthoredCastPresentationSeconds(effect);
        float castBound = CastEmitterPlaybackWindow.MaxCastPresentationSeconds(serverHit, effect);
        Assert.GreaterOrEqual(authored, 11f - 0.05f);
        Assert.Greater(authored, castBound + 0.5f);
        Assert.IsTrue(CastEmitterPlaybackWindow.CastPresentationNeedsAuthoredTail(serverHit, effect));
    }

    [Test]
    public void Stationary_part_binds_authored_streams_for_song_cast()
    {
        GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(SongOfEarthTaPrefab);
        GameObject instance = UnityEngine.Object.Instantiate(prefab);
        try
        {
            var part = new StationaryPart();
            var cast = new MagicCastData { HitTime = 2.5f };
            BaseEffect effect = instance.GetComponent<BaseEffect>();
            part.ConfigurePlayback(effect, null, cast, default);
            Assert.IsTrue((bool)OutlivesField.GetValue(part));
            Assert.IsTrue(effect.IsLifetimeOwnedByAuthoredStreams);
        }
        finally
        {
            UnityEngine.Object.DestroyImmediate(instance);
        }
    }

    [Test]
    public void Aura_flare_short_hit_unchanged_by_authored_tail_rule()
    {
        SkillVisualCatalog catalog = SkillVisualRuntime.Catalog();
        SkillVisualResolution resolution = catalog.Resolve(1231, 1, HasPrefab);
        const float serverHit = 0.08f;
        float life = SkillVisualPlayback.ResolveCastPresentationLifeSeconds(serverHit, resolution);
        Assert.Greater(life, 0.85f);
        Assert.LessOrEqual(life, 0.95f, "Aura Flare 1231 must stay on the #3052 cast-bound extension only");

        GameObject auraPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(
            "Assets/Resources/Data/Effects/el_aura_burn_v1231/el_aura_burn_ca/el_aura_burn_ca.prefab");
        BaseEffect auraEffect = auraPrefab.GetComponent<BaseEffect>();
        Assert.IsFalse(CastEmitterPlaybackWindow.CastPresentationNeedsAuthoredTail(serverHit, auraEffect));
    }

    [UnityTest]
    public IEnumerator Cancel_after_50ms_does_not_leave_song_stationary_part_outliving()
    {
        MagicSkillUseDto magic = BuildSongMagic();
        var director = new SkillCastProductionVisualDirector(magic, null, null);
        var live = (IDictionary)LiveByCastIdField.GetValue(null);
        live.Clear();
        SkillCastId castId = new SkillCastId(8001, 9UL);
        GameObject root = new GameObject("song-visual-cancel");
        RegisterHandle(live, castId, root, 2.5f, 11f, hasReleased: false);
        try
        {
            director.EndCast(castId, SkillCastEndReason.Cancelled);
            Assert.IsTrue(root == null, "cancel before hit must tear down cast visual immediately");
        }
        finally
        {
            if (root != null)
            {
                UnityEngine.Object.DestroyImmediate(root);
            }

            live.Clear();
        }

        yield return null;
    }

    [Test]
    public void Affected_bard_and_clan_casting_skills_list_for_pr()
    {
        SkillVisualCatalog catalog = SkillVisualRuntime.Catalog();
        const float serverHit = 2.5f;
        var lines = new List<string>();
        for (int i = 0; i < SongDanceCastingSkillIds.Length; i++)
        {
            int skillId = SongDanceCastingSkillIds[i];
            SkillVisualResolution resolution = catalog.Resolve(skillId, 1, HasPrefab);
            float life = SkillVisualPlayback.ResolveCastPresentationLifeSeconds(serverHit, resolution);
            if (life >= 10.5f)
            {
                lines.Add(skillId + " presentation=" + life.ToString("F2") + "s");
            }
        }

        Assert.GreaterOrEqual(lines.Count, 15, "song/dance/clan level-up rows must use authored ~11s tail");
        Debug.Log("[#3057] Casting skills with authored song/dance tail @2.5s hit:\n" + string.Join("\n", lines));
    }

    static SkillVisualResolution ResolveSongOfEarthRow()
    {
        SkillVisualCatalog catalog = SkillVisualRuntime.Catalog();
        return catalog.Resolve(264, 1, HasPrefab);
    }

    static bool HasPrefab(string assetKey)
    {
        BaseEffect effect;
        string path;
        return SkillVisualRuntime.TryLoadPrefab(assetKey, out effect, out path);
    }

    static MagicSkillUseDto BuildSongMagic()
    {
        MagicSkillUseDto dto = new MagicSkillUseDto();
        dto.InitFromNet(8001, 0, 264, 1, 250, 250, 0, 0, 0, 0, 0, 0, 0);
        return dto;
    }

    static void RegisterHandle(
        IDictionary live,
        SkillCastId castId,
        GameObject root,
        float serverHit,
        float presentationLife,
        bool hasReleased)
    {
        Type handleType = typeof(SkillCastProductionVisualDirector).GetNestedType(
            "SkillCastVisualHandle",
            BindingFlags.NonPublic);
        object handle = Activator.CreateInstance(handleType, castId);
        handleType.GetField("VisualRoot").SetValue(handle, root);
        handleType.GetField("ServerHitSeconds").SetValue(handle, serverHit);
        handleType.GetField("PresentationLifeSeconds").SetValue(handle, presentationLife);
        live[castId] = handle;
        SkillCastEndLedger.BindPipelineCast(castId.CasterObjectId, castId.Generation, 264);
        if (hasReleased)
        {
            SkillCastEndLedger.MarkReleased(castId.CasterObjectId);
        }
    }
}