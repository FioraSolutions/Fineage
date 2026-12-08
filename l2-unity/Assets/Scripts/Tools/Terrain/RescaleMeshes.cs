#if UNITY_EDITOR
using System.Collections;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

public class RescaleMeshes : MonoBehaviour
{
    [MenuItem("Shnok/[Debug] Rescale Meshes")]
    static void GenerateTerrain() {
        Transform t = GameObject.Find("StaticMeshes").transform;

        for (int i = 0; i < t.childCount; i++) {
            Transform child = t.GetChild(i);
            if(child.localScale.x < 0.1) {
                child.localScale = new Vector3(child.localScale.x * L2WorldUnits.UuPerMeter, child.localScale.y * L2WorldUnits.UuPerMeter, child.localScale.z * L2WorldUnits.UuPerMeter);
            }
        }

    }

    [MenuItem("Shnok/[Debug] Rescale Trunks")]
    static void RescaleTrunks() {
        GameObject[] foundObjects = GameObject.FindObjectsByType<GameObject>(FindObjectsSortMode.None);
        foreach (var gameObj in foundObjects) {
            if (!gameObj.activeSelf)
                continue;

            if (gameObj.name == "trunk") {
               
                gameObj.transform.localScale = new Vector3(gameObj.transform.localScale.x / L2WorldUnits.UuPerMeter, gameObj.transform.localScale.y / L2WorldUnits.UuPerMeter, gameObj.transform.localScale.z / L2WorldUnits.UuPerMeter);
                gameObj.transform.localPosition = new Vector3(gameObj.transform.localPosition.x / L2WorldUnits.UuPerMeter, gameObj.transform.localPosition.y / L2WorldUnits.UuPerMeter, gameObj.transform.localPosition.z / L2WorldUnits.UuPerMeter);
            }
        }

    }

    [MenuItem("Shnok/[Debug] Rescale Decos")]
    static void RescaleDeco() {
        Transform t = GameObject.Find("DecoLayer").transform;
        for (int i = 0; i < t.childCount; i++) {
            Transform child = t.GetChild(i);
            for (int j = 0; j < child.childCount; j++) {
                Transform child2 = child.GetChild(j);
                child2.localScale = new Vector3(child2.localScale.x * L2WorldUnits.UuPerMeter, child2.localScale.y * L2WorldUnits.UuPerMeter, child2.localScale.z * L2WorldUnits.UuPerMeter);
            }
        }

    }
}
#endif