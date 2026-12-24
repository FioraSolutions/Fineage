/// <summary>
/// Maps Interlude <c>StaticMesh'Package.Group.Mesh'</c> refs to shipped
/// <c>Resources/Data/StaticMeshes</c> load paths.
/// </summary>
public static class L2MovableStaticMeshResources
{
    public const string MeshRoot = "Data/StaticMeshes";

    public static string ResourcesPathFromMeshRef(string meshRef)
    {
        string[] folderFile = L2DecoTextureRefs.SplitPackageRef(meshRef);
        if (folderFile == null || folderFile.Length < 2
            || string.IsNullOrEmpty(folderFile[0]) || string.IsNullOrEmpty(folderFile[1]))
            return null;
        return MeshRoot + "/" + folderFile[0] + "/" + folderFile[1];
    }
}