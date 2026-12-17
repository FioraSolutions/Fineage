using System;
using UnityEngine;
using System.Collections;
using System.Collections.Generic;

public partial class LoginCameraManager : MonoBehaviour
{
    void Awake() {
        if (_instance == null) {
            _instance = this;
        } else if (_instance != this) {
            Destroy(this);
            return;
        }

        // Always-on listener on this manager (cameras get enabled/disabled; FMOD counts OnEnable).
        if (GetComponent<FMODUnity.StudioListener>() == null)
            gameObject.AddComponent<FMODUnity.StudioListener>();

        Transform rig = RequireCameraRigRootForThisManager();
        cameras.Add("Login", RequireNamedRigCamera(rig, "Login"));
        cameras.Add("CharSelect", RequireNamedRigCamera(rig, "CharSelect"));
        cameras.Add("Dark Elf", RequireNamedRigCamera(rig, "DarkElf"));
        cameras.Add("Orc", RequireNamedRigCamera(rig, "Orc"));
        cameras.Add("Dwarf", RequireNamedRigCamera(rig, "Dwarf"));
        cameras.Add("Elf", RequireNamedRigCamera(rig, "Elf"));
        cameras.Add("Human", RequireNamedRigCamera(rig, "Human"));

        DisableCameras();
        SwitchCamera("Login");
    }

    void OnDestroy()
    {
        if (_instance == this)
            _instance = null;
    }

    private void Start() {
        // Cameras wired in Awake so StudioListener exists before FMOD's first Update.
        // Forest login vista: SwitchCamera("Login") → LoginForestPresenter.Present.
        EnsureStudioListener(_activeCamera);
        UpdateListenerPosition();
    }

    public Camera SelectClassCamera(string race, string charClass)
    {
        Camera raceCamera = RequireRaceCamera(race);
        string rigRaceObject = LobbyCameraHierarchy.RaceObjectName(race);
        string path = LobbyCameraHierarchy.RigRootName + "/" + rigRaceObject;

        string child;
        if (charClass == "Fighter")
            child = LobbyCameraHierarchy.FighterChildName;
        else if (charClass == "Mystic")
            child = LobbyCameraHierarchy.MysticChildName;
        else
        {
            throw new InvalidOperationException(
                "[LoginCameraManager] SelectClassCamera: unknown class '" + charClass + "' for race '"
                + race + "' rig path=" + path + ".");
        }

        return LobbyCameraHierarchy.RequireChildCamera(raceCamera.transform, child, path + "/" + charClass);
    }

    Camera RequireRaceCamera(string race)
    {
        if (string.IsNullOrEmpty(race))
        {
            throw new InvalidOperationException(
                "[LoginCameraManager] RequireRaceCamera: race name is required.");
        }

        if (!cameras.TryGetValue(race, out Camera camera) || camera == null)
        {
            string rigObject = LobbyCameraHierarchy.RaceObjectName(race);
            throw new InvalidOperationException(
                "[LoginCameraManager] race camera '" + race + "' missing from lobby rig (expected "
                + LobbyCameraHierarchy.RigRootName + "/" + rigObject + ").");
        }

        return camera;
    }

    /// <summary>
    /// Prefer this manager's own transform when it lives on the rig root (Cameras.prefab).
    /// Avoids GameObject.Find picking a stale rig in EditMode tests or multi-scene loads.
    /// </summary>
    Transform RequireCameraRigRootForThisManager()
    {
        if (gameObject.name == LobbyCameraHierarchy.RigRootName)
            return transform;

        Transform underSelf = transform.Find(LobbyCameraHierarchy.RigRootName);
        if (underSelf != null)
            return underSelf;

        GameObject rig = GameObject.Find(LobbyCameraHierarchy.RigRootName);
        if (rig == null)
        {
            throw new InvalidOperationException(
                "[LoginCameraManager] lobby camera rig '" + LobbyCameraHierarchy.RigRootName
                + "' not found on manager '" + gameObject.name + "' or in loaded scenes.");
        }

        return rig.transform;
    }

    static Camera RequireNamedRigCamera(Transform rig, string objectName)
    {
        Transform node = rig.Find(objectName);
        if (node == null)
        {
            throw new InvalidOperationException(
                "[LoginCameraManager] rig camera '" + objectName + "' missing under '"
                + rig.name + "'.");
        }

        Camera camera = node.GetComponent<Camera>();
        if (camera == null)
        {
            throw new InvalidOperationException(
                "[LoginCameraManager] rig object '" + objectName + "' has no Camera.");
        }

        return camera;
    }
}
