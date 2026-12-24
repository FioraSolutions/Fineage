#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;

/// <summary>Registers Editor-only bake steps for <see cref="L2InterludeTileBakePipeline"/>.</summary>
[InitializeOnLoad]
static class L2InterludeTileBakePipelineEditorHooks
{
    static L2InterludeTileBakePipelineEditorHooks()
    {
        L2FmodBakeGuidLookup.EnsureRegistered();

        L2InterludeTileBakePipeline.PreflightEditorImpl = PreflightEditor;
        L2InterludeTileBakePipeline.BindStaticMeshMaterialsImpl = BindMaterials;
        L2InterludeTileBakePipeline.RunStaticMeshCollidersImpl = RunColliders;
        L2InterludeTileBakePipeline.RunWaterVolumesImpl = RunWater;
        L2InterludeTileBakePipeline.BuildTileSceneImpl = L2InterludeTileSceneCli.BuildScene;
    }

    static string PreflightEditor(string tileId, L2InterludeBakeStep steps)
    {
        L2FmodBakeGuidLookup.EnsureRegistered();

        if ((steps & L2InterludeBakeStep.BuildAmbientSounds) != 0)
        {
            string t3d = L2InterludeMapPaths.RequireT3dAbsolutePath(tileId);
            string fmodError = L2FmodBakeEventResolver.ValidateAmbientEventsForT3d(t3d);
            if (fmodError != null)
                return fmodError;
        }

        if ((steps & L2InterludeBakeStep.WaterVolumes) != 0)
        {
            string repoRoot = Path.GetFullPath(Path.Combine(Application.dataPath, "..", ".."));
            try
            {
                L2InterludeWorldTileCatalog.Resolve(tileId, repoRoot);
            }
            catch (Exception ex)
            {
                return "official map dump missing for water volumes: " + ex.Message;
            }
        }

        return null;
    }

    /// <summary>
    /// Shnok 0.1 bind: texture copy + material bind + <see cref="L2InterludeMaterialBinder"/> water/translucent fix
    /// (<c>FixTranslucent</c>) and related props-driven shader fixes.
    /// </summary>
    static bool BindMaterials(string tileId, List<string> log)
    {
        var matLog = new List<string>();
        string exportRoot = L2InterludeClientSettings.UModelExportRoot;
        IEnumerable<string> roots = null;
        if (!string.IsNullOrEmpty(exportRoot) && Directory.Exists(exportRoot))
            roots = new[] { exportRoot };
        L2InterludeMaterialBinder.Bind(roots, matLog, tileId);
        log.AddRange(matLog);
        return !matLog.Any(l => l.StartsWith("ERROR:", StringComparison.Ordinal));
    }

    static (bool success, string log) RunColliders(string tile)
    {
        try
        {
            string log = L2InterludeStaticMeshColliders.Run(new[] { tile });
            return (true, log);
        }
        catch (Exception ex)
        {
            return (false, ex.Message);
        }
    }

    static (bool success, string log) RunWater(string tile)
    {
        try
        {
            var notes = new List<string>();
            if (!L2InterludeWaterVolumes.TryBuildTile(
                    tile,
                    new List<Vector3>(),
                    new List<Vector2>(),
                    new List<int>(),
                    notes,
                    out _,
                    out _))
            {
                return (false, notes.Count > 0 ? string.Join("; ", notes) : tile + ": water build failed");
            }

            string log = L2InterludeWaterVolumes.Run(new[] { tile });
            return (true, log);
        }
        catch (Exception ex)
        {
            return (false, ex.Message);
        }
    }
}
#endif