using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;
using VContainer;

public partial class SceneLoader
{
    private void SetSceneRootsActive(string sceneName, bool active, bool keepGameUi = false, bool keepLoginUi = false)
    {
        Scene scene = SceneManager.GetSceneByName(sceneName);
        if (!scene.IsValid() || !scene.isLoaded)
        {
            return;
        }

        GameObject[] roots = scene.GetRootGameObjects();
        for (int i = 0; i < roots.Length; i++)
        {
            if (roots[i] == null)
            {
                continue;
            }

            // Catalog stays inactive whether we are showing or hiding the world.
            if (IsSceneCatalogRoot(roots[i]))
            {
                if (roots[i].activeSelf)
                    roots[i].SetActive(false);
                continue;
            }

            if (keepGameUi && IsGameUiRoot(roots[i]))
            {
                continue;
            }

            if (keepLoginUi && IsLoginUiRoot(roots[i]))
            {
                continue;
            }

            roots[i].SetActive(active);
        }
    }

    private void HideFrontEndScenesKeepCharSelectUi(int attempt)
    {
        SetSceneRootsActive(_lobbyScene, false);
        SetSceneRootsActive(_menuScene, false, keepLoginUi: true);
        LoadingCameraPacketServices.Stop();
    }

    private IEnumerator UnloadLobbyScenesRoutine(int attemptId = 0)
    {
        CharacterSelector selector = LoginPacketServices.Characters;
        if (selector != null)
            selector.ClearLobbyVisuals();
        CharacterCreator creator = LoginPacketServices.Creator;
        if (creator != null)
            creator.DestroyAllPawns();

        // Hide immediately so nothing renders during async unload.
        SetSceneRootsActive(_lobbyScene, false);
        SetSceneRootsActive(_menuScene, false);

        yield return UnloadSceneCompleted(_lobbyScene, attemptId);
        OfficialWorldEmitterPlayback.ClearEnv();
        yield return UnloadSceneCompleted(_menuScene, attemptId);

        if (selector != null)
            selector.ForgetLobbyVisuals();
        LobbyPresentation.ForgetRoot();

        FineageLog.Info(
            FineageLogCategory.World,
            "Lobby unloaded. MenuLoaded="
            + SceneManager.GetSceneByName(_menuScene).isLoaded
            + " LobbyLoaded="
            + SceneManager.GetSceneByName(_lobbyScene).isLoaded);
    }

    private IEnumerator UnloadSceneCompleted(string sceneName, int attemptId = 0)
    {
        Scene scene = SceneManager.GetSceneByName(sceneName);
        if (!scene.IsValid() || !scene.isLoaded)
            yield break;

        if (SceneManager.sceneCount <= 1)
        {
            Debug.LogWarning(
                "[SceneLoader] Skip unload of sole scene '" + sceneName
                + "' — activate Game.unity before unloading front-end.");
            yield break;
        }

        AsyncOperation op = SceneManager.UnloadSceneAsync(sceneName);
        if (op == null)
        {
            Debug.LogWarning("[SceneLoader] UnloadSceneAsync returned null for '" + sceneName + "'.");
            yield break;
        }

        while (!op.isDone)
        {
            if (attemptId != 0 && !AppFlow.IsWorldEntryAttemptCurrent(attemptId))
                yield break;
            yield return null;
        }
    }

    static void EnsureGameplayCamera()
    {
        CameraController controller = CameraPacketServices.Controller;
        if (controller == null)
            controller = UnityEngine.Object.FindFirstObjectByType<CameraController>(FindObjectsInactive.Include);
        if (controller == null)
        {
            FineageLog.Warn(FineageLogCategory.World, "EnsureGameplayCamera: CameraController missing");
            return;
        }

        controller.enabled = true;
        Camera gameplay = controller.GetComponent<Camera>();
        if (gameplay != null)
        {
            gameplay.enabled = true;
            if (!gameplay.CompareTag("MainCamera"))
                gameplay.tag = "MainCamera";
        }

        // Strip accidental MainCamera tags — Menu cams die with Menu unload (no DDOL).
        Camera[] cameras = UnityEngine.Object.FindObjectsByType<Camera>(
            FindObjectsInactive.Include,
            FindObjectsSortMode.None);
        for (int i = 0; i < cameras.Length; i++)
        {
            Camera other = cameras[i];
            if (other == null || other == gameplay || !other.CompareTag("MainCamera"))
                continue;
            other.tag = "Untagged";
            other.enabled = false;
            FineageLog.Warn(
                FineageLogCategory.World,
                "EnsureGameplayCamera demoted extra MainCamera=" + other.name
                + " scene=" + other.gameObject.scene.name);
        }

        NameplatesManager nameplates = NameplatePacketServices.Nameplates;
        if (nameplates != null && gameplay != null)
            nameplates.Camera = gameplay;

        if (gameplay != null)
        {
            StudioListenerLifecycle.AttachRequired(gameplay);
            AudioListenerLifecycle.Attach(gameplay);
        }

        FineageLog.Info(
            FineageLogCategory.World,
            "EnsureGameplayCamera ok name=" + controller.name
            + " camEn=" + (gameplay != null && gameplay.enabled)
            + " Camera.main=" + (Camera.main != null ? Camera.main.name : "null"));
    }

    public void SwitchScene(string sceneName, Action<AsyncOperation> p)
    {
        if (SceneManager.GetActiveScene().name != sceneName)
        {
            // Debug.Log("Switching to scene " + sceneName);
            AsyncOperation asyncLoad = SceneManager.LoadSceneAsync(sceneName);
            asyncLoad.completed += p;
        }
        else
        {
            // Debug.Log("Skipping scene switch " + sceneName);
        }
    }

    private void UnloadScene(string sceneName)
    {
        if (!SceneManager.GetSceneByName(sceneName).IsValid())
            return;
        SceneManager.UnloadSceneAsync(sceneName);
    }
}
