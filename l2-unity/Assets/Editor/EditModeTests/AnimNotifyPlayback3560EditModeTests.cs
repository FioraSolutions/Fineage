using System.Collections.Generic;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

/// <summary>
/// #3560: AnimNotifyPlayback must not poll layer-0 clip info on Animators with no runtimeAnimatorController.
/// </summary>
public sealed class AnimNotifyPlayback3560EditModeTests
{
    [Test]
    public void LateUpdate_with_null_runtime_controller_does_not_log_animator_controller_warning()
    {
        var root = new GameObject("anim-notify-3560");
        try
        {
            var animator = root.AddComponent<Animator>();
            Assert.IsNull(animator.runtimeAnimatorController);
            var notify = root.AddComponent<AnimNotifyPlayback>();

            MethodInfo late = typeof(AnimNotifyPlayback).GetMethod(
                "LateUpdate",
                BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.IsNotNull(late, "AnimNotifyPlayback.LateUpdate");

            for (int frame = 0; frame < 8; frame++)
                late.Invoke(notify, null);

            LogAssert.NoUnexpectedReceived();
        }
        finally
        {
            Object.DestroyImmediate(root);
        }
    }

    [Test]
    public void Dominant_clip_resolve_with_null_runtime_controller_does_not_log_animator_controller_warning()
    {
        var root = new GameObject("anim-scratch-3560");
        try
        {
            var animator = root.AddComponent<Animator>();
            Assert.IsNull(animator.runtimeAnimatorController);
            var buffer = new List<AnimatorClipInfo>(4);

            for (int frame = 0; frame < 8; frame++)
            {
                Assert.IsFalse(AnimatorLayerClipInfoScratch.TryResolveDominantClipForLayer0(
                    animator, buffer, out _, out _));
            }

            LogAssert.NoUnexpectedReceived();
        }
        finally
        {
            Object.DestroyImmediate(root);
        }
    }
}