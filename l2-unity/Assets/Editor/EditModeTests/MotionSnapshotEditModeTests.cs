using System;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;

public sealed class MotionSnapshotEditModeTests
{
    const int TestObjectId = 424242;

    string _controllerPath;

    [TearDown]
    public void TearDown()
    {
        if (!string.IsNullOrEmpty(_controllerPath))
            AssetDatabase.DeleteAsset(_controllerPath);
    }

    [Test]
    public void TryCapture_requires_sampleable_animator()
    {
        var go = new GameObject("snap-cap");
        try
        {
            var animator = go.AddComponent<Animator>();
            var body = go.AddComponent<BaseAnimationController>();
            body.SetObjectId(TestObjectId);
            Assert.IsFalse(MotionSnapshot.TryCapture(animator, body, out _));
        }
        finally
        {
            UnityEngine.Object.DestroyImmediate(go);
        }
    }

    [Test]
    public void Bind_uses_MotionSnapshot_and_syncs_graph_layer0()
    {
        var go = new GameObject("snap-bind");
        try
        {
            go.SetActive(false);
            Transform bone = new GameObject("Bone").transform;
            bone.SetParent(go.transform, false);
            var animator = go.AddComponent<Animator>();
            animator.avatar = AvatarBuilder.BuildGenericAvatar(go, "");
            AssignController(animator);
            MotionGraphAvatar.Ensure(animator);
            var body = go.AddComponent<BaseAnimationController>();
            body.SetObjectId(TestObjectId);
            go.SetActive(true);
            animator.Play("wait", 0, 0.4f);
            animator.Update(0f);

            body.Initialize();
            body.OnSpawnActivated();
            Assert.IsTrue(body.IsMotionGraphBound);

            var graph = body.EditModeCastPlayable.EditModeControllerPlayable;
            var animCur = animator.GetCurrentAnimatorStateInfo(0);
            var graphCur = graph.GetCurrentAnimatorStateInfo(0);
            Assert.AreEqual(animCur.fullPathHash, graphCur.fullPathHash);
            Assert.That(graphCur.normalizedTime, Is.EqualTo(animCur.normalizedTime).Within(0.05f));
        }
        finally
        {
            UnityEngine.Object.DestroyImmediate(go);
        }
    }

    [Test]
    public void AnimatorUtils_GetObjectId_prefers_BaseAnimationController_ObjectId()
    {
        var go = new GameObject("obj-id");
        try
        {
            var animator = go.AddComponent<Animator>();
            AssignController(animator);
            var body = go.AddComponent<BaseAnimationController>();
            body.SetObjectId(TestObjectId);
            animator.SetInteger(AnimatorUtils.OBJECT_ID, 1);
            Assert.AreEqual(TestObjectId, AnimatorUtils.GetObjectId(animator));
        }
        finally
        {
            UnityEngine.Object.DestroyImmediate(go);
        }
    }

    void AssignController(Animator animator)
    {
        _controllerPath = "Assets/Editor/EditModeTests/__tmp_snapshot_" + Guid.NewGuid().ToString("N") + ".controller";
        var controller = AnimatorController.CreateAnimatorControllerAtPath(_controllerPath);
        controller.AddParameter(AnimatorUtils.OBJECT_ID, AnimatorControllerParameterType.Int);
        AnimationClip wait = new AnimationClip { name = "wait", frameRate = 30f };
        wait.SetCurve("Bone", typeof(Transform), "localPosition.x", AnimationCurve.Linear(0f, 0f, 1f, 0.5f));
        controller.AddMotion(wait);
        animator.runtimeAnimatorController = controller;
        animator.Rebind();
    }
}