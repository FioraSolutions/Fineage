using System.Collections.Generic;
using System.IO;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

/// <summary>
/// #2151: known remote user refresh must use UpdateInfo merge, not spawn-time animation bootstrap.
/// </summary>
public sealed class RepeatedCharInfoRemoteRefresh2151EditModeTests
{
    AnimationManager _animations;
    IAnimationManager _previousAnimations;
    readonly List<GameObject> _roots = new List<GameObject>();
    readonly List<EntityHandle> _handles = new List<EntityHandle>();

    [SetUp]
    public void SetUp()
    {
        _animations = new AnimationManager();
        _previousAnimations = ControllerPacketServices.Animations;
        ControllerPacketServices.Bind(animations: _animations);
    }

    [TearDown]
    public void TearDown()
    {
        for (int i = 0; i < _handles.Count; i++)
            _animations.UnregisterController(_handles[i]);
        _handles.Clear();
        ControllerPacketServices.Bind(animations: _previousAnimations);
        _previousAnimations = null;
        _animations = null;
        for (int i = 0; i < _roots.Count; i++)
        {
            if (_roots[i] != null)
                Object.DestroyImmediate(_roots[i]);
        }
        _roots.Clear();
    }

    static string LocomotionClipName(BaseAnimationController controller)
    {
        Animator animator = controller.GetAnimator();
        AnimatorClipInfo[] clips = animator.GetCurrentAnimatorClipInfo(0);
        return clips[0].clip.name;
    }

    [Test]
    public void RefreshVisuals_after_CharInfo_update_keeps_active_locomotion_clip()
    {
        const int objectId = 2151001;
        AnimatorOverrideController overrideController = AssetDatabase.LoadAssetAtPath<AnimatorOverrideController>(
            "Assets/Resources/Data/Animations/Animator/Player/MFighter.overrideController");
        Assert.IsNotNull(overrideController);

        var root = new GameObject("User_2151_atk");
        _roots.Add(root);
        root.SetActive(true);
        var user = root.AddComponent<UserEntity>();
        user.Identity = new EntityIdentity { Id = objectId, EntityType = EntityType.User };
        user.RaceId = CharacterRaceAnimation.MFighter;
        user.Appearance = new PlayerAppearance();
        var gear = root.AddComponent<UserGear>();
        gear.Initialize(objectId, CharacterRaceAnimation.MFighter);
        var animator = root.AddComponent<Animator>();
        animator.runtimeAnimatorController = overrideController;
        var controller = root.AddComponent<NetworkAnimationController>();
        _handles.Add(_animations.RegisterController(objectId, controller, user));

        EntitySpawnShared.InitializePlayerAnimation(controller, user);
        _animations.PlayAnimation(objectId, AnimationNames.RUN.ToString(), true);
        controller.GetAnimator().Update(0.05f);
        string activeClip = LocomotionClipName(controller);

        user.RefreshVisuals();
        controller.GetAnimator().Update(0.05f);
        string afterRefresh = LocomotionClipName(controller);

        Assert.AreEqual(activeClip, afterRefresh, "CharInfo gear refresh must not restart locomotion");
        StringAssert.Contains("run", activeClip.ToLowerInvariant());
    }
    [Test]
    public void UserSpawner_UpdateInfo_merges_remote_status_before_apply()
    {
        string path = Path.Combine(Application.dataPath, "Scripts/Game/Spawn/UserSpawner.Spawn.Core.cs");
        string source = File.ReadAllText(path);
        StringAssert.Contains("CharInfoRemoteRefreshApply.MergeForExistingRemote", source);
    }

    [Test]
    public void UserSpawner_UpdateInfo_does_not_reinitialize_spawn_animation()
    {
        string path = Path.Combine(Application.dataPath, "Scripts/Game/Spawn/UserSpawner.Spawn.Core.cs");
        string source = File.ReadAllText(path);
        StringAssert.DoesNotContain("InitializePlayerAnimation", source);
    }

    [Test]
    public void RefreshVisuals_after_UpdateInfo_still_syncs_locomotion_from_playing_clip()
    {
        string path = Path.Combine(Application.dataPath, "Scripts/Game/Entity/UserEntity.Lifecycle.Core.cs");
        string source = File.ReadAllText(path);
        StringAssert.Contains("PlayerLocomotionPoseSync.SyncFromPlayingClip(this)", source);
    }
}