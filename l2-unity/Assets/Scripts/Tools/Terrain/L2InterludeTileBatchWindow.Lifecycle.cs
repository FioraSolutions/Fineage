#if UNITY_EDITOR
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;

public partial class L2InterludeTileBatchWindow : EditorWindow
{
    const string SelectedTileKey = "Fineage.Interlude.SelectedTile";

    /// <summary>
    /// The tile the single-step Shnok menus act on: the first entry of the window's allowlist, or the
    /// id the batch CLI last ran. No tile is baked into the tool.
    /// </summary>
    public static string SelectedTileId => EditorPrefs.GetString(SelectedTileKey, string.Empty);

    internal static void RememberSelectedTile(string tileId)
    {
        if (!string.IsNullOrEmpty(tileId))
            EditorPrefs.SetString(SelectedTileKey, tileId);
    }

    [MenuItem("Shnok/0. [Interlude] Batch tile bake (#476)...")]
    public static void Open()
    {
        L2InterludeTileBatchWindow window = GetWindow<L2InterludeTileBatchWindow>(true, "Interlude tile bake", true);
        window.minSize = new Vector2(520, 420);
        window.LoadPrefs();
    }

    [MenuItem("Shnok/0.1. [Interlude] Refresh tile manifest")]
    public static void RefreshManifestMenu()
    {
        L2InterludeTileManifestFile manifest = L2InterludeTileManifest.Build();
        L2InterludeTileManifest.WriteToRepo(manifest);
        EditorUtility.DisplayDialog(
            "Interlude tile manifest",
            $"Wrote {L2InterludeTileManifest.ManifestRepoPath}\n" +
            $"Client maps: {manifest.clientMapCount}\n" +
            $"Repo full: {manifest.importedFullCount}, partial: {manifest.importedPartialCount}",
            "OK");
    }

    void LoadPrefs()
    {
        _clientRoot = L2InterludeClientSettings.ClientRoot;
        _umodelExport = L2InterludeClientSettings.UModelExportRoot;
        _umodelSoundExport = L2InterludeClientSettings.UModelSoundExportRoot;
        _umodelSoundUnityExport = L2InterludeClientSettings.UModelSoundUnityExportRoot;
    }

    void SavePrefs()
    {
        L2InterludeClientSettings.ClientRoot = _clientRoot;
        L2InterludeClientSettings.UModelExportRoot = _umodelExport;
        L2InterludeClientSettings.UModelSoundExportRoot = _umodelSoundExport;
        L2InterludeClientSettings.UModelSoundUnityExportRoot = _umodelSoundUnityExport;
    }
}
#endif
