using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// The single StaticMesh billboard path: at tile load binds every StaticMeshActor whose mesh has
/// <c>UStaticMesh.bUseBillBoard</c> (<see cref="L2StaticMeshBillboardData"/>) under the tile's
/// StaticMeshes root to an <see cref="L2StaticMeshBillboard"/>, and before each camera renders turns
/// every bound actor to face that camera. Called from <c>SceneLoader.BindMapTilePart</c>, the one
/// runtime bind for baked tile parts (streamed tiles and the additive l2_lobby scene).
/// </summary>
public static class L2StaticMeshBillboardSystem
{
    static readonly List<L2StaticMeshBillboard> Active = new List<L2StaticMeshBillboard>();
    static L2StaticMeshBillboardDriver _driver;

    public static int ActiveCount => Active.Count;

    internal static void Register(L2StaticMeshBillboard billboard)
    {
        if (billboard != null && !Active.Contains(billboard))
            Active.Add(billboard);
        if (Application.isPlaying)
            EnsureDriver();
    }

    internal static void Unregister(L2StaticMeshBillboard billboard)
    {
        Active.Remove(billboard);
    }

    /// <summary>
    /// Attach billboards to the StaticMeshActors of the instantiated StaticMeshes.prefab
    /// <paramref name="staticMeshesRoot"/>. Returns the number of bound actors.
    /// </summary>
    public static int BindTile(GameObject staticMeshesRoot)
    {
        if (staticMeshesRoot == null)
            return 0;
        int bound = 0;
        Transform root = staticMeshesRoot.transform;
        for (int i = 0; i < root.childCount; i++)
        {
            Transform child = root.GetChild(i);
            string meshRef = L2StaticMeshActorRef.GetMeshRef(child.gameObject);
            if (!L2StaticMeshBillboardData.IsBillboardMesh(meshRef))
                continue;
            L2StaticMeshBillboard billboard = child.GetComponent<L2StaticMeshBillboard>();
            if (billboard == null)
                billboard = child.gameObject.AddComponent<L2StaticMeshBillboard>();
            // EditMode (and disabled objects) do not run OnEnable; registration is idempotent.
            Register(billboard);
            bound++;
        }
        return bound;
    }

    /// <summary>Turns every bound billboard toward <paramref name="camera"/>.</summary>
    public static void FaceAll(Camera camera)
    {
        if (camera == null)
            return;
        for (int i = Active.Count - 1; i >= 0; i--)
        {
            L2StaticMeshBillboard b = Active[i];
            if (b == null)
            {
                Active.RemoveAt(i);
                continue;
            }
            if (b.isActiveAndEnabled)
                b.FaceCamera(camera);
        }
    }

    static void EnsureDriver()
    {
        if (_driver != null)
            return;
        var host = new GameObject("L2StaticMeshBillboard");
        Object.DontDestroyOnLoad(host);
        _driver = host.AddComponent<L2StaticMeshBillboardDriver>();
    }
}

/// <summary>Faces the bound StaticMesh billboards toward each rendering game camera before it draws.</summary>
sealed class L2StaticMeshBillboardDriver : MonoBehaviour
{
    void OnEnable()
    {
        UnityEngine.Rendering.RenderPipelineManager.beginCameraRendering += OnBeginCameraRendering;
    }

    void OnDisable()
    {
        UnityEngine.Rendering.RenderPipelineManager.beginCameraRendering -= OnBeginCameraRendering;
    }

    void OnBeginCameraRendering(UnityEngine.Rendering.ScriptableRenderContext context, Camera camera)
    {
        if (camera == null || camera.cameraType != CameraType.Game)
            return;
        L2StaticMeshBillboardSystem.FaceAll(camera);
    }
}
