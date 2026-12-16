using System;
using UnityEngine;
using System.Collections;
using System.Collections.Generic;

public partial class LoginCameraManager : MonoBehaviour
{
    public Camera SelectGenderCamera(string race, string charClass, string gender)
    {
        Camera classCamera = SelectClassCamera(race, charClass);
        if (classCamera == null)
            return null;

        string path = LobbyCameraHierarchy.RigRootName + "/" + LobbyCameraHierarchy.RaceObjectName(race)
                      + "/" + charClass;
        string child = gender == "Male"
            ? LobbyCameraHierarchy.MaleChildName
            : LobbyCameraHierarchy.FemaleChildName;
        return LobbyCameraHierarchy.RequireChildCamera(classCamera.transform, child, path);
    }

    public Camera SelectHeadCamera(string race, string charClass, string gender)
    {
        Camera genderCamera = SelectGenderCamera(race, charClass, gender);
        if (genderCamera == null)
            return null;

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
