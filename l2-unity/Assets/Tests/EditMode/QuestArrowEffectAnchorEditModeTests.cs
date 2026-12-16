using System;
using System.Reflection;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

/// <summary>
/// #2336: production <see cref="QuestArrowEffect.WorldDrawAnchor"/> on a real male-orc fighter rig and CharInfo CollisionHeight.
/// </summary>
public sealed class QuestArrowEffectAnchorEditModeTests
{
    const string OrcPawnPrefabPath = "Assets/Resources/Data/Animations/Orc/MOrc/Pawn_MOrc.prefab";
    const string GameAssembly = "Assembly-CSharp";

    [Test]
    public void Male_orc_fighter_charinfo_height_quest_arrow_ring_above_neck_not_default()
    {
        float collisionUu = PlayerCharInfoCollisionHeightCatalog.CollisionHeightUu((int)ClassId.ORC_FIGHTER);
        using var scope = SpawnOrcFighterPlayer(collisionUu, out object player, out Transform neck, out Transform head);

        Vector3 anchor = InvokeWorldDrawAnchor(player);
        float defaultAnchorY = scope.Root.transform.position.y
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
        using var scope = SpawnOrcFighterPlayer(collisionUu: 0f, out object player, out _, out _);
        SetCollisionHeight(player, 0f);

        InvalidOperationException ex = Assert.Throws<InvalidOperationException>(() => InvokeWorldDrawAnchor(player));
        StringAssert.Contains("CollisionHeight", ex.Message);
    }

    static Vector3 InvokeWorldDrawAnchor(object player)
    {
        Type effectType = Type.GetType("QuestArrowEffect, " + GameAssembly);
        Assert.IsNotNull(effectType, "QuestArrowEffect type in " + GameAssembly);

        MethodInfo draw = effectType.GetMethod("WorldDrawAnchor", BindingFlags.Public | BindingFlags.Static);
        Assert.IsNotNull(draw, "QuestArrowEffect.WorldDrawAnchor");

        try
        {
            return (Vector3)draw.Invoke(null, new[] { player });
        }
        catch (TargetInvocationException tie) when (tie.InnerException != null)
        {
            throw tie.InnerException;
        }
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

    static PawnScope SpawnOrcFighterPlayer(float collisionUu, out object player, out Transform neck, out Transform head)
    {
        GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(OrcPawnPrefabPath);
        Assert.IsNotNull(prefab, OrcPawnPrefabPath);

        GameObject root = UnityEngine.Object.Instantiate(prefab);
        root.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
        root.name = "QuestArrowTest_MOrcFighter";

        Type playerType = Type.GetType("PlayerEntity, " + GameAssembly);
        Assert.IsNotNull(playerType, "PlayerEntity in " + GameAssembly);

        Component existing = root.GetComponent(playerType);
        player = existing != null ? existing : root.AddComponent(playerType);

        SetCollisionHeight(player, collisionUu);
        EnsureIdentity(player);

        neck = RequireBone(root.transform, "Bip01_Neck");
        head = RequireBone(root.transform, "Bip01_head");

        return new PawnScope(root);
    }

    static void SetCollisionHeight(object player, float collisionUu)
    {
        PropertyInfo appearance = player.GetType().GetProperty("Appearance");
        Assert.IsNotNull(appearance, "PlayerEntity.Appearance");
        appearance.SetValue(player, new Appearance { CollisionHeight = collisionUu });
    }

    static void EnsureIdentity(object player)
    {
        PropertyInfo identity = player.GetType().GetProperty("Identity");
        Assert.IsNotNull(identity, "PlayerEntity.Identity");
        if (identity.GetValue(player) != null)
            return;

        Type idType = Type.GetType("EntityIdentity, Fineage.Networking");
        Assert.IsNotNull(idType, "EntityIdentity in Fineage.Networking");
        identity.SetValue(player, Activator.CreateInstance(idType));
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