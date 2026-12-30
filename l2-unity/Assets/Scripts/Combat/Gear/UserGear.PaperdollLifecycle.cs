using UnityEngine;

public partial class UserGear : Gear
{
    /// <summary>
    /// Removes a paperdoll mesh (face, hair, armor piece) before <see cref="SyncPaperdollMesh"/>.
    /// Deferred <see cref="Object.Destroy"/> lets the old and new
    /// <see cref="SkinnedMeshRenderer"/> coexist for one frame and breaks face/hair bind.
    /// </summary>
    void DestroyPaperdollPart(GameObject part)
    {
        if (part == null)
            return;
        DestroyPaperdollPartImmediate(part);
    }

    /// <summary>Immediate destroy for paperdoll parts; safe in EditMode and PlayMode.</summary>
    internal static void DestroyPaperdollPartImmediate(GameObject part)
    {
        if (part == null)
            return;
        Object.DestroyImmediate(part);
    }

    void SyncPaperdollMesh()
    {
        _skinnedMeshSync?.SyncMesh();
    }
}