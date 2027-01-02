using System;
using System.Collections.Generic;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using VContainer;

/// <summary>
/// Lobby pawns are the shared character prefab. The lobby container must inject motion
/// services and must not require game-scope types such as <see cref="World"/>.
/// </summary>
public sealed class LobbyPawnScopeEditModeTests
{
    const string PawnPath = "Assets/Resources/Data/Animations/Human/FFighter/Pawn_FFighter.prefab";

    EditModeLobbyScopeHarness _harness;
    GameObject _slot;
    GameObject _pawn;

    [SetUp]
    public void SetUp()
    {
        _harness = EditModeLobbyScopeHarness.Create("lobby-scope");
    }

    [TearDown]
    public void TearDown()
    {
        try
        {
            if (_pawn != null)
            {
                Animator animator = _pawn.GetComponentInChildren<Animator>(true);
                if (animator != null)
                    L2ActorPointLights.UnregisterActorRoot(animator.transform);
                L2ActorPointLights.UnregisterActorRoot(_pawn.transform);
            }

            if (_slot != null)
                UnityEngine.Object.DestroyImmediate(_slot);
            if (_pawn != null)
                UnityEngine.Object.DestroyImmediate(_pawn);
        }
        finally
        {
            if (_harness != null)
            {
                _harness.Dispose();
                _harness = null;
            }
        }
    }

    [Test]
    public void PlacePawn_with_lobby_container_binds_motion_without_game_scope_types()
    {
        GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PawnPath);
        Assert.IsNotNull(prefab, PawnPath + " missing — the lobby pawn prefab was not loaded.");
        _pawn = _harness.Builder.BuildCharacterBaseInterlude(
            CharacterRaceAnimation.FFighter,
            new PlayerAppearance(),
            EntityType.Pawn);
        Assert.IsNotNull(_pawn, "BuildCharacterBaseInterlude returned null for lobby FFighter pawn.");
        Assert.IsFalse(_pawn.activeSelf, "Pawn_FFighter starts inactive so PlacePawn is the activation path.");

        UserGear gear = _pawn.GetComponent<UserGear>();
        Assert.IsNotNull(gear, "Pawn_FFighter has no UserGear.");
        // Lobby roster sets weapon suffix before PlacePawn (inactive pawns skip Initialize until the roster does).
        gear.Initialize(0, CharacterRaceAnimation.FFighter);
        Assert.AreEqual("hand", gear.WeaponAnim, "lobby wait pose needs the hand weapon suffix.");

        IScopedObjectResolver lobby = _harness.Lobby;
        IReadOnlyList<Type> required = HierarchyScopeInjection.RequiredTypes(lobby, _pawn);
        IReadOnlyList<Type> other = HierarchyScopeInjection.OtherScopeTypes(lobby, _pawn);

        AssertContains(required, typeof(IAnimationManager));
        AssertContains(required, typeof(ModelTable));
        AssertNotContains(required, typeof(World));
        AssertNotContains(required, typeof(IWorldSpawnContext));
        AssertContains(other, typeof(World));
        AssertDisjoint(required, other);

        for (int i = 0; i < required.Count; i++)
        {
            Type type = required[i];
            object resolved;
            Assert.IsTrue(
                lobby.TryResolve(type, out resolved),
                "lobby scope did not resolve " + type.Name);
            Assert.IsNotNull(resolved, type.Name);
        }

        object world;
        Assert.IsFalse(
            lobby.TryResolve(typeof(World), out world),
            "lobby scope registered World — game scope leaked into the lobby container.");

        _slot = new GameObject("lobby-slots");
        _harness.Creator.PlacePawn(_pawn, new Logongrp(), CharacterRaceAnimation.FFighter, "FFighter", _slot);

        SelectableCharacterEntity entity = _pawn.GetComponent<SelectableCharacterEntity>();
        Assert.IsNotNull(entity);
        Assert.AreSame(lobby.Resolve<IAnimationManager>(), entity.Animations);

        BaseAnimationController body = _pawn.GetComponent<BaseAnimationController>();
        Assert.IsNotNull(body);
        Assert.IsTrue(body.IsMotionGraphBound, "PlacePawn did not bind the shared motion graph.");
        Animator animator = body.GetAnimator();
        Assert.IsNotNull(animator, "lobby pawn has no Animator.");
        Assert.IsNotNull(animator.avatar, "lobby pawn Animator has no Avatar.");
        Assert.IsTrue(animator.avatar.isValid, "lobby pawn Avatar is invalid.");
    }

    static void AssertContains(IReadOnlyList<Type> types, Type type)
    {
        for (int i = 0; i < types.Count; i++)
        {
            if (types[i] == type)
                return;
        }

        Assert.Fail("expected " + type.Name);
    }

    static void AssertNotContains(IReadOnlyList<Type> types, Type type)
    {
        for (int i = 0; i < types.Count; i++)
        {
            if (types[i] == type)
                Assert.Fail(type.Name + " is required by lobby injection.");
        }
    }

    static void AssertDisjoint(IReadOnlyList<Type> left, IReadOnlyList<Type> right)
    {
        for (int i = 0; i < left.Count; i++)
        {
            for (int j = 0; j < right.Count; j++)
            {
                if (left[i] == right[j])
                    Assert.Fail(left[i].Name + " is both required and outside the lobby scope.");
            }
        }
    }
}