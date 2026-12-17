using UnityEngine;
using VContainer;

/// <summary>
/// Cameras rig (LoginCameraManager + LobbyPawnViewManipulator) lives in additive l2_lobby,
/// which loads after <see cref="LoginLifetimeScope"/> builds. Inject those components and refresh
/// lobby consumers once the rig exists.
/// </summary>
public static class LoginLobbyRigInjection
{
    public static void InjectResolvedLobbyRig(IObjectResolver scope)
    {
        if (scope == null)
            return;

        LoginCameraManager manager =
            Object.FindFirstObjectByType<LoginCameraManager>(FindObjectsInactive.Include);
        LobbyPawnViewManipulator manipulator =
            Object.FindFirstObjectByType<LobbyPawnViewManipulator>(FindObjectsInactive.Include);

        if (manager != null)
            scope.Inject(manager);
        if (manipulator != null)
            scope.Inject(manipulator);

        if (scope.TryResolve(out CharacterCreator creator) && creator != null)
            scope.Inject(creator);
    }
}