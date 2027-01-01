using NUnit.Framework;
using UnityEditor;
using UnityEngine;

/// <summary>Refs #2714: Fishing guild NPCs (Hufs / fisherA, wharfinger) idle with embedded pole.</summary>
public sealed class NpcFishingGuildPoleIdle2714EditModeTests
{
    const string FisherPrefab =
        "Assets/Resources/Data/Animations/LineageNPCs/a_fisherA_Mhuman_m00/a_fisherA_Mhuman_m00.prefab";
    const string WharfingerPrefab =
        "Assets/Resources/Data/Animations/LineageNPCs/a_wharfinger_MHuman_m00/a_wharfinger_MHuman_m00.prefab";

    [OneTimeSetUp]
    public void LoadTables()
    {
        AnimTweenTable.Instance.Initialize();
        InterludeAnimResourceTakeTable.EnsureLoaded();
    }

    [Test]
    public void MeshStemWith_wait_Pole_catalog_row_normalizes_unarmed_to_pole_stance()
    {
        Assert.IsTrue(
            InterludeAnimResourceTakeTable.MeshStemHasWaitPoleCatalogRow(
                "a_fisherA_Mhuman_m00",
                "a_wharfinger_MHuman_anim"));
        Assert.IsFalse(
            InterludeAnimResourceTakeTable.MeshStemHasWaitPoleCatalogRow(
                "a_traderC_Mhuman_m00",
                "a_wharfinger_MHuman_anim"));

        Assert.AreEqual(
            "pole",
            NpcAnimationClipBinder.NormalizeWeaponSuffixForMesh(
                "a_fisherA_Mhuman_m00",
                "a_wharfinger_MHuman_anim",
                null,
                AnimTweenTable.Instance));
        Assert.IsNull(
            NpcAnimationClipBinder.NormalizeWeaponSuffixForMesh(
                "a_traderC_Mhuman_m00",
                "a_wharfinger_MHuman_anim",
                null,
                AnimTweenTable.Instance),
            "traderC uses plain AnimTween Wait (hand take), not pole or 1hs normalization");
    }

    [Test]
    public void Wharfinger_prefab_resolves_wait_Pole_on_base_wait_slot()
    {
        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(WharfingerPrefab);
        Assert.IsNotNull(prefab);

        var animator = prefab.GetComponentInChildren<Animator>(true);
        Assert.IsNotNull(animator);
        AnimationClip wait = NpcWaitClipResolver.ResolveBaseWait(animator);
        Assert.IsNotNull(wait);
        StringAssert.Contains("wait_pole", wait.name.ToLowerInvariant());
    }

    [Test]
    public void Spawn_bind_fisherA_builds_locomotion_override_with_wait_Pole_clip()
    {
        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(FisherPrefab);
        var animator = prefab.GetComponentInChildren<Animator>(true);
        var source = animator.runtimeAnimatorController as AnimatorOverrideController;
        Assert.IsNotNull(source);

        AnimatorOverrideController built = NpcAnimationClipBinder.BuildLocomotionOverride(
            source,
            "a_fisherA_Mhuman_m00",
            null);
        Assert.IsNotNull(built);

        var probe = new GameObject("probe");
        var probeAnim = probe.AddComponent<Animator>();
        probeAnim.runtimeAnimatorController = built;
        AnimationClip wait = NpcWaitClipResolver.ResolveBaseWait(probeAnim);
        Object.DestroyImmediate(probe);

        Assert.IsNotNull(wait);
        StringAssert.Contains("wait_pole", wait.name.ToLowerInvariant());
    }
}