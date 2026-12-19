using System.Collections.Generic;
using System.Reflection;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

/// <summary>
/// #2521 — local hero spawn must attach equipped weapon meshes to this pawn's rig (not lobby
/// <see cref="AnimationPacketServices.PlayerAnimation"/>) and refresh anim-notify renderer cache so footsteps play.
/// </summary>
public sealed class PlayerSpawnWeaponFootsteps2521EditModeTests
{
    const string PlayerPrefabPath =
        "Assets/Resources/Data/Animations/DarkElf/MDarkElf/Player_MDarkElf.prefab";

    readonly List<GameObject> _roots = new List<GameObject>();
    PlayerAnimationController _previousPlayerAnimation;

    [SetUp]
    public void SetUp()
    {
        _previousPlayerAnimation = AnimationPacketServices.PlayerAnimation;
    }

    [TearDown]
    public void TearDown()
    {
        AnimationPacketServices.Bind(playerAnimation: _previousPlayerAnimation);
        for (int i = 0; i < _roots.Count; i++)
        {
            if (_roots[i] != null)
                Object.DestroyImmediate(_roots[i]);
        }
        _roots.Clear();
    }

    [Test]
    public void PlayerGear_resolves_hand_bones_on_local_pawn_not_lobby_singleton()
    {
        GameObject lobbyDecoy = CreateLobbyDecoyWithHandBone();
        GameObject playerRoot = SpawnPlayerPawn();
        PlayerGear gear = playerRoot.GetComponent<PlayerGear>();
        gear.Initialize(2521001, CharacterRaceAnimation.MDarkElf);
        gear.InvalidateHandAttachBones();

        Transform localExpected = FindWeaponBoneOnPawn(playerRoot, "Weapon_R_Bone");
        Assert.IsNotNull(localExpected, "MDarkElf player prefab must expose Weapon_R_Bone on its animation rig.");

        MethodInfo resolveRight = typeof(PlayerGear).GetMethod(
            "GetRightHandBone",
            BindingFlags.Instance | BindingFlags.NonPublic);
        Assert.IsNotNull(resolveRight);
        var resolved = (Transform)resolveRight.Invoke(gear, null);

        Assert.AreEqual(
            localExpected,
            resolved,
            "PlayerGear must resolve Weapon_R_Bone on the spawned pawn, not AnimationPacketServices.PlayerAnimation from lobby.");
        Assert.AreNotEqual(
            lobbyDecoy.transform.Find("Weapon_R_Bone"),
            resolved,
            "Hand socket must not follow the stale lobby animation singleton.");
    }

    [Test]
    public void InvalidateHandAttachBones_clears_cached_socket_transforms()
    {
        GameObject playerRoot = SpawnPlayerPawn();
        PlayerGear gear = playerRoot.GetComponent<PlayerGear>();
        gear.Initialize(2521002, CharacterRaceAnimation.MDarkElf);

        FieldInfo right = typeof(Gear).GetField("_rightHandBone", BindingFlags.Instance | BindingFlags.NonPublic);
        FieldInfo left = typeof(Gear).GetField("_leftHandBone", BindingFlags.Instance | BindingFlags.NonPublic);
        FieldInfo shield = typeof(Gear).GetField("_shieldBone", BindingFlags.Instance | BindingFlags.NonPublic);
        Assert.IsNotNull(right);
        Assert.IsNotNull(left);
        Assert.IsNotNull(shield);

        var fake = new GameObject("stale_bone").transform;
        right.SetValue(gear, fake);
        left.SetValue(gear, fake);
        shield.SetValue(gear, fake);

        gear.InvalidateHandAttachBones();

        Assert.IsNull(right.GetValue(gear));
        Assert.IsNull(left.GetValue(gear));
        Assert.IsNull(shield.GetValue(gear));
    }

    [Test]
    public void AnimNotifyInvalidateRendererCache_picks_up_spawn_time_weapon_hierarchy()
    {
        GameObject root = new GameObject("notify_root");
        _roots.Add(root);
        root.AddComponent<Animator>();
        var notify = root.AddComponent<AnimNotifyPlayback>();

        Assert.AreEqual(0, CountRenderers(notify));

        var weapon = GameObject.CreatePrimitive(PrimitiveType.Cube);
        weapon.transform.SetParent(root.transform, false);
        _roots.Add(weapon);

        notify.InvalidateRendererCacheForGearChange();
        Assert.Greater(CountRenderers(notify), 0, "Renderer cache must include spawn-time weapon meshes for footstep notifies.");
    }

    static int CountRenderers(AnimNotifyPlayback notify)
    {
        FieldInfo field = typeof(AnimNotifyPlayback).GetField(
            "_renderers",
            BindingFlags.Instance | BindingFlags.NonPublic);
        var renderers = (Renderer[])field.GetValue(notify);
        return renderers != null ? renderers.Length : 0;
    }

    GameObject SpawnPlayerPawn()
    {
        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PlayerPrefabPath);
        Assert.IsNotNull(prefab, "missing player prefab: " + PlayerPrefabPath);
        GameObject instance = Object.Instantiate(prefab);
        instance.SetActive(true);
        _roots.Add(instance);
        return instance;
    }

    GameObject CreateLobbyDecoyWithHandBone()
    {
        var decoy = new GameObject("lobby_PlayerAnimation_decoy");
        var hand = new GameObject("Weapon_R_Bone");
        hand.transform.SetParent(decoy.transform, false);
        decoy.AddComponent<PlayerAnimationController>();
        AnimationPacketServices.Bind(playerAnimation: decoy.GetComponent<PlayerAnimationController>());
        _roots.Add(decoy);
        return decoy;
    }

    static Transform FindWeaponBoneOnPawn(GameObject pawn, string boneName)
    {
        PlayerAnimationController pac = pawn.GetComponentInChildren<PlayerAnimationController>(true);
        if (pac == null)
            return null;
        return pac.transform.FindRecursive(boneName);
    }
}