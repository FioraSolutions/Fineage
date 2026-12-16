using System;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

/// <summary>
/// #2336: production <see cref="QuestArrowEffect.WorldDrawAnchor"/> on a real male-orc fighter rig and CharInfo CollisionHeight.
/// </summary>
public sealed class QuestArrowEffectAnchorEditModeTests
{
    const string OrcPawnPrefabPath = "Assets/Resources/Data/Animations/Orc/MOrc/Pawn_MOrc.prefab";

    [TearDown]
    public void TearDown() => PlayerCharInfoCollisionHeightCatalog.ResetForTests();

    [Test]
    public void Male_orc_fighter_charinfo_height_quest_arrow_ring_above_neck_not_default()
    {
        float collisionUu = PlayerCharInfoCollisionHeightCatalog.CollisionHeightUu((int)ClassId.ORC_FIGHTER);
        using var scope = SpawnOrcFighterPlayer(collisionUu, out PlayerEntity player, out Transform neck, out Transform head);

        Vector3 anchor = QuestArrowEffect.WorldDrawAnchor(player);
        float defaultAnchorY = player.transform.position.y
            + (1f + QuestArrowAnchor.AboveUeLocationFraction)
            * L2NameplateAnchor.DefaultCollisionHeightMeters;

        Assert.Greater(anchor.y, neck.position.y + 0.02f,
            "DrawQuestArrow ring must sit above the neck bone, not on it.");
        Assert.GreaterOrEqual(anchor.y, head.position.y - 0.08f,
            "Ring should be at or above the head axis for the MOrc rig.");
        Assert.Greater(anchor.y, defaultAnchorY + 0.15f,
            "CharInfo CollisionHeight must be used instead of DefaultCollisionHeightMeters for the arrow.");
    }

    [Test]
    public void Male_orc_fighter_missing_collision_height_throws_on_quest_arrow_prod_path()
    {
        using var scope = SpawnOrcFighterPlayer(collisionUu: 0f, out PlayerEntity player, out _, out _);
        player.Appearance.CollisionHeight = 0f;

        InvalidOperationException ex = Assert.Throws<InvalidOperationException>(() => QuestArrowEffect.WorldDrawAnchor(player));
        StringAssert.Contains("CollisionHeight", ex.Message);
    }

    sealed class PawnScope : IDisposable
    {
        public readonly GameObject Root;

        public PawnScope(GameObject root) => Root = root;

        public void Dispose()
        {
            if (Root != null)
                UnityEngine.Object.DestroyImmediate(Root);
        }
    }

    static PawnScope SpawnOrcFighterPlayer(float collisionUu, out PlayerEntity player, out Transform neck, out Transform head)
    {
        GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(OrcPawnPrefabPath);
        Assert.IsNotNull(prefab, OrcPawnPrefabPath);

        GameObject root = UnityEngine.Object.Instantiate(prefab);
        root.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
        root.name = "QuestArrowTest_MOrcFighter";

        player = root.GetComponent<PlayerEntity>();
        if (player == null)
            player = root.AddComponent<PlayerEntity>();

        player.Appearance = new Appearance { CollisionHeight = collisionUu };
        if (player.Identity == null)
            player.Identity = new EntityIdentity();

        neck = RequireBone(root.transform, "Bip01_Neck");
        head = RequireBone(root.transform, "Bip01_head");

        return new PawnScope(root);
    }

    static Transform RequireBone(Transform root, string nameEndsWith)
    {
        Transform[] all = root.GetComponentsInChildren<Transform>(true);
        for (int i = 0; i < all.Length; i++)
        {
            Transform t = all[i];
            if (t.name.Equals(nameEndsWith, StringComparison.OrdinalIgnoreCase)
                || t.name.EndsWith(nameEndsWith, StringComparison.OrdinalIgnoreCase))
            {
                return t;
            }
        }

        Assert.Fail("Bone '" + nameEndsWith + "' not found under " + OrcPawnPrefabPath);
        return null;
    }
}