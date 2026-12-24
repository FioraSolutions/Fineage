#if UNITY_EDITOR
using System.Collections.Generic;

public static partial class L2InterludeTileBakePipeline
{
    /// <summary>Registered from Editor assembly (material bind, colliders, water, FMOD preflight).</summary>
    public static System.Func<string, L2InterludeBakeStep, string> PreflightEditorImpl;

    public static System.Func<string, List<string>, bool> BindStaticMeshMaterialsImpl;
    public static System.Func<string, string> RunStaticMeshCollidersImpl;
    public static System.Func<string, string> RunWaterVolumesImpl;
    public static System.Func<string, bool> BuildTileSceneImpl;

    public static bool TryPreflight(string tileId, L2InterludeBakeStep steps, out string error)
    {
        TryPreflightCore(tileId, steps, out error);
        if (error != null)
            return false;

        if (PreflightEditorImpl == null)
        {
            error = "L2InterludeTileBakePipeline editor hooks are not registered (PreflightEditorImpl).";
            return false;
        }

        error = PreflightEditorImpl(tileId, steps);
        return error == null;
    }

    internal static bool TryPreflightCore(string tileId, L2InterludeBakeStep steps, out string error)
    {
        error = null;
        if (steps == L2InterludeBakeStep.None)
        {
            error = "no bake steps selected";
            return false;
        }

        if (NeedsT3d(steps))
        {
            try
            {
                L2InterludeMapPaths.RequireT3dAbsolutePath(tileId);
            }
            catch (System.Exception ex)
            {
                error = ex.Message;
                return false;
            }
        }

        if (NeedsUModelExport(steps))
        {
            if (!L2InterludeClientSettings.TryValidateUModelExportRoot(out error))
                return false;
        }

        return true;
    }

    static bool NeedsT3d(L2InterludeBakeStep steps) =>
        (steps & (
            L2InterludeBakeStep.ImportBrushTextures |
            L2InterludeBakeStep.ImportStaticMeshes |
            L2InterludeBakeStep.GenerateStaticMeshScene |
            L2InterludeBakeStep.BuildBrushes |
            L2InterludeBakeStep.BuildSkyBackdrop |
            L2InterludeBakeStep.ImportAmbientSounds |
            L2InterludeBakeStep.BuildAmbientSounds |
            L2InterludeBakeStep.BuildCameras)) != 0;

    static bool NeedsUModelExport(L2InterludeBakeStep steps) =>
        (steps & (
            L2InterludeBakeStep.ImportStaticMeshes |
            L2InterludeBakeStep.BindStaticMeshMaterials)) != 0;
}
#endif