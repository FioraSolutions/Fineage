using System;
using System.Linq;
using NUnit.Framework;
using FMODUnity;

public sealed class L2TileBakeCliEditModeTests
{
    [Test]
    public void Args_require_tile_and_accept_comma_separated()
    {
        Assert.IsTrue(L2TileBakeCliArgs.TryParse(
            new[] { "-batchmode", "--tile", "22_22,22_23" },
            out L2TileBakeCliArgs.ParseResult result,
            out string error));
        Assert.IsNull(error);
        CollectionAssert.AreEquivalent(new[] { "22_22", "22_23" }, result.tileIds);
        Assert.IsFalse(result.hasSteps);
        Assert.AreEqual(L2InterludeTileBakePipeline.FullPerTileCliSteps, result.steps);
    }

    [Test]
    public void Args_reject_missing_tile()
    {
        Assert.IsFalse(L2TileBakeCliArgs.TryParse(new[] { "--steps", "GenerateTerrain" }, out _, out string error));
        Assert.That(error, Does.Contain("--tile"));
    }

    [Test]
    public void Args_parse_validate_only_without_steps()
    {
        Assert.IsTrue(L2TileBakeCliArgs.TryParse(
            new[] { "--tile", "l2_lobby", "--validate-only" },
            out L2TileBakeCliArgs.ParseResult result,
            out _));
        Assert.IsTrue(result.validateStructural);
        Assert.IsTrue(result.validateOnly);
        Assert.IsTrue(result.utilityOnly);
        Assert.AreEqual(L2InterludeBakeStep.None, result.steps);
    }

    [Test]
    public void Args_parse_write_baseline_without_steps()
    {
        Assert.IsTrue(L2TileBakeCliArgs.TryParse(
            new[] { "--tile", "22_22", "--write-baseline" },
            out L2TileBakeCliArgs.ParseResult result,
            out _));
        Assert.IsTrue(result.writeBaseline);
        Assert.IsTrue(result.utilityOnly);
        Assert.AreEqual(L2InterludeBakeStep.None, result.steps);
    }

    [Test]
    public void Args_reject_validate_only_with_steps()
    {
        Assert.IsFalse(L2TileBakeCliArgs.TryParse(
            new[] { "--tile", "22_22", "--validate-only", "--steps", "GenerateTerrain" },
            out _,
            out string error));
        Assert.That(error, Does.Contain("--validate-only"));
        Assert.That(error, Does.Contain("--steps"));
    }

    [Test]
    public void Args_reject_write_baseline_with_steps()
    {
        Assert.IsFalse(L2TileBakeCliArgs.TryParse(
            new[] { "--tile", "22_22", "--write-baseline", "--steps", "GenerateTerrain" },
            out _,
            out string error));
        Assert.That(error, Does.Contain("--write-baseline"));
        Assert.That(error, Does.Contain("--steps"));
    }

    [Test]
    public void Args_reject_empty_steps_and_unknown_flags()
    {
        Assert.IsFalse(L2TileBakeCliArgs.TryParse(
            new[] { "--tile", "22_22", "--steps", "" },
            out _,
            out string empty));
        Assert.That(empty, Does.Contain("non-empty"));

        Assert.IsFalse(L2TileBakeCliArgs.TryParse(
            new[] { "--tile", "22_22", "--step", "GenerateTerrain" },
            out _,
            out string typo));
        Assert.That(typo, Does.Contain("unknown argument"));
    }

    [Test]
    public void Args_parse_steps_and_reject_unknown_step()
    {
        Assert.IsTrue(L2TileBakeCliArgs.TryParse(
            new[] { "--tile", "l2_lobby", "--steps", "GenerateTerrain,ConvertTerrainToMesh" },
            out L2TileBakeCliArgs.ParseResult result,
            out _));
        Assert.IsTrue(result.hasSteps);
        Assert.IsTrue((result.steps & L2InterludeBakeStep.GenerateTerrain) != 0);
        Assert.IsTrue((result.steps & L2InterludeBakeStep.ConvertTerrainToMesh) != 0);

        Assert.IsFalse(L2TileBakeCliArgs.TryParse(
            new[] { "--tile", "22_22", "--steps", "NotARealStep" },
            out _,
            out string bad));
        Assert.That(bad, Does.Contain("unrecognized"));
    }

    [Test]
    public void Downstream_invalidation_colliders_only_stays_colliders_only()
    {
        L2InterludeBakeStep expanded = L2InterludeTileBakePipeline.ApplyDownstreamInvalidation(
            L2InterludeBakeStep.StaticMeshColliders);
        Assert.AreEqual(L2InterludeBakeStep.StaticMeshColliders, expanded);
        Assert.IsFalse((expanded & L2InterludeBakeStep.ImportStaticMeshes) != 0);
        Assert.IsFalse((expanded & L2InterludeBakeStep.GenerateStaticMeshScene) != 0);
        Assert.IsFalse((expanded & L2InterludeBakeStep.BindStaticMeshMaterials) != 0);
        Assert.IsFalse((expanded & L2InterludeBakeStep.WaterVolumes) != 0);
        Assert.IsFalse((expanded & L2InterludeBakeStep.GenerateTerrain) != 0);
    }

    [Test]
    public void Downstream_invalidation_static_mesh_scene_adds_bind_colliders_water()
    {
        L2InterludeBakeStep expanded = L2InterludeTileBakePipeline.ApplyDownstreamInvalidation(
            L2InterludeBakeStep.GenerateStaticMeshScene);
        Assert.IsTrue((expanded & L2InterludeBakeStep.GenerateStaticMeshScene) != 0);
        Assert.IsTrue((expanded & L2InterludeBakeStep.BindStaticMeshMaterials) != 0);
        Assert.IsTrue((expanded & L2InterludeBakeStep.StaticMeshColliders) != 0);
        Assert.IsTrue((expanded & L2InterludeBakeStep.WaterVolumes) != 0);
        Assert.IsFalse((expanded & L2InterludeBakeStep.ImportStaticMeshes) != 0);
    }

    [Test]
    public void Downstream_invalidation_terrain_rebuild_adds_mesh_and_deco_only()
    {
        L2InterludeBakeStep expanded = L2InterludeTileBakePipeline.ApplyDownstreamInvalidation(
            L2InterludeBakeStep.GenerateTerrain);
        Assert.IsTrue((expanded & L2InterludeBakeStep.ConvertTerrainToMesh) != 0);
        Assert.IsTrue((expanded & L2InterludeBakeStep.GenerateDecoLayerMesh) != 0);
        Assert.IsFalse((expanded & L2InterludeBakeStep.GenerateTerrain) == 0);
    }

    [Test]
    public void Summary_report_includes_step_states_and_emitters_line()
    {
        var tracked = new L2InterludeTileBakeTrackedResult { tileId = "22_22", success = false };
        tracked.steps.Add(new L2InterludeTileBakeStepOutcome
        {
            step = L2InterludeBakeStep.ImportStaticMeshes,
            state = L2InterludeTileBakeStepRunState.Succeeded,
        });
        tracked.steps.Add(new L2InterludeTileBakeStepOutcome
        {
            step = L2InterludeBakeStep.BuildAmbientSounds,
            state = L2InterludeTileBakeStepRunState.Failed,
            detail = "missing event",
        });

        string report = L2InterludeTileBakePipeline.FormatSummaryReport(new[] { tracked });
        Assert.That(report, Does.Contain("ImportStaticMeshes: succeeded"));
        Assert.That(report, Does.Contain("BuildAmbientSounds: failed"));
        Assert.That(report, Does.Contain("GenerateMaterials: skipped (not run)"));
        Assert.That(report, Does.Contain("emitters: not baked"));
    }

    [Test]
    public void Ambient_ue_token_maps_to_fmod_event_path()
    {
        // Matches committed *_AmbientSounds.prefab Path: event:/AmbSound/AmbSound/<event>
        Assert.AreEqual(
            "event:/AmbSound/AmbSound/an_wolf_01",
            L2AmbientSoundFmodPaths.EventPathFromUeAmbientName("AmbSound.Animal_Night.an_wolf_01"));
        Assert.AreEqual(
            "event:/AmbSound/AmbSound/stream_medium_04",
            L2AmbientSoundFmodPaths.EventPathFromUeAmbientName("AmbSound.Stream.stream_medium_04"));
        Assert.AreEqual(
            "event:/AmbSound/AmbSound/in_cricket_03",
            L2AmbientSoundFmodPaths.EventPathFromUeAmbientName("AmbSound.Insect_Night.in_cricket_03"));
    }

    [Test]
    public void Fmod_bake_resolver_does_not_initialize_runtime_manager()
    {
        bool runtimeBefore = RuntimeManager.IsInitialized;
        Func<string, FMOD.GUID> prior = EventReference.GuidLookupDelegate;
        try
        {
            EventReference.GuidLookupDelegate = path =>
            {
                if (path == "event:/AmbSound/Test_Group/test_event")
                    return FMOD.GUID.Parse("{11111111-1111-1111-1111-111111111111}");
                return new FMOD.GUID();
            };

            Assert.IsTrue(
                L2FmodBakeEventResolver.TryPathToEventReference(
                    "event:/AmbSound/Test_Group/test_event",
                    out EventReference er,
                    out string error));
            Assert.IsNull(error);
            Assert.IsFalse(er.Guid.IsNull);
            Assert.AreEqual("event:/AmbSound/Test_Group/test_event", er.Path);
            Assert.AreEqual(runtimeBefore, RuntimeManager.IsInitialized);
        }
        finally
        {
            EventReference.GuidLookupDelegate = prior;
        }
    }

    [Test]
    public void Full_per_tile_cli_steps_exclude_global_generate_materials()
    {
        Assert.IsFalse((L2InterludeTileBakePipeline.FullPerTileCliSteps & L2InterludeBakeStep.GenerateMaterials) != 0);
        Assert.IsTrue((L2InterludeTileBakePipeline.FullPerTileCliSteps & L2InterludeBakeStep.BindStaticMeshMaterials) != 0);
        Assert.IsTrue((L2InterludeTileBakePipeline.FullPerTileCliSteps & L2InterludeBakeStep.StaticMeshColliders) != 0);
        Assert.IsTrue((L2InterludeTileBakePipeline.FullPerTileCliSteps & L2InterludeBakeStep.WaterVolumes) != 0);
    }

    [Test]
    public void Tracked_failure_marks_tile_not_baked()
    {
        L2InterludeTileBakeTrackedResult tracked = L2InterludeTileBakePipeline.RunSingleTileTracked(
            "definitely_not_a_tile_id_zz_zz",
            L2InterludeBakeStep.ImportStaticMeshes,
            runPreflight: true,
            L2InterludeTileBakeTrackedOptions.UnifiedCli);
        Assert.IsFalse(tracked.success);
        Assert.IsTrue(tracked.preflightFailed || tracked.steps.Any(s => s.state == L2InterludeTileBakeStepRunState.Failed));
    }
}