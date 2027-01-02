using NUnit.Framework;
using UnityEngine;

/// <summary>
/// Refs #2928: overhead name anchor matches Interlude collision cylinder top + NameOffset,
/// not rig bones or nubs floating above retail head height.
/// </summary>
public sealed class NameplateVerticalPlacement2928EditModeTests
{
    const float HumanHalfHeightUu = 23f;
    const float LineHeightPx = 14f;

    GameObject _camGo;
    Camera _cam;

    [SetUp]
    public void SetUp()
    {
        _camGo = new GameObject("Nameplate2928Cam");
        _cam = _camGo.AddComponent<Camera>();
        _cam.pixelRect = new Rect(0f, 0f, 1280f, 720f);
        _cam.fieldOfView = 60f;
        _camGo.transform.position = new Vector3(0f, 1.2f, -4f);
        _camGo.transform.LookAt(new Vector3(0f, 1f, 0f));
    }

    [TearDown]
    public void TearDown()
    {
        L2OverheadAnchor.ClearAll();
        if (_camGo != null)
            Object.DestroyImmediate(_camGo);
    }

    [Test]
    public void Retail_player_half_height_anchors_at_feet_plus_two_ch_plus_name_offset()
    {
        float chMeters = HumanHalfHeightUu / L2WorldUnits.UuPerMeter;
        var root = new GameObject("player");
        try
        {
            var entity = root.AddComponent<UserEntity>();
            entity.Appearance = new PlayerAppearance { CollisionHeight = HumanHalfHeightUu };

            Vector3 world = L2OverheadAnchor.GetWorldPos(entity, root.transform);
            float expected = root.transform.position.y
                + L2NameplateAnchor.HeightFromFeet(HumanHalfHeightUu, L2OverheadAnchor.NameOffsetMeters);

            Assert.AreEqual(expected, world.y, 1e-4f);
            Assert.AreEqual(6f / L2WorldUnits.UuPerMeter, L2OverheadAnchor.NameOffsetMeters, 1e-5f);
        }
        finally
        {
            Object.DestroyImmediate(root);
        }
    }

    [Test]
    public void Npc_without_head_bone_uses_collision_capsule_top()
    {
        float chMeters = 0.5f;
        var root = new GameObject("npc");
        try
        {
            var entity = root.AddComponent<MonsterEntity>();
            entity.Appearance = new Appearance { CollisionHeight = chMeters };

            Vector3 world = L2OverheadAnchor.GetWorldPos(entity, root.transform);
            float expected = root.transform.position.y
                + L2NameplateAnchor.HeightFromFeet(chMeters, L2OverheadAnchor.NameOffsetMeters);
            Assert.AreEqual(expected, world.y, 1e-4f);
        }
        finally
        {
            Object.DestroyImmediate(root);
        }
    }

    [Test]
    public void Rig_head_above_capsule_top_falls_back_to_collision_anchor()
    {
        float chMeters = HumanHalfHeightUu / L2WorldUnits.UuPerMeter;
        var root = new GameObject("player-rig-high");
        try
        {
            var head = new GameObject("Bip01_head");
            head.transform.SetParent(root.transform, false);
            float top = L2NameplateAnchor.CapsuleTopLocalYFromFeet(chMeters);
            head.transform.localPosition = new Vector3(0f, top * 1.25f, 0f);

            var entity = root.AddComponent<UserEntity>();
            entity.Appearance = new PlayerAppearance { CollisionHeight = HumanHalfHeightUu };

            Vector3 world = L2OverheadAnchor.GetWorldPos(entity, root.transform);
            float capsuleAnchor = root.transform.position.y
                + L2NameplateAnchor.HeightFromFeet(HumanHalfHeightUu, L2OverheadAnchor.NameOffsetMeters);

            Assert.AreEqual(capsuleAnchor, world.y, 1e-4f);
            Assert.Greater(capsuleAnchor, head.transform.position.y + L2OverheadAnchor.NameOffsetMeters - 0.05f);
        }
        finally
        {
            Object.DestroyImmediate(root);
        }
    }

    [Test]
    public void Skull_height_bone_within_retail_band_still_anchors_on_bone()
    {
        float chMeters = HumanHalfHeightUu / L2WorldUnits.UuPerMeter;
        var root = new GameObject("player-skull");
        try
        {
            var head = new GameObject("Bip01_head");
            head.transform.SetParent(root.transform, false);
            float top = L2NameplateAnchor.CapsuleTopLocalYFromFeet(chMeters);
            head.transform.localPosition = new Vector3(0f, top + 0.01f, 0f);

            var entity = root.AddComponent<UserEntity>();
            entity.Appearance = new PlayerAppearance { CollisionHeight = HumanHalfHeightUu };

            Vector3 world = L2OverheadAnchor.GetWorldPos(entity, root.transform);
            float expected = head.transform.position.y + L2OverheadAnchor.NameOffsetMeters;
            Assert.AreEqual(expected, world.y, 1e-4f);
        }
        finally
        {
            Object.DestroyImmediate(root);
        }
    }

    [Test]
    public void Screen_name_row_sits_one_line_below_world_anchor_with_title_stacked_higher()
    {
        float chMeters = HumanHalfHeightUu / L2WorldUnits.UuPerMeter;
        var root = new GameObject("pawn-screen");
        try
        {
            var entity = root.AddComponent<UserEntity>();
            entity.Appearance = new PlayerAppearance { CollisionHeight = HumanHalfHeightUu };
            Vector3 world = L2OverheadAnchor.GetWorldPos(entity, root.transform);

            Vector3 screen = _cam.WorldToScreenPoint(world);
            Assert.Greater(screen.z, 0f);

            float yNameTop = L2NameplateScreenLayout.ComputeYNameTop(_cam.pixelHeight, screen.y, LineHeightPx);
            float yTitleTop = L2NameplateScreenLayout.ComputeYTitleTop(yNameTop, LineHeightPx, titleGapPx: 2f);

            Assert.Greater(yTitleTop + LineHeightPx, yNameTop);
            Assert.AreEqual(_cam.pixelHeight - screen.y - LineHeightPx, yNameTop, 0.01f);
        }
        finally
        {
            Object.DestroyImmediate(root);
        }
    }

    [Test]
    public void Crest_and_title_do_not_change_world_anchor_height()
    {
        float chMeters = 0.46f;
        var root = new GameObject("npc-crest");
        try
        {
            var entity = root.AddComponent<MonsterEntity>();
            entity.Appearance = new Appearance { CollisionHeight = chMeters };
            Vector3 baseWorld = L2OverheadAnchor.GetWorldPos(entity, root.transform);

            // Crest/title affect horizontal layout and extra screen rows only.
            L2NameplateCrestLayout.RowLayout crest = L2NameplateCrestLayout.Compute(
                anchorCenterPx: 640f, nameWidthPx: 80f, showAlly: true, showClan: true, pixelScale: 1f);
            Assert.Greater(crest.NameLeftPx, 0f);
            Assert.AreEqual(baseWorld.y, L2OverheadAnchor.GetWorldPos(entity, root.transform).y, 1e-4f);
        }
        finally
        {
            Object.DestroyImmediate(root);
        }
    }
}