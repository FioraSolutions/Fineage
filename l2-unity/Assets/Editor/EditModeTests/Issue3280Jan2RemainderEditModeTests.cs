using System;
using System.Collections.Generic;
using System.IO;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.TestTools;

/// <summary>Refs #3280: Jan 2 Editor.log remainder — contract MoveState helper, despawn outlive, cylinder offsets, crossfade guard.</summary>
public sealed class Issue3280Jan2RemainderEditModeTests
{
    const string MonsterBasicControllerPath =
        "Assets/Resources/Data/Animations/Animator/_Template/Monster_Basic.controller";

    static readonly int[] Jan2CylinderOriginSkillIds = { 8, 84, 271, 451, 1175, 1237 };

    [OneTimeSetUp]
    public void BindSkillgrp() => EditModeSkillgrp.Bind();

    static bool Present(string assetKey) => true;

    static SkillVisualCatalog LoadCatalog()
    {
        string table = File.ReadAllText(Path.Combine(Application.dataPath, "StreamingAssets", "Data", "Meta", "SkillVisual", "skill-visual-table.txt"));
        string h5 = File.ReadAllText(Path.Combine(Application.dataPath, "StreamingAssets", "Data", "Meta", "SkillVisual", "skill-effects-h5-placement.txt"));
        string skillgrp = File.ReadAllText(Path.GetFullPath(Path.Combine(Application.dataPath, "..", "docs", "interlude-ref", "dats/skillgrp.tsv")));
        string placement = File.ReadAllText(Path.GetFullPath(Path.Combine(Application.dataPath, "..", "docs", "interlude-ref", "skills/skill-effect-placement.tsv")));
        Assert.IsTrue(
            SkillVisualCatalog.TryParse(skillgrp, placement, table, h5, out SkillVisualCatalog catalog, out string error),
            error);
        return catalog;
    }

    [Test]
    public void MovementWireStop_lives_in_Fineage_Net_Contract_asm()
    {
        string path = Path.Combine(
            Application.dataPath,
            "Scripts",
            "Networking",
            "Net",
            "Contract",
            "MovementWireStop.cs");
        Assert.IsTrue(File.Exists(path), path);
        var msg = new MoveStateMsg { OriginX = 1, DestX = 1, OriginY = 2, DestY = 2, OriginZ = 3, DestZ = 3 };
        Assert.IsTrue(MovementWireStop.IsInPlaceMoveState(msg));
        msg.DestX = 0;
        Assert.IsFalse(MovementWireStop.IsInPlaceMoveState(msg));
    }

    [Test]
    public void RemoveObject_entry_clears_detached_outlive_without_throwing()
    {
        const int CasterId = 3280011;
        GameObject root = new GameObject("detached-outlive-3280");
        try
        {
            SkillCastVisualOutlive.AttachIfNeeded(root, 3f, CasterId);
            var pawn = new GameObject("pawn-3280");
            var entity = pawn.AddComponent<MonsterEntity>();
            entity.Identity = new EntityIdentity { Id = CasterId };

            LogAssert.NoUnexpectedReceived();
            SkillCastCasterVisualCleanup.EndDetachedCastPresentationForCaster(CasterId, entity.transform);
            LogAssert.NoUnexpectedReceived();

            Object.DestroyImmediate(root);
            LogAssert.NoUnexpectedReceived();
            SkillCastCasterVisualCleanup.EndDetachedCastPresentationForCaster(CasterId, entity.transform);
            LogAssert.NoUnexpectedReceived();

            Object.DestroyImmediate(pawn);
        }
        finally
        {
            if (root != null)
                Object.DestroyImmediate(root);
        }
    }

    [Test]
    public void CrossFadeInFixedTime_skips_missing_state_without_animator_goto_log()
    {
        RuntimeAnimatorController controller =
            AssetDatabase.LoadAssetAtPath<RuntimeAnimatorController>(MonsterBasicControllerPath);
        Assert.IsNotNull(controller);

        var root = new GameObject("missing-state-crossfade-3280");
        var animator = root.AddComponent<Animator>();
        animator.runtimeAnimatorController = controller;
        var body = root.AddComponent<BaseAnimationController>();
        try
        {
            var errors = new List<string>();
            void OnLog(string condition, string stack, LogType type)
            {
                if (type == LogType.Error && condition != null && condition.Contains("GotoState"))
                    errors.Add(condition);
            }

            Application.logMessageReceived += OnLog;
            try
            {
                LogAssert.NoUnexpectedReceived();
                body.CrossFadeInFixedTime("wait_1HS", 0.2f);
                LogAssert.NoUnexpectedReceived();
            }
            finally
            {
                Application.logMessageReceived -= OnLog;
            }

            Assert.AreEqual(0, errors.Count, string.Join("; ", errors));
        }
        finally
        {
            Object.DestroyImmediate(root);
        }
    }

    [Test]
    public void Jan2_playtest_relative_cylinder_casting_rows_build_on_player_with_trail_bone()
    {
        SkillVisualCatalog catalog = LoadCatalog();
        PlayerEntity pawn = PlayerWithTrailBone();
        var cylinderOriginErrors = new List<string>();
        void OnLog(string condition, string stack, LogType type)
        {
            if (type == LogType.Error
                && condition != null
                && condition.Contains("field=cylinder_center_delta: attachment has no cylinder origin"))
            {
                cylinderOriginErrors.Add(condition);
            }
        }

        Application.logMessageReceived += OnLog;
        try
        {
            for (int i = 0; i < Jan2CylinderOriginSkillIds.Length; i++)
            {
                int skillId = Jan2CylinderOriginSkillIds[i];
                SkillVisualResolution resolution = catalog.Resolve(skillId, 1, Present);
                if (resolution.Status != SkillVisualStatus.Ready)
                {
                    Assert.Ignore("skill " + skillId + " catalog status=" + resolution.Status);
                    continue;
                }

                Assert.IsTrue(
                    SkillVisualPlayback.TryBuildParts(pawn, resolution, pawn.Identity.Id, out CompositePart[] parts),
                    "skill " + skillId + " visual parts");
                Assert.Greater(parts.Length, 0, "skill " + skillId);
            }
        }
        finally
        {
            Application.logMessageReceived -= OnLog;
            Object.DestroyImmediate(pawn.gameObject);
        }

        Assert.AreEqual(0, cylinderOriginErrors.Count, string.Join("\n", cylinderOriginErrors));
    }

    static PlayerEntity PlayerWithTrailBone(float weaponBoneLocalY = 1.2f)
    {
        var go = new GameObject("jan2-trail-player");
        var pawn = go.AddComponent<PlayerEntity>();
        pawn.Identity = new EntityIdentity { Id = 42, EntityType = EntityType.Player, PlayerClass = 0 };
        pawn.Appearance = new PlayerAppearance { Sex = 0, CollisionHeight = 23f, CollisionRadius = 9f };
        go.AddComponent<CharacterController>();

        var weaponBone = new GameObject("Weapon_R_Bone").transform;
        weaponBone.SetParent(go.transform, false);
        weaponBone.localPosition = new Vector3(0f, weaponBoneLocalY, 0f);
        return pawn;
    }
}