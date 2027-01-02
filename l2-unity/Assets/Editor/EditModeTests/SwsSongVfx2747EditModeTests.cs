using System.Collections;
using System.Reflection;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.TestTools;

/// <summary>
/// Refs #2747: SWS song overhead sword upright (tip-up) and cast-end release phase after server hit.
/// Mechanism: sword_mesh00 +90° MeshSpin pitch via generator overrides (#3057); fixed-duration cast
/// presentation outlives server hit like BD dances (#2746 / #3057).
/// </summary>
public sealed class SwsSongVfx2747EditModeTests
{
    const float RetailSongCastHitSeconds = 2.5f;
    const float UprightPitchUru = 0.25f;

    const string SwordMeshAssetPath =
        "Assets/Resources/Data/StaticMeshes/LineageEffectsStaticmeshes/sword_mesh00.asset";

    const string SongEarthPrefab =
        "Assets/Resources/Data/Effects/viz_264/ph_song_of_earth_ta/ph_song_of_earth_ta.prefab";

    static readonly string[] SwsSongCastPrefabPaths =
    {
        SongEarthPrefab,
        "Assets/Resources/Data/Effects/viz_265/ph_song_of_life_ta/ph_song_of_life_ta.prefab",
        "Assets/Resources/Data/Effects/viz_267/ph_song_of_warding_ta/ph_song_of_warding_ta.prefab",
        "Assets/Resources/Data/Effects/viz_268/ph_song_of_wind_ta/ph_song_of_wind_ta.prefab",
        "Assets/Resources/Data/Effects/viz_269/ph_song_of_hunter_ta/ph_song_of_hunter_ta.prefab",
        "Assets/Resources/Data/Effects/viz_270/ph_song_of_invocation_ta/ph_song_of_invocation_ta.prefab",
    };

    static readonly FieldInfo LiveByCastIdField = typeof(SkillCastProductionVisualDirector).GetField(
        "LiveByCastId", BindingFlags.NonPublic | BindingFlags.Static);

    [Test]
    public void Song_cast_prefabs_symbol_sword_uses_upright_start_spin_pitch()
    {
        Mesh swordMesh = AssetDatabase.LoadAssetAtPath<Mesh>(SwordMeshAssetPath);
        Assert.IsNotNull(swordMesh);

        foreach (string prefabPath in SwsSongCastPrefabPaths)
        {
            GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(prefabPath);
            Assert.IsNotNull(prefab, prefabPath);
            MeshRenderer[] renderers = prefab.GetComponentsInChildren<MeshRenderer>(true);
            bool foundSword = false;
            for (int i = 0; i < renderers.Length; i++)
            {
                MeshFilter filter = renderers[i].GetComponent<MeshFilter>();
                if (filter == null || filter.sharedMesh != swordMesh)
                {
                    continue;
                }

                foundSword = true;
                Material mat = renderers[i].sharedMaterial;
                Assert.IsNotNull(mat, prefabPath + " sword symbol material");
                Vector4 pitch = mat.GetVector("_StartSpinPitchRangeUc");
                Assert.AreEqual(UprightPitchUru, pitch.x, 1e-4f, prefabPath + " pitch min");
                Assert.AreEqual(UprightPitchUru, pitch.y, 1e-4f, prefabPath + " pitch max");
            }

            Assert.IsTrue(foundSword, prefabPath + " must contain sword_mesh00 overhead symbol");
        }
    }

    [Test]
    public void Song_of_earth_cast_presentation_outlives_server_hit_for_post_cast_phase()
    {
        GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(SongEarthPrefab);
        Assert.IsNotNull(prefab);
        float presentation =
            CastEmitterPlaybackWindow.MaxCastPresentationSeconds(RetailSongCastHitSeconds, prefab.transform);
        Assert.Greater(presentation, RetailSongCastHitSeconds + 1f,
            "ring/sword fade must continue after cast channel ends");
        Assert.GreaterOrEqual(presentation, 11f, "UC authored 11s symbol lifetime");

        SkillVisualCatalog catalog = SkillVisualRuntime.Catalog();
        SkillVisualResolution resolution = catalog.Resolve(264, 1, HasPrefab);
        float life = SkillVisualPlayback.ResolveCastPresentationLifeSeconds(
            RetailSongCastHitSeconds,
            resolution);
        Assert.Greater(life, RetailSongCastHitSeconds + 1f);
        Assert.GreaterOrEqual(life, 11f);
    }

    [UnityTest]
    public IEnumerator Completed_cast_end_outlives_song_visual_instead_of_teardown()
    {
        var director = new SkillCastProductionVisualDirector(BuildMagic(264), null, null);
        var live = (System.Collections.IDictionary)LiveByCastIdField.GetValue(null);
        live.Clear();
        GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(SongEarthPrefab);
        GameObject root = Object.Instantiate(prefab);
        var castId = new SkillCastId(72747, 1UL);
        try
        {
            RegisterHandle(live, castId, root, RetailSongCastHitSeconds, 11f);
            director.EndCast(castId, SkillCastEndReason.Completed);
            yield return null;
            Assert.IsTrue(root.activeInHierarchy, "song cast VFX root must survive Completed EndCast");
            Assert.IsNotNull(
                root.GetComponent<SkillCastVisualOutlive>(),
                "presentation must detach to outlive for post-hit release phase");
        }
        finally
        {
            if (root != null)
            {
                Object.DestroyImmediate(root);
            }

            live.Clear();
            SkillCastVisualOutlive.EndForCaster(castId.CasterObjectId);
        }
    }

    [UnityTest]
    public IEnumerator Detach_animation_does_not_hide_song_fixed_duration_emitters()
    {
        var director = new SkillCastProductionVisualDirector(BuildMagic(264), null, null);
        var live = (System.Collections.IDictionary)LiveByCastIdField.GetValue(null);
        live.Clear();
        GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(SongEarthPrefab);
        GameObject root = Object.Instantiate(prefab);
        try
        {
            RegisterHandle(live, new SkillCastId(72747, 2UL), root, RetailSongCastHitSeconds, 11f);
            director.DetachAnimation(new SkillCastId(72747, 2UL));
            yield return null;
            ParticleGroupV2[] groups = root.GetComponentsInChildren<ParticleGroupV2>(true);
            Assert.Greater(groups.Length, 0);
            for (int i = 0; i < groups.Length; i++)
            {
                if (groups[i] != null && groups[i].HasFixedDuration)
                {
                    Assert.IsTrue(groups[i].gameObject.activeInHierarchy);
                }
            }
        }
        finally
        {
            if (root != null)
            {
                Object.DestroyImmediate(root);
            }

            live.Clear();
        }
    }

    static MagicSkillUseDto BuildMagic(int skillId)
    {
        MagicSkillUseDto dto = new MagicSkillUseDto();
        dto.InitFromNet(7001, 0, skillId, 1, 80, 80, 0, 0, 0, 0, 0, 0, 0);
        return dto;
    }

    static void RegisterHandle(
        System.Collections.IDictionary live,
        SkillCastId castId,
        GameObject root,
        float serverHitSeconds,
        float presentationLifeSeconds)
    {
        System.Type directorType = typeof(SkillCastProductionVisualDirector);
        System.Type handleType = directorType.GetNestedType(
            "SkillCastVisualHandle",
            BindingFlags.NonPublic);
        object handle = System.Activator.CreateInstance(handleType, castId);
        handleType.GetField("VisualRoot").SetValue(handle, root);
        handleType.GetField("ServerHitSeconds").SetValue(handle, serverHitSeconds);
        handleType.GetField("PresentationLifeSeconds").SetValue(handle, presentationLifeSeconds);
        live[castId] = handle;
    }

    static bool HasPrefab(string assetKey) =>
        SkillVisualRuntime.TryLoadPrefab(assetKey, out _, out _);
}