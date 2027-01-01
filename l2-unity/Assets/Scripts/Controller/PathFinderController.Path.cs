using UnityEngine;

public partial class PathFinderController : MonoBehaviour
{
    void OnDestroy()
    {
        _instance = null;
    }

    void OnDrawGizmos()
    {
        if (!_debugPathFinder || !Application.isPlaying)
            return;

        Geodata geodata = GeodataPacketServices.Geodata;
        if (geodata == null || !geodata.Loaded)
            return;

        float nodeSize = geodata.NodeSize;
        Vector3 cubeSize = new Vector3(nodeSize - nodeSize / 10f, 0.1f, nodeSize - nodeSize / 10f);
        Gizmos.color = Color.white;
    }
}