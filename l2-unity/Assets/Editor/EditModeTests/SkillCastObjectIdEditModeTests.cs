using NUnit.Framework;
using UnityEditor;
using UnityEngine;

/// <summary>
/// #2522: skill override / SpAtk playback reads objectId from the animator; spawn Rebind must not leave it at zero.
/// </summary>
public sealed class SkillCastObjectIdEditModeTests
{
    GameObject _root;

    [TearDown]
    public void TearDown()
    {
        if (_root != null)
            Object.DestroyImmediate(_root);
        _root = null;
    }

    [Test]
    public void CastClip_TryPlay_refuses_zero_objectId_with_error()
    {
        AnimatorOverrideController overrideController =
            AssetDatabase.LoadAssetAtPath<AnimatorOverrideController>(
                "Assets/Resources/Data/Animations/Animator/Player/MFighter.overrideController");
        Assert.IsNotNull(overrideController, "MFighter override required for cast graph bind");

        _root = new GameObject("CastClip_objectId_test");
        _root.SetActive(true);

        var animator = _root.AddComponent<Animator>();
        animator.runtimeAnimatorController = overrideController;
        animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;

        var body = _root.AddComponent<BaseAnimationController>();
        body.Initialize();

        Assert.IsFalse(
            body.TryPlayCastPhase("MFighter_m000_b.ao_CastMid_MFighter", "CastMid"),
            "cast phase must not play when objectId is unset");

        UnityEngine.TestTools.LogAssert.Expect(
            LogType.Error,
            new System.Text.RegularExpressions.Regex("objectId=0 before override phase"));
    }

}