using UnityEngine;

public partial class UserGear : Gear
{
    public void EquipFace(GameObject facePiece)
    {
        DestroyPaperdollPart(Face);

        Face = facePiece;
        if (Face != null)
            Face.transform.SetParent(_container.transform, false);

        SyncPaperdollMesh();
    }

    public void OnDestroyGameObject(GameObject go)
    {
        if (go == null)
            return;
        IPoolManager pool = ObjectPoolPacketServices.Pool;
        if (pool != null && pool.ReturnToPool(ObjectType.Armor, go))
            return;
        DestroyPaperdollPartImmediate(go);
    }

    void OnSyncMesh()
    {
        SyncPaperdollMesh();
    }

    public void AddUserGearLink(GameObject face, GameObject hair1, GameObject hair2) {
        Face = face;
        Hair1 = hair1;
        Hair2 = hair2;
    }
}
