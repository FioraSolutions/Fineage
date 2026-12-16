using System;
using System.IO;
using UnityEngine;

/// <summary>
/// Runtime <c>package.name</c> → <c>Resources/Data/Textures/…</c> for committed UE2 texture PNGs.
/// </summary>
public static class L2InterludeTextureResources
{
    public static string ResourcesPath(string reference)
    {
        string packageDot = L2InterludeTextureReference.ToPackageDotName(reference);
        string[] folderFile = L2InterludeTextureReference.PackageFolderAndLeaf(packageDot);
        string storage = L2InterludeTextureExportIndex.ResolveStoragePackage(folderFile[0], folderFile[1]);
        return "Data/Textures/" + storage + "/" + folderFile[1];
    }

    public static Texture2D LoadTexture(string reference)
    {
        string path = ResourcesPath(reference);
        Texture2D texture = Resources.Load<Texture2D>(path);
        if (texture == null)
            throw new FileNotFoundException("Interlude texture Resources/" + path + " is missing (reference=" + reference + ")");
        return texture;
    }
}