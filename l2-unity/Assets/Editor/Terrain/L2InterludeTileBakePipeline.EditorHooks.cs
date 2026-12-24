#if UNITY_EDITOR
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
        L2InterludeTileBakePipeline.PreflightEditorImpl = PreflightEditor;
        L2InterludeTileBakePipeline.BindStaticMeshMaterialsImpl = BindMaterials;
        L2InterludeTileBakePipeline.RunStaticMeshCollidersImpl = tile => L2InterludeStaticMeshColliders.Run(new[] { tile });
        L2InterludeTileBakePipeline.RunWaterVolumesImpl = tile => L2InterludeWaterVolumes.Run(new[] { tile });
        L2InterludeTileBakePipeline.BuildTileSceneImpl = L2InterludeTileSceneCli.BuildScene;
    }

    static string PreflightEditor(string tileId, L2InterludeBakeStep steps)
    {
        if ((steps & L2InterludeBakeStep.BuildAmbientSounds) != 0)
        {
            string t3d = L2InterludeMapPaths.RequireT3dAbsolutePath(tileId);
            string fmodError = L2FmodBakeEventResolver.ValidateAmbientEventsForT3d(t3d);
            if (fmodError != null)
                return fmodError;
        }

        if ((steps & L2InterludeBakeStep.WaterVolumes) != 0)
        {
            string unityRoot = Path.GetFullPath(Path.Combine(Application.dataPath, ".."));
            string dump = Path.Combine(unityRoot, "docs/interlude-ref/world/maps", tileId + ".unr.json.gz");
            if (!File.Exists(dump))
            {
                string json = Path.Combine(unityRoot, "docs/interlude-ref/world/maps", tileId + ".unr.json");
                if (!File.Exists(json))
                    return "official map dump missing for water volumes: " + dump;
            }
        }

        if ((steps & L2InterludeBakeStep.BindStaticMeshMaterials) != 0
            || (steps & L2InterludeBakeStep.ImportStaticMeshes) != 0)
        {
            if (!L2InterludeClientSettings.TryValidateUModelExportRoot(out string exportError))
                return exportError;
        }

        return null;
    }

    static bool BindMaterials(string tileId, List<string> log)
    {
        var matLog = new List<string>();
        string exportRoot = L2InterludeClientSettings.UModelExportRoot;
        IEnumerable<string> roots = null;
        if (!string.IsNullOrEmpty(exportRoot) && Directory.Exists(exportRoot))
            roots = new[] { exportRoot };
        L2InterludeMaterialBinder.Bind(roots, matLog, tileId);
        log.AddRange(matLog);
        return !matLog.Any(l => l.StartsWith("ERROR:", System.StringComparison.Ordinal));
    }
}
#endif