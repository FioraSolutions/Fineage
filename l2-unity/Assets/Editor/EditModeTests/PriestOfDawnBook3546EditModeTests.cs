using NUnit.Framework;
using UnityEditor;
using UnityEngine;

/// <summary>
/// Refs #3546 — Priest of Dawn (<c>weapon_5802</c> / <c>dawnn_book_m00_wp</c>) book must sit on
/// <c>Sword Bone</c> in the retail <c>Wait_Hand</c> pose. UE2 identity-at-socket: weapon root on the
/// bone; mesh grip/hull may extend from the root — assert hull near the socket, not a global bounds shift.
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

    const float MaxGripHullToSocketMeters = 0.04f;

    [Test]
    public void Dawn_book_on_priest_of_dawn_Sword_Bone_wait_hand_mesh_hull_near_socket_at_identity_attach()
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

            Assert.AreEqual(Vector3.zero, book.transform.localPosition, "UE2 grip = weapon root at socket");
            Assert.AreEqual(Quaternion.identity, book.transform.localRotation);

            Renderer renderer = book.GetComponentInChildren<Renderer>();
            Assert.IsNotNull(renderer, "dawn book must have a mesh renderer");
            Vector3 gripHull = renderer.bounds.ClosestPoint(swordBone.position);
            Assert.LessOrEqual(
                Vector3.Distance(swordBone.position, gripHull),
                MaxGripHullToSocketMeters,
                "book mesh hull nearest the hand socket should sit on Sword Bone (identity mount)");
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
        Assert.IsNotNull(table);
        table.Initialize();

        string waitStance = NpcAnimationClipBinder.ResolveWeaponSuffixForLocomotionSlot(
            "priest_of_dawn_m00",
            PriestMeshAnim,
            "1hs",
            table,
            "wait");

        Assert.AreEqual("hand", waitStance);
        Assert.IsTrue(table.HasIdleLocomotionForWeapon(PriestMeshAnim, "hand"));
        Assert.IsFalse(table.HasIdleLocomotionForWeapon(PriestMeshAnim, "1hs"));
    }

    [Test]
    public void TraderB_mdwarf_keeps_1hs_atk01_while_idle_wait_falls_back_to_hand()
    {
        const string meshAnim = "e_traderB_MDwarf_anim";
        AnimTweenTable table = AnimTweenTable.Instance;
        Assert.IsNotNull(table);
        table.Initialize();

        Assert.IsTrue(table.HasLocomotionForWeapon(meshAnim, "1hs"));
        Assert.IsFalse(table.HasIdleLocomotionForWeapon(meshAnim, "1hs"));
        Assert.IsTrue(table.HasIdleLocomotionForWeapon(meshAnim, "hand"));

        Assert.AreEqual(
            "hand",
            NpcAnimationClipBinder.ResolveWeaponSuffixForLocomotionSlot(null, meshAnim, "1hs", table, "wait"));
        Assert.AreEqual(
            "1hs",
            NpcAnimationClipBinder.ResolveWeaponSuffixForLocomotionSlot(null, meshAnim, "1hs", table, "atk01"));
    }

    [Test]
    public void Identity_weapon_attach_keeps_local_position_at_origin_for_sword_bow_and_staff()
    {
        string[] prefabPaths =
        {
            "Assets/Resources/Data/Animations/LineageWeapons/duskk_sword_m00_wp.prefab",
            "Assets/Resources/Data/Animations/LineageWeapons/long_bow_m00_wp.prefab",
            "Assets/Resources/Data/Animations/LineageWeapons/staff_of_mana_m00_wp.prefab",
        };

        var socket = new GameObject("WeaponAttachSocket_Test").transform;
        try
        {
            for (int i = 0; i < prefabPaths.Length; i++)
            {
                string path = prefabPaths[i];
                GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
                Assert.IsNotNull(prefab, path);

                GameObject instance = Object.Instantiate(prefab);
                try
                {
                    string modelKey = "LineageWeapons." + prefab.name;
                    var mount = new WeaponAttachMount(WeaponAttachSocket.RightHand, modelKey);
                    WeaponAttachApplicator.Apply(instance, socket, mount);

                    Assert.AreEqual(Vector3.zero, instance.transform.localPosition, path);
                    Assert.AreEqual(Quaternion.identity, instance.transform.localRotation);
                }
                finally
                {
                    Object.DestroyImmediate(instance);
                }
            }
        }
        finally
        {
            Object.DestroyImmediate(socket.gameObject);
        }
    }
}