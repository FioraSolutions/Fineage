using System.Collections.Generic;
using System.IO;
using System.Text.RegularExpressions;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

/// <summary>#2561 — hero-glow parsing, attachment, layer inheritance, and fail-loud errors for all 11 Infinity weapons.</summary>
public sealed class WeaponHeroGlowAttachmentEditModeTests
{
    const string StandInPrefabPath = "Data/Effects/e_u088_a/e_u088_a";
    const string HeroBowGlowPrefabPath = "Data/Effects/e_u092_i/e_u092_i";

    static readonly (int ItemId, string EffectName, bool DualHand, float OffsetX, float OffsetY)[] AllInfinityWeapons =
    {
        (6611, "LineageEffect.e_u092_a", false, 5.0f, 0.0f),
        (6612, "LineageEffect.e_u092_b", false, 9.0f, 0.0f),
        (6613, "LineageEffect.e_u092_c", false, 15.0f, 0.0f),
        (6614, "LineageEffect.e_u092_d", false, 21.5f, 0.0f),
        (6615, "LineageEffect.e_u092_e", false, 25.0f, 0.0f),
        (6616, "LineageEffect.e_u092_f", false, 32.5f, 0.0f),
        (6617, "LineageEffect.e_u092_g", false, 5.0f, 0.0f),
        (6618, "LineageEffect.e_u092_h", true,  0.0f, 0.0f),
        (6619, "LineageEffect.e_u092_i", false, 0.0f, 1.0f),
        (6620, "LineageEffect.e_u092_j", true,  5.0f, 0.0f),
        (6621, "LineageEffect.e_u092_k", false, 28.0f, 0.0f),
    };

    [TearDown]
    public void TearDown()
    {
        foreach (var view in Object.FindObjectsByType<ItemWeaponHeroGlowView>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            Object.DestroyImmediate(view.gameObject);
    }

    [Test]
    public void All_11_infinity_hero_weapons_parse_attach_instantiate_and_inherit_layer_at_enchant_zero()
    {
        Dictionary<int, string[]> rows = LoadWeapongrpRows();

        foreach (var spec in AllInfinityWeapons)
        {
            Assert.IsTrue(rows.TryGetValue(spec.ItemId, out string[] cols), "Missing weapongrp row for itemId=" + spec.ItemId);
            Assert.IsTrue(
                WeaponHeroEffect.TryParseInterludeRow(cols, out bool isHero, out WeaponHeroHandEffect right, out WeaponHeroHandEffect left),
                "Failed to parse hero row for itemId=" + spec.ItemId);
            Assert.IsTrue(isHero, "Expected is_hero=1 for itemId=" + spec.ItemId);
            Assert.AreEqual(spec.EffectName, right.LineageEffectName, "right effA itemId=" + spec.ItemId);
            Assert.AreEqual(spec.OffsetX, right.Attach.OffsetX, 1e-3f, "right OffsetX itemId=" + spec.ItemId);
            Assert.AreEqual(spec.OffsetY, right.Attach.OffsetY, 1e-3f, "right OffsetY itemId=" + spec.ItemId);
            Assert.AreEqual(1f, right.Attach.ScaleX, 1e-3f, "right ScaleX itemId=" + spec.ItemId);
            Assert.AreEqual(1f, right.Attach.ScaleY, 1e-3f, "right ScaleY itemId=" + spec.ItemId);

            if (spec.DualHand)
            {
                Assert.AreEqual(spec.EffectName, left.LineageEffectName, "left effB itemId=" + spec.ItemId);
                Assert.AreEqual(spec.OffsetX, left.Attach.OffsetX, 1e-3f, "left OffsetX itemId=" + spec.ItemId);
                Assert.AreEqual(spec.OffsetY, left.Attach.OffsetY, 1e-3f, "left OffsetY itemId=" + spec.ItemId);
                Assert.AreEqual(1f, left.Attach.ScaleX, 1e-3f, "left ScaleX itemId=" + spec.ItemId);
                Assert.AreEqual(1f, left.Attach.ScaleY, 1e-3f, "left ScaleY itemId=" + spec.ItemId);
            }

            var hand = new GameObject("weapon" + spec.ItemId);
            hand.layer = 8;
            try
            {
                var view = hand.AddComponent<ItemWeaponHeroGlowView>();
                view.Apply(right, spec.ItemId);

                Transform anchor = hand.transform.Find(ItemWeaponHeroGlowView.AnchorName);
                Assert.IsNotNull(anchor, "Missing anchor for itemId=" + spec.ItemId);
                Assert.AreEqual(8, anchor.gameObject.layer, "Anchor must inherit weapon layer for itemId=" + spec.ItemId);

                BaseEffect live = anchor.GetComponentInChildren<BaseEffect>(true);
                Assert.IsNotNull(live, "Missing BaseEffect instance for itemId=" + spec.ItemId);
                Assert.AreEqual(8, live.gameObject.layer, "Effect root must inherit weapon layer for itemId=" + spec.ItemId);

                ParticleGroupV2[] emitters = live.GetComponentsInChildren<ParticleGroupV2>(true);
                Assert.Greater(emitters.Length, 0, "Expected non-empty ParticleGroupV2 emitters for itemId=" + spec.ItemId);

                view.Clear();
                Assert.IsNull(hand.transform.Find(ItemWeaponHeroGlowView.AnchorName), "Anchor not cleared for itemId=" + spec.ItemId);
            }
            finally
            {
                Object.DestroyImmediate(hand);
            }
        }
    }

    [Test]
    public void Non_hero_weapons_with_is_hero_minus_one_are_not_classified_as_hero_weapons()
    {
        Dictionary<int, string[]> rows = LoadWeapongrpRows();
        int[] nonHeroIds = { 1, 2, 6364, 6371 };

        foreach (int itemId in nonHeroIds)
        {
            Assert.IsTrue(rows.TryGetValue(itemId, out string[] cols), "Missing weapongrp row for itemId=" + itemId);
            bool parsed = WeaponHeroEffect.TryParseInterludeRow(cols, out bool isHero, out var right, out _);
            Assert.IsFalse(isHero, "Non-hero weapon itemId=" + itemId + " must have isHero=false");
            if (itemId is 6364 or 6371)
            {
                Assert.IsTrue(parsed, "c_u eff rows should parse attachment metadata for itemId=" + itemId);
                Assert.IsTrue(right.Present, "Expected effA on itemId=" + itemId);
            }
            else
            {
                Assert.IsFalse(parsed, "Non-hero weapon without effA itemId=" + itemId + " should not parse");
            }
        }
    }

    [Test]
    public void ItemWeaponHeroGlowView_logs_error_when_effect_prefab_is_missing()
    {
        const int missingItemId = 9996619;
        var hand = new GameObject("weapon" + missingItemId);
        try
        {
            var view = hand.AddComponent<ItemWeaponHeroGlowView>();
            var missing = new WeaponHeroHandEffect(
                "LineageEffect.e_u092_missing_test_fx",
                new WeaponHeroAttach(0f, 0f, 0f, 1f, 1f));

            LogAssert.Expect(
                LogType.Error,
                new Regex(@"[WeaponHeroEffect].*itemId=9996619.*Data/Effects/e_u092_missing_test_fx/e_u092_missing_test_fx"));
            view.Apply(missing, missingItemId);

            Assert.IsNull(hand.transform.Find(ItemWeaponHeroGlowView.AnchorName));
        }
        finally
        {
            Object.DestroyImmediate(hand);
        }
    }

    [Test]
    public void ItemWeaponHeroGlowView_spawns_and_clears_on_unequip()
    {
        GameObject prefab = Resources.Load<GameObject>(StandInPrefabPath);
        Assert.IsNotNull(prefab, "Resources/" + StandInPrefabPath);

        var hand = new GameObject("weapon66919");
        hand.transform.localScale = Vector3.one;
        var view = hand.AddComponent<ItemWeaponHeroGlowView>();

        var effect = new WeaponHeroHandEffect(
            "LineageEffect.e_u088_a",
            new WeaponHeroAttach(0f, 1f, 0f, 1f, 1f));
        view.Apply(effect, 6619);

        Assert.IsNotNull(hand.transform.Find(ItemWeaponHeroGlowView.AnchorName));
        BaseEffect live = hand.GetComponentInChildren<BaseEffect>(true);
        Assert.IsNotNull(live);

        view.Clear();
        Assert.IsNull(hand.transform.Find(ItemWeaponHeroGlowView.AnchorName));
        Assert.IsNull(hand.GetComponentInChildren<BaseEffect>(true));

        Object.DestroyImmediate(hand);
    }

    [Test]
    public void ItemWeaponHeroGlowView_respects_authored_RespawnDeadParticles_after_host_bind()
    {
        GameObject prefab = Resources.Load<GameObject>(HeroBowGlowPrefabPath);
        Assert.IsNotNull(prefab, "Resources/" + HeroBowGlowPrefabPath);

        var hand = new GameObject("weapon66919");
        var view = hand.AddComponent<ItemWeaponHeroGlowView>();
        var effect = new WeaponHeroHandEffect(
            "LineageEffect.e_u092_i",
            new WeaponHeroAttach(0f, 1f, 0f, 1f, 1f));
        view.Apply(effect, 6619);

        // UC equip bursts (SpriteEmitter5/6): RespawnDeadParticles=False — must stay one-shot.
        AssertHostOwnedRespawnPolicy(hand, "SpriteEmitter5", expectRespawn: false);
        AssertHostOwnedRespawnPolicy(hand, "SpriteEmitter6", expectRespawn: false);
        // Persistent streams (e.g. SpriteEmitter4): RespawnDeadParticles=True — keep looping.
        AssertHostOwnedRespawnPolicy(hand, "SpriteEmitter4", expectRespawn: true);

        view.Clear();
        Object.DestroyImmediate(hand);
    }

    static Dictionary<int, string[]> LoadWeapongrpRows()
    {
        string path = Path.Combine(Application.streamingAssetsPath, "Data/Meta/Weapongrp_interlude.txt");
        Assert.IsTrue(File.Exists(path), path);

        var rows = new Dictionary<int, string[]>();
        foreach (string line in File.ReadLines(path))
        {
            if (line.StartsWith("tag	"))
                continue;
            string[] cols = line.Split('	');
            if (cols.Length > 1 && int.TryParse(cols[1], out int id))
                rows[id] = cols;
        }

        return rows;
    }

    static void AssertHostOwnedRespawnPolicy(GameObject root, string emitterObjectName, bool expectRespawn)
    {
        ParticleGroupV2[] groups = root.GetComponentsInChildren<ParticleGroupV2>(true);
        ParticleGroupV2 match = null;
        for (int i = 0; i < groups.Length; i++)
        {
            if (groups[i].gameObject.name == emitterObjectName)
            {
                match = groups[i];
                break;
            }
        }

        Assert.IsNotNull(match, "ParticleGroupV2 " + emitterObjectName);
        ParticleGroupAuthoring authoring = match.CaptureAuthoring();
        Assert.IsTrue(authoring.hostOwnedEmission, emitterObjectName + " should be host-owned after BindLifetimeToHost");
        Assert.AreEqual(
            expectRespawn,
            authoring.respawnDeadParticles,
            emitterObjectName + " host-owned respawn policy");
    }
}
