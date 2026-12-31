using System.Collections;
using System.Reflection;
using System.Text.RegularExpressions;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.TestTools;

/// <summary>
/// Refs #3095 / #3049 Combat PR C: melee hit impacts are not skill-cast visuals;
/// cast-owned playback still requires <see cref="SkillCastVisualTag"/>.
/// </summary>
public sealed class MeleeImpactSkillCastVisualTag3095EditModeTests
{
    const int NormalImpactEffectId = 99997;
    const int VisibleTargetId = 30951001;

    static readonly FieldInfo MissingTagLoggedField =
        typeof(SkillCastVisualTag).GetField("s_loggedMissingTag", BindingFlags.NonPublic | BindingFlags.Static);

    readonly System.Collections.Generic.Dictionary<int, CrowdDetailTier> _tiers =
        new System.Collections.Generic.Dictionary<int, CrowdDetailTier>();

    CrowdDetailTier GetTier(int id) =>
        _tiers.TryGetValue(id, out CrowdDetailTier tier) ? tier : CrowdDetailTier.T1Near;

    [SetUp]
    public void SetUp()
    {
        _tiers.Clear();
        _tiers[VisibleTargetId] = CrowdDetailTier.T1Near;
        VisibilityTierRegistry.Bind(GetTier, _ => true);
        ClearSkillCastVisualMissingTagDedupe();
    }

    [TearDown]
    public void TearDown()
    {
        VisibilityTierRegistry.Clear();
        ClearSkillCastVisualMissingTagDedupe();
    }

    [UnityTest]
    public IEnumerator PlayerImpactEffect_melee_composite_plays_without_skill_cast_tag_error_and_cleans_up()
    {
        EffectManager manager = CreateEffectManagerWithDatabase();
        try
        {
            manager.PlayerImpactEffect(
                id: NormalImpactEffectId,
                point: new Vector3(8f, 0f, 8f),
                impactDirection: Vector3.forward,
                targetEntityId: VisibleTargetId);

            GameObject composite = FindLiveImpactComposite();
            Assert.NotNull(composite, "melee impact composite should spawn and play");
            Assert.Greater(Time.time, 0f);

            LogAssert.NoUnexpectedReceived();

            yield return new WaitForSeconds(3.15f);

            Assert.IsNull(FindLiveImpactComposite(), "impact composite must destroy on configured lifetime");
            Assert.AreEqual(0, CountHitPointProxies(), "HitPointProxy must be destroyed with the impact composite");
        }
        finally
        {
            if (manager != null)
                Object.DestroyImmediate(manager.gameObject);
        }
    }

    [Test]
    public void Skill_cast_owned_composite_without_tag_still_logs_missing_tag_error()
    {
        var go = new GameObject("untagged-cast-composite-3095");
        CompositeEffectV2 composite = go.AddComponent<CompositeEffectV2>();
        composite.AssignResolvedParts(new[]
        {
            new StationaryPart
            {
                name = "noop_part",
                prefab = null,
                spawnTiming = CompositePartSpawnTiming.Immediate,
            }
        });
        composite.Setup(ScriptableObject.CreateInstance<EffectParticle>(), new MagicCastData(), go.transform);

        var missingTagLog = new Regex(
            "\\[SkillCastVisual\\] effect missing SkillCastVisualTag go=untagged-cast-composite-3095");
        LogAssert.Expect(LogType.Error, missingTagLog);
        composite.Play();
        LogAssert.NoUnexpectedReceived();

        Object.DestroyImmediate(go);
    }

    static EffectManager CreateEffectManagerWithDatabase()
    {
        EffectDatabase database = AssetDatabase.LoadAssetAtPath<EffectDatabase>(EffectDatabase.GlobalEffectDatabasePath);
        Assert.NotNull(database, "GlobalEffect.asset");

        var fxGo = new GameObject("effect-manager-3095");
        fxGo.SetActive(false);
        var manager = fxGo.AddComponent<EffectManager>();
        manager.database = database;
        fxGo.SetActive(true);
        return manager;
    }

    static GameObject FindLiveImpactComposite()
    {
        GameObject[] all = Resources.FindObjectsOfTypeAll<GameObject>();
        for (int i = 0; i < all.Length; i++)
        {
            GameObject go = all[i];
            if (go == null || !go.scene.IsValid())
                continue;
            if (go.name.StartsWith("shot_atk_simple_composite"))
                return go;
        }

        return null;
    }

    static int CountHitPointProxies()
    {
        int count = 0;
        GameObject[] all = Resources.FindObjectsOfTypeAll<GameObject>();
        for (int i = 0; i < all.Length; i++)
        {
            if (all[i] != null && all[i].name == "HitPointProxy")
                count++;
        }

        return count;
    }

    static void ClearSkillCastVisualMissingTagDedupe()
    {
        if (MissingTagLoggedField?.GetValue(null) is System.Collections.IDictionary set)
            set.Clear();
    }
}