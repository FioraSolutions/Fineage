#if (UNITY_EDITOR)
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using UnityEditor;
using UnityEngine;

public partial class L2T3DStaticMeshImporter
{
    public static void ImportFromListFile(string listAbsolutePath, bool overwrite) {
        L2TerrainInfo terrainInfo = L2T3DInfoParser.LoadStaticMeshInfo(listAbsolutePath);
        ImportFromMeshInfo(terrainInfo, overwrite);
    }

    static void ImportFromMeshInfo(L2TerrainInfo terrainInfo, bool overwrite) {
        string dataFolder = L2InterludeClientSettings.UModelExportRoot;
        if (string.IsNullOrEmpty(dataFolder)) {
            dataFolder = @"D:\Stock\Projects\L2-Unity\umodel_win32\export";
        }

        var canonicalByFbx = new Dictionary<string, string>();
        List<string> files = ProcessStaticMeshInfo(dataFolder, terrainInfo.staticMeshes, canonicalByFbx);
        ImportFiles(dataFolder, files, overwrite, canonicalByFbx);
    }

    private static List<string> ProcessStaticMeshInfo(
        string dataFolder,
        List<L2StaticMesh> staticMeshes,
        Dictionary<string, string> canonicalPackageBySourceFbx) {
        List<string> files = new List<string>();
        int staticMeshCount = 0;
        int textureInfoCount = 0;
        int missingMeshCount = 0;
        int missingTextureInfoCount = 0;
        var missingExportPaths = new List<string>();

        foreach (L2StaticMesh mesh in staticMeshes) {
            if (mesh.staticMesh == null || mesh.staticMesh.Length == 0) continue;
            if (!L2MetaDataUtils.TrySplitPackageAssetRef(mesh.staticMesh, out string folder, out string file)) {
                Debug.LogError("[StaticMesh] invalid static mesh ref '" + mesh.staticMesh + "'");
                continue;
            }

            string exportPackageDir = ResolveExportPackageDirectory(dataFolder, folder);
            string staticMeshPath = Path.Combine(exportPackageDir, file + ".fbx");

            if (!File.Exists(staticMeshPath)) {
                missingMeshCount++;
                string who = string.IsNullOrEmpty(mesh.actorName) ? mesh.staticMesh : mesh.actorName;
                Debug.LogError("[StaticMesh] umodel export missing FBX for " + mesh.staticMesh
                    + " at '" + staticMeshPath + "' (actor " + who + ")");
                missingExportPaths.Add(staticMeshPath);
            } else {
                staticMeshCount++;
                files.Add(staticMeshPath);
                canonicalPackageBySourceFbx[staticMeshPath] = folder;
                string textureInfoPath = Path.Combine(exportPackageDir, "StaticMesh", file + ".props.txt");
                if (!File.Exists(textureInfoPath)) {
                    missingTextureInfoCount++;
                    // Debug.LogWarning("Texture info missing:" + textureInfoPath);
                } else {
                    List<string> textures = ParseTextureInfo(dataFolder, textureInfoPath);
                    textureInfoCount+= textures.Count;
                    files.AddRange(textures);
                }
            }

       
        }

        files = files.Distinct().ToList();

        //files.ForEach((f) => Debug.Log(f)); 

        // Debug.Log($"{staticMeshCount} staticmesh(es) FBX will be imported.");
        // Debug.Log($"{missingMeshCount} missing staticmesh(es) FBX.");
        // Debug.Log($"{textureInfoCount} texture(s) will be imported.");
        // Debug.Log($"{missingTextureInfoCount} missing staticmesh(es) textureinfo.");

        // Debug.LogWarning($"{files.Count} distinct files(s) will be imported.");

        if (missingMeshCount > 0) {
            throw new FileNotFoundException(
                "[StaticMesh] import aborted: " + missingMeshCount + " mesh FBX file(s) missing from umodel export root '"
                + dataFolder + "' (first: '" + missingExportPaths[0] + "')",
                missingExportPaths[0]);
        }

        return files;
    }
}
#endif
