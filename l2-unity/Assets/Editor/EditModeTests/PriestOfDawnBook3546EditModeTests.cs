using System.IO;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

/// <summary>
/// Refs #3546 — Priest of Dawn (<c>weapon_5802</c> / <c>dawnn_book_m00_wp</c>) book must sit on
/// <c>Sword Bone</c> in the retail <c>Wait_Hand</c> pose, not float offset from the wrist.
/// </summary>
public sealed class PriestOfDawnBook3546EditModeTests
{
    const string PriestPrefabPath =
        "Assets/Resources/Data/Animations/LineageNPCs/priest_of_dawn_m00/priest_of_dawn_m00.prefab";
    const string WaitHandClipPath =
        "Assets/Resources/Data/Animations/LineageNPCs/priest_of_dawn_m00/Model/priest_of_dawn_m00.ao_priest_of_dawn_m00.ao_ao_Wait_Hand.anim";
    const string DawnBookPrefabPath =
        "Assets/Resources/Data/Animations/LineageWeapons/dawnn_book_m00_wp.prefab";
    const string PriestMeshAnim = "priest_of_dawn_anim";

    const float MaxGripToSocketMeters = 0.025f;

    [Test]
    public void Dawn_book_on_priest_of_dawn_Sword_Bone_wait_hand_grip_is_at_socket()
    {
        var priestPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(PriestPrefabPath);
        var bookPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(DawnBookPrefabPath);
        var waitHand = AssetDatabase.LoadAssetAtPath<AnimationClip>(WaitHandClipPath);
        Assert.IsNotNull(priestPrefab, PriestPrefabPath);
        Assert.IsNotNull(bookPrefab, DawnBookPrefabPath);
        Assert.IsNotNull(waitHand, WaitHandClipPath);

        GameObject priest = Object.Instantiate(priestPrefab);
        GameObject book = Object.Instantiate(bookPrefab);
        try
        {
            waitHand.SampleAnimation(priest, 0f);

            Transform swordBone = priest.transform.FindRecursive("Sword Bone");
            Assert.IsNotNull(swordBone, "priest_of_dawn_m00 rig missing Sword Bone");

            var mount = new WeaponAttachMount(WeaponAttachSocket.RightHand, "LineageWeapons.dawnn_book_m00_wp");
            WeaponAttachApplicator.Apply(book, swordBone, mount);

            Assert.LessOrEqual(
                Vector3.Distance(swordBone.position, book.transform.position),
                MaxGripToSocketMeters,
                "weapon root (UE grip) should coincide with Sword Bone after mesh grip alignment");
        }
        finally
        {
            Object.DestroyImmediate(book);
            Object.DestroyImmediate(priest);
        }
    }

    [Test]
    public void Priest_of_dawn_NormalizeWeaponSuffix_falls_back_to_hand_for_equipped_sword_stance()
    {
        AnimTweenTable table = AnimTweenTable.Instance;
        Assume.That(table != null);
        table.Initialize();

        string normalized = NpcAnimationClipBinder.NormalizeWeaponSuffixForMesh(
            "priest_of_dawn_m00",
            PriestMeshAnim,
            "1hs",
            table);

        Assert.AreEqual("hand", normalized);
        Assert.IsTrue(table.HasLocomotionForWeapon(PriestMeshAnim, "hand"));
        Assert.IsFalse(table.HasLocomotionForWeapon(PriestMeshAnim, "1hs"));
    }

    [Test]
    public void Dawn_book_prefab_grip_offset_is_material_on_imported_mesh()
    {
        var bookPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(DawnBookPrefabPath);
        Assert.IsNotNull(bookPrefab);
        Assert.IsTrue(
            WeaponMeshGripResolve.TryGetGripLocalOffset(bookPrefab.transform, out Vector3 grip),
            "imported dawn book mesh should have a measurable grip offset from the prefab root");
        Assert.Greater(grip.magnitude, 0.01f, "grip offset should be centimeter-scale or larger when vertices are off-root");
    }
}