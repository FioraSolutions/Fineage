using System.IO;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

/// <summary>
/// #2450: fire in the Orc Village braziers rendered as a flat card seen edge-on.
/// The flame is the StaticMeshActor <c>FX_E_S.Flameset.Default_Flame01</c>, a flat card in the local XY
/// plane whose original UStaticMesh has <c>bUseBillBoard</c>, so retail turns it to face the camera.
/// </summary>
public sealed class StaticMeshBillboard2450EditModeTests
{
    const string FlameMesh = "FX_E_S.Flameset.Default_Flame01";
    const string OrcTile = "18_14";
    const string OrcTilePrefab = "Assets/Resources/Data/Maps/18_14/StaticMeshes.prefab";

    static string RepoRoot => Path.GetFullPath(Path.Combine(Application.dataPath, "..", ".."));

    static int CountFlameActorsInPlacementDump()
    {
        L2MetaDump dump = L2MetaDumpResolver.Resolve(RepoRoot, OrcTile);
        string canonical = L2MetaDumpResolver.CanonicalMesh(FlameMesh);
        int count = 0;
        for (int i = 0; i < dump.Actors.Count; i++)
        {
            if (dump.Actors[i].Mesh == canonical)
                count++;
        }

        return count;
    }

    // Left brazier on the Orc Village bridge next to Guardian of Flame Yakand (t3d Location -49381.86, -113869.08, 60.995).
    static readonly Vector3 LeftBridgeBrazierUu = new Vector3(-49381.8633f, -113869.0781f, 60.995f);

    [Test]
    public void BillboardTableListsTheFlameMeshFromOriginalStaticMeshFlag()
    {
        string path = Path.Combine(Application.streamingAssetsPath, L2StaticMeshBillboardData.MeshTableRelative);
        Assert.IsTrue(File.Exists(path), path);
        Assert.IsTrue(L2StaticMeshBillboardData.IsBillboardMesh(FlameMesh));
        Assert.IsTrue(L2StaticMeshBillboardData.IsBillboardMesh(FlameMesh.ToLowerInvariant()));
        Assert.IsFalse(L2StaticMeshBillboardData.IsBillboardMesh("Rion_Orc_Village_S.Orc_Fire_Pir02"));
        Assert.IsFalse(L2StaticMeshBillboardData.IsBillboardMesh("Rion_Orc_Village_S.Orc_Obj_FirePot"));
    }

    [Test]
    public void FlameCardLiesInLocalXYPlaneSoItsNormalIsLocalZ()
    {
        Mesh mesh = null;
        foreach (Object o in AssetDatabase.LoadAllAssetsAtPath("Assets/Resources/Data/StaticMeshes/FX_E_S/Default_Flame01.fbx"))
        {
            if (o is Mesh m)
                mesh = m;
        }
        Assert.IsNotNull(mesh, "Default_Flame01 mesh");
        Vector3 size = mesh.bounds.size;
        Assert.Less(size.z, 0.5f * Mathf.Min(size.x, size.y), "flame card must be flat along local Z: " + size);
        Assert.Greater(size.y, size.x, "flame card height is local Y: " + size);
    }

    [Test]
    public void FacingRotationTurnsCardNormalTowardCameraAroundWorldUp()
    {
        Vector3 actor = new Vector3(10f, 3f, -4f);
        foreach (Vector3 offset in new[] { new Vector3(5f, 2f, 0f), new Vector3(-3f, 0f, 7f), new Vector3(0f, -1f, -6f), new Vector3(-4f, 9f, -4f) })
        {
            Assert.IsTrue(L2StaticMeshBillboard.TryFacingRotation(actor, actor + offset, out Quaternion r));
            Vector3 normal = r * Vector3.forward;
            Vector3 expected = new Vector3(offset.x, 0f, offset.z).normalized;
            Assert.Greater(Vector3.Dot(normal, expected), 0.9999f, "normal " + normal + " expected " + expected);
            Assert.Greater(Vector3.Dot(r * Vector3.up, Vector3.up), 0.9999f, "card stays upright");
        }
        Assert.IsFalse(L2StaticMeshBillboard.TryFacingRotation(actor, actor + Vector3.up * 5f, out _));
    }

    [Test]
    public void OrcVillageBridgeBrazierFlameFacesTheCameraFromEverySide()
    {
        GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(OrcTilePrefab);
        Assert.IsNotNull(prefab, OrcTilePrefab);
        GameObject root = Object.Instantiate(prefab);
        var cameraGo = new GameObject("billboard-test-camera");
        try
        {
            int bound = L2StaticMeshBillboardSystem.BindTile(root);
            int flames = 0;
            foreach (Transform child in root.transform)
            {
                bool isFlame = string.Equals(L2StaticMeshActorRef.GetMeshRef(child.gameObject), FlameMesh,
                    System.StringComparison.OrdinalIgnoreCase);
                if (isFlame)
                    flames++;
                Assert.AreEqual(isFlame, child.GetComponent<L2StaticMeshBillboard>() != null,
                    child.name + " billboard binding");
            }
            int expectedFlames = CountFlameActorsInPlacementDump();
            Assert.AreEqual(expectedFlames, flames,
                "Default_Flame01 objects in 18_14 StaticMeshes.prefab must match Meta t3d actor count");
            Assert.AreEqual(flames, bound);

            Vector3 expected = VectorUtils.ConvertPosToUnity(LeftBridgeBrazierUu);
            Transform brazier = null;
            float best = 0.05f;
            foreach (Transform child in root.transform)
            {
                if (child.GetComponent<L2StaticMeshBillboard>() == null)
                    continue;
                float d = Vector3.Distance(child.localPosition, expected);
                if (d <= best)
                {
                    best = d;
                    brazier = child;
                }
            }
            Assert.IsNotNull(brazier, "left bridge brazier flame at " + expected);

            Camera camera = cameraGo.AddComponent<Camera>();
            // Include the edge-on view: camera along the card plane of the authored placement.
            Vector3 authoredNormal = brazier.rotation * Vector3.forward;
            Vector3 authoredSide = Vector3.Cross(Vector3.up, authoredNormal).normalized;
            Vector3[] views =
            {
                authoredSide, -authoredSide, authoredNormal, -authoredNormal,
                new Vector3(1f, 0f, 1f).normalized, new Vector3(-1f, 0.3f, 0.4f).normalized
            };
            foreach (Vector3 view in views)
            {
                camera.transform.position = brazier.position + view * 8f;
                L2StaticMeshBillboardSystem.FaceAll(camera);
                Vector3 toCamera = camera.transform.position - brazier.position;
                toCamera.y = 0f;
                Vector3 normal = brazier.rotation * Vector3.forward;
                normal.y = 0f;
                float facing = Mathf.Abs(Vector3.Dot(normal.normalized, toCamera.normalized));
                Assert.Greater(facing, 0.999f, "flame seen edge-on from view " + view + ", |n.cam|=" + facing);
                Assert.Greater(Vector3.Dot(brazier.up, Vector3.up), 0.999f, "flame stays upright");
            }
        }
        finally
        {
            Object.DestroyImmediate(cameraGo);
            Object.DestroyImmediate(root);
        }
    }
}
