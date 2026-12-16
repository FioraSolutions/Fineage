using System;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

public sealed class LobbyPawnViewManipulatorEditModeTests
{
    const string CamerasPrefab = "Assets/Resources/Data/Maps/l2_lobby/Cameras.prefab";

    GameObject _rig;

    [TearDown]
    public void TearDown()
    {
        if (_rig != null)
            UnityEngine.Object.DestroyImmediate(_rig);
    }

    [Test]
    public void LobbyPawnViewManipulator_begin_rotate_throws_without_pawn_target()
    {
        var host = new GameObject("lobby-pawn-view-test");
        try
        {
            var manip = host.AddComponent<LobbyPawnViewManipulator>();
            Assert.Throws<InvalidOperationException>(() => manip.BeginRotateRight(true));
        }
        finally
        {
            UnityEngine.Object.DestroyImmediate(host);
        }
    }

    [Test]
    public void LoginCameraManager_ZoomIn_activates_named_head_not_first_child()
    {
        LoginCameraManager manager = LoadCameraManagerFromPrefab();
        Camera male = manager.SelectGenderCamera("Human", "Fighter", "Male");
        Assert.IsNotNull(male);

        GameObject decoy = new GameObject("Decoy");
        decoy.transform.SetParent(male.transform, false);
        decoy.transform.SetAsFirstSibling();
        decoy.AddComponent<Camera>();

        Camera head = male.transform.Find(LobbyCameraHierarchy.HeadCameraName).GetComponent<Camera>();
        Assert.IsNotNull(head);

        manager.SwitchCamera(male);
        manager.ZoomIn();

        Assert.IsTrue(head.enabled, "zoom must enable the Head camera, not the first sibling");
        Assert.IsTrue(manager.IsDetailZoomActive);
    }

    [Test]
    public void LoginCameraManager_ZoomIn_throws_when_head_child_missing()
    {
        LoginCameraManager manager = LoadCameraManagerFromPrefab();
        GameObject bodyGo = new GameObject("TmpBodyWithoutHead");
        bodyGo.transform.SetParent(_rig.transform, false);
        Camera body = bodyGo.AddComponent<Camera>();

        manager.SwitchCamera(body);
        var ex = Assert.Throws<InvalidOperationException>(() => manager.ZoomIn());
        StringAssert.Contains(LobbyCameraHierarchy.HeadCameraName, ex.Message);
    }

    [Test]
    public void LoginCameraManager_human_fighter_male_zoom_matches_rig_prefab()
    {
        LoginCameraManager manager = LoadCameraManagerFromPrefab();
        Camera male = manager.SelectGenderCamera("Human", "Fighter", "Male");
        Assert.IsNotNull(male);
        Camera head = male.transform.Find(LobbyCameraHierarchy.HeadCameraName).GetComponent<Camera>();
        Assert.IsNotNull(head);

        manager.SwitchCamera(male);
        manager.ZoomIn();
        Assert.IsTrue(head.enabled);
        Assert.IsTrue(manager.IsDetailZoomActive);
    }

    [Test]
    public void CharacterCreator_RotatePawn_requires_lobby_pawn_view_manipulator()
    {
        var host = new GameObject("creator-host");
        try
        {
            var creator = host.AddComponent<CharacterCreator>();
            Assert.Throws<InvalidOperationException>(() => creator.RotatePawn(true));
        }
        finally
        {
            UnityEngine.Object.DestroyImmediate(host);
        }
    }

    LoginCameraManager LoadCameraManagerFromPrefab()
    {
        GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(CamerasPrefab);
        Assert.IsNotNull(prefab, CamerasPrefab);
        _rig = UnityEngine.Object.Instantiate(prefab);
        LoginCameraManager manager = _rig.GetComponent<LoginCameraManager>();
        Assert.IsNotNull(manager);
        return manager;
    }
}