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

        Transform rig = RequireCameraRigRoot();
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

    private void Start() {
        // Cameras wired in Awake so StudioListener exists before FMOD's first Update.
        // Forest login vista: SwitchCamera("Login") → LoginForestPresenter.Present.
        EnsureStudioListener(_activeCamera);
        UpdateListenerPosition();
    }

    public Camera SelectClassCamera(string race, string charClass)
    {
        if (!cameras.TryGetValue(race, out Camera camera) || camera == null)
            return null;

        string path = LobbyCameraHierarchy.RigRootName + "/" + LobbyCameraHierarchy.RaceObjectName(race);
        string child = charClass == "Fighter"
            ? LobbyCameraHierarchy.FighterChildName
            : LobbyCameraHierarchy.MysticChildName;
        return LobbyCameraHierarchy.RequireChildCamera(camera.transform, child, path);
    }

    static Transform RequireCameraRigRoot()
    {
        GameObject rig = GameObject.Find(LobbyCameraHierarchy.RigRootName);
        if (rig == null)
        {
            throw new InvalidOperationException(
                "[LoginCameraManager] lobby camera rig '" + LobbyCameraHierarchy.RigRootName
                + "' not found in loaded scenes.");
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
