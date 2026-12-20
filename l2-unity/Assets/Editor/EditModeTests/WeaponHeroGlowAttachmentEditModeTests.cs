using NUnit.Framework;
using UnityEngine;

/// <summary>#2561 — hero-glow attachment lifecycle on equipped weapon meshes.</summary>
public sealed class WeaponHeroGlowAttachmentEditModeTests
{
    const string StandInPrefabPath = "Data/Effects/e_u088_a/e_u088_a";
    const string HeroBowGlowPrefabPath = "Data/Effects/e_u092_i/e_u092_i";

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