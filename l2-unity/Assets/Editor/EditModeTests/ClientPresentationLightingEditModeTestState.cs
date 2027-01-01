using System;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;

/// <summary>EditMode helpers for Assembly-CSharp presentation lighting without *ForTests production hooks.</summary>
internal static class ClientPresentationLightingEditModeTestState
{
    const string LobbyTile = "l2_lobby";

    static GameObject _lobbyTerrainHarness;
    static GameObject _lobbyStaticMeshesHarness;

    /// <summary>
    /// <see cref="L2LoginVista.ApplyCameraPresentation"/> raycasts the Terrain layer for the baked
    /// l2_lobby sheet. Production loads it with the additive lobby scene; EditMode suites that call
    /// <see cref="LoginLobbyPresentation.EnterForestLogin"/> must instantiate the committed prefab
    /// at the same world corner as <see cref="SceneLoader"/> / <see cref="MapTileTerrainSheetPlacement"/>.
    /// </summary>
    public static void EnsureLobbyTerrainSheetForVistaProbe()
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
        if (meshCollider.sharedMesh == null)
        {
            MeshFilter meshFilter = _lobbyTerrainHarness.GetComponent<MeshFilter>();
            Assert.IsNotNull(meshFilter, "l2_lobby terrain prefab must carry a MeshFilter");
            Assert.IsNotNull(meshFilter.sharedMesh, "l2_lobby terrain MeshFilter.sharedMesh missing");
            meshCollider.sharedMesh = meshFilter.sharedMesh;
        }

        Physics.SyncTransforms();

        string staticMeshesPath = "Data/Maps/" + LobbyTile + "/StaticMeshes";
        GameObject staticPrefab = Resources.Load<GameObject>(staticMeshesPath);
        Assert.IsNotNull(staticPrefab, "missing Resources/" + staticMeshesPath + " for LoginVista lobby_back probe");
        _lobbyStaticMeshesHarness = UnityEngine.Object.Instantiate(staticPrefab);
        _lobbyStaticMeshesHarness.name = "StaticMeshes_EditModeVistaHarness";
    }

    public static void ReleaseLobbyTerrainSheetForVistaProbe()
    {
        if (_lobbyStaticMeshesHarness != null)
        {
            UnityEngine.Object.DestroyImmediate(_lobbyStaticMeshesHarness);
            _lobbyStaticMeshesHarness = null;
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