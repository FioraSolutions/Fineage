using UnityEngine;
using UnityEngine.SceneManagement;

public partial class World
{
    void BindPerfMetricsContext()
    {
        FineageClientPerfContextRegistry.Bind(
            spawnedEntityCount: () => _entities.AllCount,
            visiblePawnCount: FineageVisibilityPawnCountRegistry.Read,
            custom: BuildPerfWorldContext);
    }

    void ClearPerfMetricsContext()
    {
        FineageClientPerfContextRegistry.Clear();
    }

    FineagePerfWorldContext BuildPerfWorldContext()
    {
        PlayerEntity local = DomainPacketServices.LocalPlayer;
        PlayerController controller = ControllerPacketServices.Player;

        bool hasPos = false;
        float x = 0f;
        float y = 0f;
        float z = 0f;
        string tile = string.Empty;

        Transform t = null;
        if (local != null)
            t = local.transform;
        else if (controller != null)
            t = controller.transform;

        if (t != null)
        {
            hasPos = true;
            x = t.position.x;
            y = t.position.y;
            z = t.position.z;
            Vector3 l2 = VectorUtils.ConvertPosUnityToL2j(t.position);
            VectorUtils.GetSwMapTile(l2, out int tx, out int ty);
            tile = VectorUtils.FormatSwMapName(tx, ty);
        }

        return new FineagePerfWorldContext(
            hasPos,
            x,
            y,
            z,
            SceneManager.GetActiveScene().name,
            tile,
            _entities.AllCount,
            FineageVisibilityPawnCountRegistry.Read(),
            FineageZoneRttRegistry.Read());
    }
}