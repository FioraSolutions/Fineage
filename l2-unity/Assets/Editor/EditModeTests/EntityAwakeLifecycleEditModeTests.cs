using System;
using System.Collections.Generic;
using System.Reflection;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

/// <summary>
/// #2220: every <see cref="Entity"/> pawn must run base <c>Awake</c> initialization so
/// <see cref="Entity.Animator"/> is resolved on wake, not lazily on the first
/// <see cref="Entity.HasAnimator"/> call. <see cref="PlayerEntity"/> overrides
/// <c>Awake</c> with <c>base.Awake()</c>; hiding with <c>new</c> left the hero's Animator null.
/// </summary>
public sealed class EntityAwakeLifecycleEditModeTests
{
    readonly List<GameObject> _roots = new List<GameObject>();

    [TearDown]
    public void TearDown()
    {
        ClearPlayerEntitySingleton();
        for (int i = 0; i < _roots.Count; i++)
        {
            if (_roots[i] != null)
                UnityEngine.Object.DestroyImmediate(_roots[i]);
        }

        _roots.Clear();
    }

    static void ClearPlayerEntitySingleton()
    {
        FieldInfo instanceField = typeof(PlayerEntity).GetField("_instance",
            BindingFlags.Static | BindingFlags.NonPublic);
        instanceField?.SetValue(null, null);
    }

    static void InjectLocalPlayerSlot(PlayerEntity player)
    {
        FieldInfo slotField = typeof(PlayerEntity).GetField("_localPlayerSlot",
            BindingFlags.Instance | BindingFlags.NonPublic);
        slotField?.SetValue(player, new LocalPlayerSlot());
    }

    static void InvokeDeclaredAwake(Entity entity)
    {
        Type type = entity.GetType();
        while (type != null && type != typeof(object))
        {
            MethodInfo declared = type.GetMethod("Awake",
                BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly);
            if (declared != null)
            {
                declared.Invoke(entity, null);
                return;
            }

            type = type.BaseType;
        }

        Assert.Fail("no Awake() found on " + entity.GetType().Name);
    }

    GameObject NewRoot(string name)
    {
        var root = new GameObject(name);
        _roots.Add(root);
        return root;
    }

    static Animator AddAnimatorChild(GameObject root, bool active)
    {
        var child = new GameObject("anim_child");
        child.transform.SetParent(root.transform, false);
        child.SetActive(active);
        return child.AddComponent<Animator>();
    }

    [Test]
    public void PlayerEntity_Awake_resolves_Animator_on_child_before_HasAnimator()
    {
        ClearPlayerEntitySingleton();
        GameObject root = NewRoot("hero_awake");
        Animator expected = AddAnimatorChild(root, active: false);

        var player = root.AddComponent<PlayerEntity>();
        InjectLocalPlayerSlot(player);
        InvokeDeclaredAwake(player);

        Assert.AreSame(expected, player.Animator,
            "PlayerEntity must run Entity.Awake (via base.Awake) and cache the child Animator on wake.");
        Assert.IsFalse(player.HasAnimator(),
            "HasAnimator is false until a runtimeAnimatorController exists; Animator reference must still be cached.");
    }

    [Test]
    public void UserEntity_Awake_resolves_Animator_on_root()
    {
        GameObject root = NewRoot("user_awake");
        Animator expected = root.AddComponent<Animator>();
        var user = root.AddComponent<UserEntity>();
        InvokeDeclaredAwake(user);

        Assert.AreSame(expected, user.Animator);
    }

    [Test]
    public void NpcEntity_Awake_resolves_Animator_on_child()
    {
        GameObject root = NewRoot("npc_awake");
        Animator expected = AddAnimatorChild(root, active: true);
        var npc = root.AddComponent<NpcEntity>();
        InvokeDeclaredAwake(npc);

        Assert.AreSame(expected, npc.Animator);
    }

    [Test]
    public void MonsterEntity_Awake_resolves_Animator_on_child()
    {
        GameObject root = NewRoot("monster_awake");
        Animator expected = AddAnimatorChild(root, active: true);
        var monster = root.AddComponent<MonsterEntity>();
        InvokeDeclaredAwake(monster);

        Assert.AreSame(expected, monster.Animator);
    }

    [Test]
    public void ItemEntity_Awake_resolves_Animator_on_child()
    {
        GameObject root = NewRoot("item_awake");
        Animator expected = AddAnimatorChild(root, active: true);
        var item = root.AddComponent<ItemEntity>();
        InvokeDeclaredAwake(item);

        Assert.AreSame(expected, item.Animator);
    }

    [Test]
    public void Entity_subclasses_do_not_hide_Awake_without_override()
    {
        MethodInfo entityAwake = typeof(Entity).GetMethod("Awake",
            BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
        Assert.IsNotNull(entityAwake, "Entity.Awake missing");
        Assert.IsTrue(entityAwake.IsVirtual, "Entity.Awake must stay virtual so subclasses can call base.Awake().");

        var violations = new List<string>();
        foreach (Type type in TypeCache.GetTypesDerivedFrom<Entity>())
        {
            if (type.IsAbstract)
                continue;

            MethodInfo declared = type.GetMethod("Awake",
                BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly);
            if (declared == null)
                continue;

            if (!declared.IsVirtual || declared == entityAwake)
            {
                violations.Add(type.FullName + " declares Awake without override — Entity.Awake (Animator init) is skipped.");
            }
        }

        if (violations.Count > 0)
            Assert.Fail(string.Join(Environment.NewLine, violations));
    }

}