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

        BindRigCamera("Login", "Login");
        BindRigCamera("CharSelect", "CharSelect");
        BindRigCamera("Dark Elf", "DarkElf");
        BindRigCamera("Orc", "Orc");
        BindRigCamera("Dwarf", "Dwarf");
        BindRigCamera("Elf", "Elf");
        BindRigCamera("Human", "Human");

        DisableCameras();
        SwitchCamera("Login");
    }

    void BindRigCamera(string key, string childName)
    {
        Transform child = transform.Find(childName);
        if (child == null)
        {
            Debug.LogError(
                "[LoginCameraManager] missing child '"
                + childName
                + "' under rig '"
                + transform.name
                + "' — cannot bind key '"
                + key
                + "'.");
            return;
        }

        Camera camera = child.GetComponent<Camera>();
        if (camera == null)
        {
            Debug.LogError(
                "[LoginCameraManager] child '"
                + childName
                + "' under rig '"
                + transform.name
                + "' has no Camera for key '"
                + key
                + "'.");
            return;
        }

        cameras[key] = camera;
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

    public Camera SelectClassCamera(string race, string charClass) {
        if(cameras.TryGetValue(race, out Camera camera)) {
            if(charClass == "Fighter") {
                return camera.transform.GetChild(0).GetComponent<Camera>();
            }

            return camera.transform.GetChild(1).GetComponent<Camera>();
        }


        return null;
    }
}
