using NUnit.Framework;
using UnityEngine;

/// <summary>
/// #2395: local/remote player spawn must bind Appearance.CollisionHeight from packet or class template.
/// </summary>
public sealed class PlayerPawnCollisionSpawnEditModeTests
{
    [Test]
    public void Class_template_fills_orc_fighter_collision_for_quest_arrow()
    {
        var appearance = new PlayerAppearance();
        PlayerPawnCollisionApply.Ensure(appearance, (int)ClassId.ORC_FIGHTER, sex: 0);

        Assert.Greater(appearance.CollisionHeight, 0f);
        Assert.Greater(appearance.CollisionRadius, 0f);
        Assert.DoesNotThrow(() => QuestArrowAnchor.WorldPositionFromFeet(Vector3.zero, appearance.CollisionHeight));
    }

    [Test]
    public void UserInfo_packet_collision_height_overrides_class_template()
    {
        PlayerClassCollisionTable.Require((int)ClassId.ORC_FIGHTER, sex: 0, out float templateHeight, out _);
        const float packetHeight = 29.5f;
        Assert.AreNotEqual(packetHeight, templateHeight);

        var target = new PlayerAppearance();
        var packet = new PlayerAppearance { CollisionHeight = packetHeight, CollisionRadius = 12f };
        PlayerPawnCollisionApply.MergePacketThenEnsure(target, packet, (int)ClassId.ORC_FIGHTER, sex: 0);

        Assert.AreEqual(packetHeight, target.CollisionHeight, 0.001f);
        Assert.DoesNotThrow(() => QuestArrowAnchor.WorldPositionFromFeet(Vector3.zero, target.CollisionHeight));
    }

    [Test]
    public void BindCharacterController_sets_retail_capsule_from_class_template()
    {
        var appearance = new PlayerAppearance();
        PlayerPawnCollisionApply.Ensure(appearance, (int)ClassId.ORC_FIGHTER, sex: 0);
        var go = new GameObject("pawn");
        var cc = go.AddComponent<CharacterController>();
        try
        {
            PlayerPawnCollisionApply.BindCharacterController(go, appearance);
            float expectedH = L2NameplateAnchor.CollisionHeightToUnityMeters(appearance.CollisionHeight);
            Assert.AreEqual(expectedH, cc.height, 1e-4f);
            float expectedSkin = Mathf.Clamp(cc.radius * 0.1f, 0.01f, 0.02f);
            Assert.AreEqual(expectedSkin, cc.skinWidth, 1e-5f);
            Assert.AreEqual(new Vector3(0f, expectedH * 0.5f + expectedSkin, 0f), cc.center);
            Assert.AreEqual(0f, cc.center.y - cc.height * 0.5f - cc.skinWidth, 1e-5f, "contact bottom of the controller is at the feet root");
        }
        finally
        {
            Object.DestroyImmediate(go);
        }
    }

    [Test]
    public void Net_zone_self_spawn_appearance_shape_gets_collision_before_world_spawn()
    {
        var appearance = new PlayerAppearance
        {
            Race = (int)CharacterRace.Orc,
            Sex = 0,
            BaseClass = (int)BaseClass.Fighter
        };
        const int orcFighterClassId = (int)ClassId.ORC_FIGHTER;
        PlayerPawnCollisionApply.Ensure(appearance, orcFighterClassId, appearance.Sex);

        Assert.Greater(appearance.CollisionHeight, 0f);
    }
}