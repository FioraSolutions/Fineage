using NUnit.Framework;
using UnityEngine;

/// <summary>#2561 — hero-glow attachment lifecycle on equipped weapon meshes.</summary>
public sealed class WeaponHeroGlowAttachmentEditModeTests
{
    const string StandInPrefabPath = "Data/Effects/e_u088_a/e_u088_a";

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
}