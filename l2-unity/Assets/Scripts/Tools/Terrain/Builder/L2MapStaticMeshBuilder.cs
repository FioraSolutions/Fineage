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
    /// Original Shnok assets keep 0.
    /// </summary>
    public static float MeshLocalYawFix = 0f;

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
            L2StaticMeshActor data = L2JSONStaticMeshActorImporter.GetL2StaticMeshActor(tile);
            if (data == null) {
                return;
            }
            GenerateStaticMeshes(data);
        }
    }

    public static void GenerateStaticMeshes(L2StaticMeshActor staticMeshActor) {
        Vector3 basePosition = new Vector3(staticMeshActor.y, staticMeshActor.z, staticMeshActor.x) * L2WorldUnits.UuToUnity;
        GameObject staticMeshesGo = new GameObject("StaticMeshes");
        GameObject container = new GameObject("StaticMeshes");
        staticMeshesGo.transform.parent = container.transform;

        foreach (var staticMesh in staticMeshActor.staticMeshes) {
            BuildSingleStaticMesh(staticMesh, container);
        }
    }

    public static void BuildSingleStaticMesh(L2StaticMesh staticMesh, GameObject container) {
        string who = string.IsNullOrEmpty(staticMesh.actorName) ? "StaticMeshActor" : staticMesh.actorName;
        if (!string.IsNullOrEmpty(staticMesh.unparsedStaticMesh)) {
            Debug.LogError("[StaticMesh] " + who + " has an unparsed StaticMesh line: "
                + staticMesh.unparsedStaticMesh + ". Skipping this actor.");
            return;
        }
        if (string.IsNullOrEmpty(staticMesh.staticMesh)) {
            Debug.LogError("[StaticMesh] " + who + " has no StaticMesh. Skipping this actor.");
            return;
        }
        string meshPath = StaticMeshUtils.GetMeshPath(staticMesh.staticMesh);
        GameObject go = AssetDatabase.LoadAssetAtPath<GameObject>(meshPath);
        if (go == null) {
            Debug.LogError("[StaticMesh] missing FBX for " + staticMesh.staticMesh + " at " + meshPath);
            return;
        }

        float drawScale = staticMesh.scaleX != 0f ? staticMesh.scaleX : staticMesh.scale;
        L2Ue2ActorXform.Pose pose = L2Ue2ActorXform.Evaluate(
            new Vector3(staticMesh.x, staticMesh.y, staticMesh.z),
            staticMesh.eulerAngles,
            staticMesh.prePivot,
            drawScale,
            staticMesh.drawScale3D,
            staticMesh.hasDrawScale3D,
            MeshLocalYawFix,
            go.transform.rotation,
            go.transform.localScale,
            staticMesh.staticMesh);
        GameObject instantiated = GameObject.Instantiate(
            go,
            pose.position,
            pose.rotation);
        instantiated.name = staticMesh.staticMesh;
        instantiated.transform.localScale = pose.localScale;
        instantiated.transform.parent = container.transform;
        AssignMissingMaterials(instantiated, meshPath, staticMesh.staticMesh);
    }

    /// <summary>
    /// FBX import can leave MeshRenderer slots as null when the external
    /// Materials/*.mat existed after the first import (lobby_back / Jungle03).
    /// Resolve by material name next to the FBX; missing names are errors.
    /// </summary>
    static void AssignMissingMaterials(GameObject root, string meshPath, string meshRef)
    {
        string matDir = Path.Combine(Path.GetDirectoryName(meshPath) ?? "", "Materials")
            .Replace('\\', '/');
        var renderers = root.GetComponentsInChildren<MeshRenderer>(true);
        for (int r = 0; r < renderers.Length; r++)
        {
            MeshRenderer mr = renderers[r];
            Material[] mats = mr.sharedMaterials;
            if (mats == null || mats.Length == 0)
            {
                Debug.LogError("[StaticMesh] " + meshRef + " renderer " + mr.name
                    + " has no material slots at " + meshPath);
                continue;
            }
            bool changed = false;
            for (int i = 0; i < mats.Length; i++)
            {
                if (mats[i] != null)
                    continue;
                string slotName = GuessMaterialName(mr, i);
                Material mat = FindPackageMaterial(matDir, slotName, i);
                if (mat == null)
                {
                    Debug.LogError("[StaticMesh] " + meshRef + " slot " + i
                        + " is null; expected a material under " + matDir
                        + (string.IsNullOrEmpty(slotName) ? "" : (" named " + slotName))
                        + " for " + meshPath);
                    continue;
                }
                mats[i] = mat;
                changed = true;
            }
            if (changed)
                mr.sharedMaterials = mats;
        }
    }

    static string GuessMaterialName(MeshRenderer mr, int slot)
    {
        string assetPath = AssetDatabase.GetAssetPath(
            PrefabUtility.GetCorrespondingObjectFromSource(mr.gameObject));
        if (string.IsNullOrEmpty(assetPath))
            assetPath = AssetDatabase.GetAssetPath(mr.gameObject);
        if (!string.IsNullOrEmpty(assetPath))
        {
            Object[] assets = AssetDatabase.LoadAllAssetsAtPath(assetPath);
            int matIndex = 0;
            for (int i = 0; i < assets.Length; i++)
            {
                if (assets[i] is Material m)
                {
                    if (matIndex == slot)
                        return m.name;
                    matIndex++;
                }
            }
        }
        return null;
    }

    static Material FindPackageMaterial(string matDir, string slotName, int slot)
    {
        if (!string.IsNullOrEmpty(slotName))
        {
            Material named = AssetDatabase.LoadAssetAtPath<Material>(matDir + "/" + slotName + ".mat");
            if (named != null)
                return named;
        }
        // Single-material packages (lobby_back → Jungle03.mat): the FBX slot is
        // null after import, but Materials/ holds the only official diffuse mat.
        if (!Directory.Exists(matDir))
            return null;
        string[] mats = Directory.GetFiles(matDir, "*.mat");
        if (mats.Length == 1 && slot == 0)
            return AssetDatabase.LoadAssetAtPath<Material>(mats[0].Replace('\\', '/'));
        return null;
    }
}
#endif
