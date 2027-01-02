using System.Collections;
using System.Reflection;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.TestTools;

/// <summary>Refs #2741 / #2746: Wind Walk sustained orbit VFX and BD Dance cast-end drain / outlive.</summary>
public sealed class WindWalkDanceVfx2741_2746EditModeTests
{
    const float RetailWindWalkCastHitSeconds = 4f;
    const float RetailDanceCastHitSeconds = 2.5f;

    const string WindWalkBubbleMat =
        "Assets/Resources/Data/Effects/m_u010_a_v1204/m_u010_c/SpriteEmitter1.mat";
    const string WindWalkPrefab =
        "Assets/Resources/Data/Effects/m_u010_a_v1204/m_u010_c/m_u010_c.prefab";

    const string SuSleepCloudMat =
        "Assets/Resources/Data/Effects/su_empower_v1069/su_sleep_ta/SpriteEmitter1.mat";
    const string DanceWarriorPrefab =
        "Assets/Resources/Data/Effects/viz_271/ph_dance_of_warrior_ta/ph_dance_of_warrior_ta.prefab";

    const string AuraBurnCaPrefab =
        "Assets/Resources/Data/Effects/el_aura_burn_v1231/el_aura_burn_ca/el_aura_burn_ca.prefab";

    static readonly FieldInfo LiveByCastIdField = typeof(SkillCastProductionVisualDirector).GetField(
        "LiveByCastId", BindingFlags.NonPublic | BindingFlags.Static);

    [Test]
    public void Wind_walk_skill_1204_cast_presentation_includes_caster_attached_shot_orbit()
    {
        SkillVisualCatalog catalog = SkillVisualRuntime.Catalog();
        SkillVisualResolution resolution = catalog.Resolve(1204, 1, HasPrefab);
        SkillVisualAction shot = resolution.Actions.Find(a => a.AssetKey == "m_u010_c");
        Assert.NotNull(shot);
        Assert.IsTrue(SkillVisualAttachOnRules.IsCasterAttachedSustainedShot(shot));

        float life = SkillVisualPlayback.ResolveCastPresentationLifeSeconds(
            RetailWindWalkCastHitSeconds,
            resolution);
        Assert.Greater(life, RetailWindWalkCastHitSeconds + 0.5f,
            "m_u010_c shot orbit must extend cast-root lifetime beyond server hit");
    }

    [Test]
    public void Wind_walk_m_u010_c_prefab_extends_presentation_past_server_hit()
    {
        GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(WindWalkPrefab);
        Assert.IsNotNull(prefab);
        float presentation =
            CastEmitterPlaybackWindow.MaxCastPresentationSeconds(RetailWindWalkCastHitSeconds, prefab.transform);
        Assert.Greater(presentation, RetailWindWalkCastHitSeconds);
    }

    [Test]
    public void Wind_walk_SpriteEmitter1_orbit_spin_motion_matches_uc_without_authored_revolution()
    {
        Assert.IsTrue(
            L2EffectMaterialShapeRebake.TryResolveEmitterForMat(
                WindWalkBubbleMat,
                out UcFileInfo info,
                out UcEmitterDefinition emitter,
                out _),
            WindWalkBubbleMat);
        Material mat = AssetDatabase.LoadAssetAtPath<Material>(WindWalkBubbleMat);
        Assert.IsNotNull(mat);
        Assert.IsFalse(emitter.UseRevolution, "retail Interlude m_u010_c WindParticle uses polar+velocity orbit, not UseRevolution");
        Assert.AreEqual(0f, mat.GetFloat("_UseRevolution"), 1e-4f);
        Assert.AreEqual(1f, mat.GetFloat("_SpinMode"), 1e-4f);
        Assert.AreEqual(2f, mat.GetFloat("_MotionMode"), 1e-4f);
        Assert.AreEqual(1.2f, mat.GetVector("_InitialDelayRange").x, 1e-3f);
        Assert.IsFalse(
            L2EffectMaterialRevolutionRebake.ApplyRevolutionFieldsOnly(mat, emitter, info.ClassName),
            "revolution rebake must be idempotent when UC has no UseRevolution");
    }

    [Test]
    public void Revolution_rebake_applies_uc_use_revolution_for_sleep_cloud()
    {
        Assert.IsTrue(
            L2EffectMaterialShapeRebake.TryResolveEmitterForMat(
                SuSleepCloudMat,
                out UcFileInfo info,
                out UcEmitterDefinition emitter,
                out _),
            SuSleepCloudMat);
        Assert.IsTrue(emitter.UseRevolution);
        Material mat = AssetDatabase.LoadAssetAtPath<Material>(SuSleepCloudMat);
        Assert.IsNotNull(mat);
        Assert.AreEqual(1f, mat.GetFloat("_UseRevolution"), 1e-4f);
        Assert.AreEqual(-2f, mat.GetVector("_RevolutionsPerSecondRangeZUc").x, 1e-3f);
        Assert.IsFalse(
            L2EffectMaterialRevolutionRebake.ApplyRevolutionFieldsOnly(mat, emitter, info.ClassName));
    }

    [Test]
    public void Dance_of_warrior_271_outlives_cast_hit_through_fixed_duration_emitters()
    {
        GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(DanceWarriorPrefab);
        Assert.IsNotNull(prefab);
        float presentation =
            CastEmitterPlaybackWindow.MaxCastPresentationSeconds(RetailDanceCastHitSeconds, prefab.transform);
        Assert.Greater(presentation, RetailDanceCastHitSeconds + 1f);

        SkillVisualCatalog catalog = SkillVisualRuntime.Catalog();
        SkillVisualResolution resolution = catalog.Resolve(271, 1, HasPrefab);
        float life = SkillVisualPlayback.ResolveCastPresentationLifeSeconds(
            RetailDanceCastHitSeconds,
            resolution);
        Assert.Greater(life, RetailDanceCastHitSeconds + 1f);
        Assert.GreaterOrEqual(life, 10f);
    }

    [UnityTest]
    public IEnumerator Detach_animation_does_not_hide_outliving_cast_visual()
    {
        var director = new SkillCastProductionVisualDirector(BuildMagic(1231), null, null);
        var live = (System.Collections.IDictionary)LiveByCastIdField.GetValue(null);
        live.Clear();
        GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(AuraBurnCaPrefab);
        GameObject root = Object.Instantiate(prefab);
        try
        {
            RegisterHandle(live, new SkillCastId(72746, 1UL), root, RetailDanceCastHitSeconds, 10f);
            director.DetachAnimation(new SkillCastId(72746, 1UL));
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
        var dto = new MagicSkillUseDto();
        var type = typeof(MagicSkillUseDto);
        type.GetField("_skillId", BindingFlags.NonPublic | BindingFlags.Instance).SetValue(dto, skillId);
        type.GetField("_skilllvl", BindingFlags.NonPublic | BindingFlags.Instance).SetValue(dto, 1);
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