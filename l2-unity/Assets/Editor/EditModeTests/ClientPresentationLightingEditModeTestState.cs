using System;
using System.Reflection;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

/// <summary>EditMode helpers for Assembly-CSharp presentation lighting without *ForTests production hooks.</summary>
internal static class ClientPresentationLightingEditModeTestState
{
    const string LobbyTile = "l2_lobby";

    static GameObject _lobbyTerrainHarness;
    static GameObject _lobbyBackHarness;

    const string LobbyBackMeshAsset =
        "Assets/Resources/Data/StaticMeshes/L2_Lobby/lobby_back.fbx";

    /// <summary>
    /// <see cref="L2LoginVista.ApplyCameraPresentation"/> raycasts the Terrain layer for the baked
    /// l2_lobby sheet and expects <c>lobby_back</c> in the scene. Production loads both with the
    /// additive lobby scene; EditMode suites that call
    /// <see cref="LoginLobbyPresentation.EnterForestLogin"/> must instantiate the committed prefab
    /// at the same world corner as <see cref="SceneLoader"/> / <see cref="MapTileTerrainSheetPlacement"/>.
    /// </summary>
    public static void EnsureLobbyTerrainSheetForVistaProbe()
    {
        EnsureLobbyTerrainSheetOnly();
        EnsureLobbyBackArchOnly();
    }

    static void EnsureLobbyTerrainSheetOnly()
    {
        if (_lobbyTerrainHarness != null)
            return;

        string resourcePath = "Data/Maps/" + LobbyTile + "/" + LobbyTile;
        GameObject prefab = Resources.Load<GameObject>(resourcePath);
        Assert.IsNotNull(prefab, "missing Resources/" + resourcePath + " for LoginVista under-sheet probe");

        _lobbyTerrainHarness = UnityEngine.Object.Instantiate(prefab);
        _lobbyTerrainHarness.name = LobbyTile + "_EditModeVistaHarness";
        MapTileTerrainSheetPlacement.ApplyTerrainCorner(LobbyTile, _lobbyTerrainHarness.transform);

        int terrainLayer = LayerMask.NameToLayer("Terrain");
        Assert.GreaterOrEqual(terrainLayer, 0, "physics layer Terrain is missing");
        _lobbyTerrainHarness.layer = terrainLayer;

        MeshCollider meshCollider = _lobbyTerrainHarness.GetComponent<MeshCollider>();
        Assert.IsNotNull(meshCollider, "l2_lobby terrain prefab must carry a MeshCollider");
        Assert.IsTrue(meshCollider.enabled, "terrain MeshCollider must be enabled for Physics.Raycast");
        Physics.SyncTransforms();
    }

    static void EnsureLobbyBackArchOnly()
    {
        if (_lobbyBackHarness != null)
            return;

        Mesh lobbyBack = LoadLobbyBackMesh();
        Assert.IsNotNull(lobbyBack, LobbyBackMeshAsset + " must export a Mesh sub-asset named lobby_back");

        _lobbyBackHarness = new GameObject("StaticMeshActor73");
        MeshFilter meshFilter = _lobbyBackHarness.AddComponent<MeshFilter>();
        meshFilter.sharedMesh = lobbyBack;
        _lobbyBackHarness.AddComponent<MeshRenderer>();
    }

    static Mesh LoadLobbyBackMesh()
    {
        UnityEngine.Object[] assets = AssetDatabase.LoadAllAssetsAtPath(LobbyBackMeshAsset);
        for (int i = 0; i < assets.Length; i++)
        {
            if (assets[i] is Mesh mesh
                && mesh.name.IndexOf("lobby_back", StringComparison.OrdinalIgnoreCase) >= 0)
                return mesh;
        }

        return null;
    }

    public static void ReleaseLobbyTerrainSheetForVistaProbe()
    {
        if (_lobbyBackHarness != null)
        {
            UnityEngine.Object.DestroyImmediate(_lobbyBackHarness);
            _lobbyBackHarness = null;
        }

        if (_lobbyTerrainHarness == null)
            return;
        UnityEngine.Object.DestroyImmediate(_lobbyTerrainHarness);
        _lobbyTerrainHarness = null;
    }
    public static void ResetActivePhase()
    {
        MethodInfo reset = typeof(ClientPresentationLighting).GetMethod(
            "ResetPhaseOnDomainReload",
            BindingFlags.Static | BindingFlags.NonPublic);
        if (reset == null)
            throw new MissingMethodException(typeof(ClientPresentationLighting).FullName, "ResetPhaseOnDomainReload");
        reset.Invoke(null, null);
    }

    public static bool IsLobbyOutdoorSunEnabled()
    {
        Type vista = typeof(L2LoginVista);
        FieldInfo lobbyField = vista.GetField("_lobbyOutdoorDirectional", BindingFlags.Static | BindingFlags.NonPublic);
        FieldInfo sunField = vista.GetField("_sun", BindingFlags.Static | BindingFlags.NonPublic);
        if (lobbyField == null)
            throw new MissingFieldException(vista.FullName, "_lobbyOutdoorDirectional");
        if (sunField == null)
            throw new MissingFieldException(vista.FullName, "_sun");
        Light lobby = lobbyField.GetValue(null) as Light;
        Light sun = sunField.GetValue(null) as Light;
        Light target = lobby != null ? lobby : sun;
        return target != null && target.enabled;
    }
}