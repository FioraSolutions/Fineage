using UnityEngine;

/// <summary>
/// Resolves UE2 <c>Package.Group.Mesh</c> from a baked StaticMeshes.prefab child.
/// Fresh bakes store <see cref="L2InterludeStaticMeshActorCollision.meshRef"/> and use
/// unique <c>StaticMeshActorN</c> object names; legacy prefabs used the mesh ref as the name
/// and Unity may suffix duplicates as <c>mesh (2)</c>.
/// </summary>
public static class L2StaticMeshActorRef
{
    public static string NormalizeUnityDuplicateSuffix(string gameObjectName)
    {
        int dup = gameObjectName.LastIndexOf(" (", System.StringComparison.Ordinal);
        if (dup > 0 && gameObjectName.EndsWith(")", System.StringComparison.Ordinal))
            return gameObjectName.Substring(0, dup);
        return gameObjectName;
    }

    public static string GetMeshRef(GameObject go)
    {
        if (go == null)
            return "";
        var flags = go.GetComponent<L2InterludeStaticMeshActorCollision>();
        if (flags != null && !string.IsNullOrEmpty(flags.meshRef))
            return flags.meshRef;
        return NormalizeUnityDuplicateSuffix(go.name);
    }
}