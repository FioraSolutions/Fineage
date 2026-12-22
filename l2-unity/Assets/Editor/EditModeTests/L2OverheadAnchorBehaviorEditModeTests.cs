using NUnit.Framework;
using UnityEngine;

/// <summary>
/// #2520 behavior: head-bone resolve + capsule-top fallback for shared overhead anchor.
/// </summary>
public sealed class L2OverheadAnchorBehaviorEditModeTests
{
    [TearDown]
    public void TearDown()
    {
        L2OverheadAnchor.ClearAll();
    }

    [Test]
    public void Head_resolve_prefers_canonical_Bip01_over_nub()
    {
        var root = new GameObject("pawn");
        try
        {
            var nub = new GameObject("head_nub");
            nub.transform.SetParent(root.transform, false);
            nub.transform.localPosition = new Vector3(0f, 2f, 0f);

            var bip = new GameObject("Bip01 head");
            bip.transform.SetParent(root.transform, false);
            bip.transform.localPosition = new Vector3(0f, 1.2f, 0f);

            Assert.IsTrue(L2PawnHeadBoneResolve.TryResolve(root.transform, out Transform head));
            Assert.AreSame(bip.transform, head);
        }
        finally
        {
            Object.DestroyImmediate(root);
        }
    }

    [Test]
    public void Chest_height_misplaced_head_uses_capsule_top_world_anchor()
    {
        var root = new GameObject("npc");
        try
        {
            const float ch = 0.46f;
            var fakeHead = new GameObject("Bip01_head");
            fakeHead.transform.SetParent(root.transform, false);
            float top = L2NameplateAnchor.CapsuleTopLocalYFromFeet(ch);
            fakeHead.transform.localPosition = new Vector3(0f, top * 0.5f, 0f);

            var entity = root.AddComponent<MonsterEntity>();
            entity.Appearance = new Appearance { CollisionHeight = ch };

            Vector3 world = L2OverheadAnchor.GetWorldPos(entity, root.transform);
            float expected = root.transform.position.y
                + L2NameplateAnchor.HeightFromFeet(ch, L2OverheadAnchor.NameOffsetMeters);

            Assert.AreEqual(expected, world.y, 1e-4f);
            Assert.Greater(world.y, fakeHead.transform.position.y);
        }
        finally
        {
            Object.DestroyImmediate(root);
        }
    }

    [Test]
    public void Skull_height_head_uses_bone_world_anchor()
    {
        var root = new GameObject("npc");
        try
        {
            const float ch = 0.46f;
            var head = new GameObject("Bip01_head");
            head.transform.SetParent(root.transform, false);
            float top = L2NameplateAnchor.CapsuleTopLocalYFromFeet(ch);
            head.transform.localPosition = new Vector3(0f, top + 0.02f, 0f);

            var entity = root.AddComponent<MonsterEntity>();
            entity.Appearance = new Appearance { CollisionHeight = ch };

            Vector3 world = L2OverheadAnchor.GetWorldPos(entity, root.transform);
            float expected = head.transform.position.y + L2OverheadAnchor.NameOffsetMeters;
            Assert.AreEqual(expected, world.y, 1e-4f);
        }
        finally
        {
            Object.DestroyImmediate(root);
        }
    }
}