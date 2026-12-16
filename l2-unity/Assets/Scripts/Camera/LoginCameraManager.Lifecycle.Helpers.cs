using System;
using UnityEngine;
using System.Collections;
using System.Collections.Generic;

public partial class LoginCameraManager : MonoBehaviour
{
    public Camera SelectGenderCamera(string race, string charClass, string gender)
    {
        Camera classCamera = SelectClassCamera(race, charClass);
        string path = LobbyCameraHierarchy.RigRootName + "/" + LobbyCameraHierarchy.RaceObjectName(race)
                      + "/" + charClass;

        string child;
        if (gender == "Male")
            child = LobbyCameraHierarchy.MaleChildName;
        else if (gender == "Female")
            child = LobbyCameraHierarchy.FemaleChildName;
        else
        {
            throw new InvalidOperationException(
                "[LoginCameraManager] SelectGenderCamera: unknown gender '" + gender + "' for race '"
                + race + "' class '" + charClass + "' rig path=" + path + ".");
        }

        return LobbyCameraHierarchy.RequireChildCamera(classCamera.transform, child, path + "/" + gender);
    }

    public Camera SelectHeadCamera(string race, string charClass, string gender)
    {
        Camera genderCamera = SelectGenderCamera(race, charClass, gender);
        string path = LobbyCameraHierarchy.RigRootName + "/" + LobbyCameraHierarchy.RaceObjectName(race)
                      + "/" + charClass + "/" + gender;
        return LobbyCameraHierarchy.RequireChildCamera(
            genderCamera.transform,
            LobbyCameraHierarchy.HeadCameraName,
            path);
    }

    public void SwitchCamera(Camera camera)
    {
        DisableLoginCameras();

        LobbyPresentation.EnsureCameraSeesLobby(camera);
        camera.enabled = true;
        _activeCamera = camera;

        RefreshDetailZoomPair(camera);

        // Race/gender cams are not the credentials Login camera — hide forest root.
        LoginLobbyPresentation.OnSwitchCamera(camera);

        EnsureStudioListener(camera);
        UpdateListenerPosition();
    }
}
