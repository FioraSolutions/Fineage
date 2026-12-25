using System;
using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

public sealed class LobbyRosterSpawnPart2EditModeTests
{
    [Test]
    public void Batch_reveal_respects_build_generation_guard()
    {
        var session = new VersionedWorkSession();
        int generation = session.BeginNext();
        var coordinator = new LobbyRosterBatchRevealCoordinator(generation, () => session.IsCurrent(generation));

        var pawn = new GameObject("pawn");
        var marker = LobbyRosterHiddenPawnMarker.Attach(pawn, interactionEnabled: false);
        coordinator.MarkSlotFinished(0, marker);

        session.BeginNext();
        Assert.AreEqual(0, coordinator.RevealAllReady(generation));
        Assert.IsNotNull(pawn.GetComponent<LobbyRosterHiddenPawnMarker>());

        Object.DestroyImmediate(pawn);
    }

    [Test]
    public void Batch_reveal_shows_ready_slots_and_skips_failed_slot()
    {
        var session = new VersionedWorkSession();
        int generation = session.BeginNext();
        var coordinator = new LobbyRosterBatchRevealCoordinator(generation, () => session.IsCurrent(generation));

        var readyPawn = new GameObject("ready");
        var readyMarker = LobbyRosterHiddenPawnMarker.Attach(readyPawn, interactionEnabled: false);
        var body = readyPawn.AddComponent<MeshRenderer>();
        body.forceRenderingOff = true;

        coordinator.MarkSlotFinished(0, readyMarker);
        LogAssert.Expect(LogType.Error, "[LobbyRosterTiming] slot=1 build failed: test failure");
        coordinator.MarkSlotFailed(1, new InvalidOperationException("test failure"));

        Assert.AreEqual(1, coordinator.RevealAllReady(generation));
        Assert.IsFalse(body.forceRenderingOff);
        Assert.IsNull(readyPawn.GetComponent<LobbyRosterHiddenPawnMarker>());

        Object.DestroyImmediate(readyPawn);
    }

    [Test]
    public void Hidden_marker_evaluates_animator_before_reveal_enables_renderers()
    {
        var pawn = new GameObject("pawn");
        var child = new GameObject("mesh");
        child.transform.SetParent(pawn.transform, false);
        child.AddComponent<Animator>();
        child.AddComponent<MeshRenderer>().forceRenderingOff = true;

        var marker = LobbyRosterHiddenPawnMarker.Attach(pawn, interactionEnabled: false);
        marker.EnterHiddenAnimationMode();

        Animator animator = child.GetComponent<Animator>();
        Assert.AreEqual(AnimatorCullingMode.AlwaysAnimate, animator.cullingMode);

        marker.Reveal();
        Assert.IsFalse(child.GetComponent<MeshRenderer>().forceRenderingOff);
        Assert.IsNull(pawn.GetComponent<LobbyRosterHiddenPawnMarker>());

        Object.DestroyImmediate(pawn);
    }

    [Test]
    public void Hidden_marker_covers_renderers_added_after_refresh()
    {
        var pawn = new GameObject("pawn");
        var marker = LobbyRosterHiddenPawnMarker.Attach(pawn, interactionEnabled: false);

        var child = new GameObject("armor");
        child.transform.SetParent(pawn.transform, false);
        var renderer = child.AddComponent<MeshRenderer>();

        marker.RefreshHiddenVisuals();
        Assert.IsTrue(renderer.forceRenderingOff);

        marker.Reveal();
        Assert.IsFalse(renderer.forceRenderingOff);

        Object.DestroyImmediate(pawn);
    }

    [Test]
    public void Preload_scheduler_deduplicates_load_keys_and_warm_operations()
    {
        var plan = new LobbyRosterAssetPlan();
        plan.Armors.Add(new LobbyRosterArmorRequirement(21, CharacterRaceAnimation.MFighter));
        plan.Armors.Add(new LobbyRosterArmorRequirement(21, CharacterRaceAnimation.MFighter));
        plan.WeaponModelKeys.Add("MFighter_anim.MFighter_m000_b");
        plan.WeaponModelKeys.Add("mfighter_anim.mfighter_m000_b");
        plan.ArmorMaterialTextureKeys.Add("shared_tex");
        plan.ArmorMaterialTextureKeys.Add("shared_tex");

        List<LobbyRosterPreloadScheduler.WarmOperation> warms =
            LobbyRosterPreloadScheduler.BuildWarmOperationOrder(plan);

        Assert.AreEqual(2, warms.Count, "duplicate armor row and weapon key must not duplicate warm ops");
        Assert.AreEqual(LobbyRosterPreloadScheduler.WarmKind.ArmorRequirement, warms[0].Kind);
        Assert.AreEqual(LobbyRosterPreloadScheduler.WarmKind.WeaponModel, warms[1].Kind);
    }
}