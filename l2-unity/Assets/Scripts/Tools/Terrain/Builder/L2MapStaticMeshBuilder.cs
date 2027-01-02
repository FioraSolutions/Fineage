#if UNITY_EDITOR
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

public class L2MapStaticMeshBuilder : MonoBehaviour
{
    /// <summary>
    /// Interlude FBX (umodel .pskx -> Blender psk import -> FBX) keep UE local X on Unity X, while placement maps
    /// UE X -> Unity Z ((y,z,x)/52.5). Net effect: every mesh was turned -90 deg about Y around its own pivot
    /// (Mother Tree ring/house/bridge at 21_19). Interlude bake sets this to +90 = mesh-local pre-rotation.
    /// Original Shnok assets keep 0. Callers must pass this explicitly — there is no mutable default.
    /// </summary>
    public const float InterludeMeshLocalYawFixDegrees = 90f;

    /// <summary>Legacy Shnok FBX import path; do not use for Interlude tile bakes.</summary>
    public const float ShnokMeshLocalYawFixDegrees = 0f;

    [MenuItem("Shnok/[StaticMeshes] Build static meshes from a tile t3d")]
    static void BuildSoundsMenu() {
        string title = "Select a tile Meta folder or t3d";
        string directory = Path.Combine(Application.dataPath, "Resources/Data/Maps");
        string extension = "t3d";

        string fileToProcess = EditorUtility.OpenFilePanel(title, directory, extension);

        if (!string.IsNullOrEmpty(fileToProcess)) {
            // The t3d is the one placement dump: meta_dump_resolver refuses a tile that still
            // carries the retired StaticMeshActor.json, so the pick is read through it.
            string tile = Path.GetFileNameWithoutExtension(fileToProcess);
            L2StaticMeshActor data = L2T3dStaticMeshActorImporter.GetL2StaticMeshActor(tile);
            GenerateStaticMeshes(data, ShnokMeshLocalYawFixDegrees);
        }
    }

    public static void GenerateStaticMeshes(L2StaticMeshActor staticMeshActor, float meshLocalYawFixDegrees) {
        Vector3 basePosition = new Vector3(staticMeshActor.y, staticMeshActor.z, staticMeshActor.x) * L2WorldUnits.UuToUnity;
        GameObject staticMeshesGo = new GameObject("StaticMeshes");
        GameObject container = new GameObject("StaticMeshes");
        staticMeshesGo.transform.parent = container.transform;

        foreach (var staticMesh in staticMeshActor.staticMeshes) {
            BuildSingleStaticMesh(staticMesh, container, meshLocalYawFixDegrees);
        }
    }

    public static void BuildSingleStaticMesh(L2StaticMesh staticMesh, GameObject container, float meshLocalYawFixDegrees) {
        string who = string.IsNullOrEmpty(staticMesh.actorName) ? "StaticMeshActor" : staticMesh.actorName;
        if (!string.IsNullOrEmpty(staticMesh.unparsedStaticMesh)) {
            throw new System.InvalidOperationException("[StaticMesh] " + who + " has an unparsed StaticMesh line: "
                + staticMesh.unparsedStaticMesh);
        }
        if (string.IsNullOrEmpty(staticMesh.staticMesh)) {
            throw new System.InvalidOperationException("[StaticMesh] " + who + " has no StaticMesh");
        }
        if (string.IsNullOrEmpty(staticMesh.actorName)) {
            throw new System.InvalidOperationException("[StaticMesh] " + staticMesh.staticMesh
                + " has no StaticMeshActor Name= in t3d");
        }
        string meshPath = StaticMeshUtils.GetMeshPath(staticMesh.staticMesh);
        GameObject go = AssetDatabase.LoadAssetAtPath<GameObject>(meshPath);
        if (go == null) {
            throw new System.IO.FileNotFoundException("[StaticMesh] missing FBX for " + staticMesh.staticMesh
                + " at " + meshPath, meshPath);
        }

        float drawScale = staticMesh.sawDrawScale ? staticMesh.scaleX : L2StaticMesh.Ue2DefaultDrawScale;
        L2Ue2ActorXform.Pose pose = L2Ue2ActorXform.Evaluate(
            new Vector3(staticMesh.x, staticMesh.y, staticMesh.z),
            staticMesh.eulerAngles,
            staticMesh.prePivot,
            drawScale,
            staticMesh.drawScale3D,
            staticMesh.hasDrawScale3D,
            meshLocalYawFixDegrees,
            go.transform.rotation,
            go.transform.localScale,
            staticMesh.staticMesh);
        GameObject instantiated = GameObject.Instantiate(
            go,
            pose.position,
            pose.rotation);
        instantiated.name = staticMesh.actorName;
        instantiated.transform.localScale = pose.localScale;
        instantiated.transform.parent = container.transform;
        var collision = instantiated.GetComponent<L2InterludeStaticMeshActorCollision>();
        if (collision == null)
            collision = instantiated.AddComponent<L2InterludeStaticMeshActorCollision>();
        collision.meshRef = staticMesh.staticMesh;
        collision.CopyFrom(staticMesh.collision);
        L2StaticMeshActorMaterialSlots.AssignMissingSlots(
            instantiated,
            meshPath,
            staticMesh.staticMesh,
            staticMesh.skinOverrides);
        var renderFlags = instantiated.GetComponent<L2InterludeStaticMeshActorRender>();
        if (renderFlags == null)
            renderFlags = instantiated.AddComponent<L2InterludeStaticMeshActorRender>();
        renderFlags.CopyFrom(staticMesh.render);
        L2StaticMeshRenderFlagsApply.ApplyToHierarchy(instantiated, renderFlags);
    }
}
#endif
