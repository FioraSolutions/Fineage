using System;
using System.IO;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

public sealed class LobbyPawnViewManipulatorEditModeTests
{
    const string CamerasPrefab = "Assets/Resources/Data/Maps/l2_lobby/Cameras.prefab";
    const float HoldSeconds = 2f;
    const float YawTolerance = 0.05f;

    GameObject _rig;
    GameObject _rotateTestHost;

    [TearDown]
    public void TearDown()
    {
        if (_rig != null)
            UnityEngine.Object.DestroyImmediate(_rig);
        if (_rotateTestHost != null)
            UnityEngine.Object.DestroyImmediate(_rotateTestHost);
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
    public void LobbyPawnViewManipulator_hold_right_advances_yaw_by_retail_rate_times_seconds()
    {
        LobbyPawnViewManipulator manip = CreateManipulatorWithPawn(out Transform pawn);
        float y0 = pawn.eulerAngles.y;

        manip.BeginRotateRight(rotateRight: true);
        manip.AdvanceHoldRotation(HoldSeconds);

        float delta = Mathf.DeltaAngle(y0, pawn.eulerAngles.y);
        Assert.AreEqual(
            LobbyPawnViewManipulator.LobbyPawnYawDegreesPerSecond * HoldSeconds,
            delta,
            YawTolerance);
    }

    [Test]
    public void LobbyPawnViewManipulator_hold_left_decreases_yaw_by_retail_rate_times_seconds()
    {
        LobbyPawnViewManipulator manip = CreateManipulatorWithPawn(out Transform pawn);
        float y0 = pawn.eulerAngles.y;

        manip.BeginRotateRight(rotateRight: false);
        manip.AdvanceHoldRotation(HoldSeconds);

        float delta = Mathf.DeltaAngle(y0, pawn.eulerAngles.y);
        Assert.AreEqual(
            -LobbyPawnViewManipulator.LobbyPawnYawDegreesPerSecond * HoldSeconds,
            delta,
            YawTolerance);
    }

    [Test]
    public void CharCreation_turn_buttons_map_left_to_decrease_yaw_right_to_increase()
    {
        LobbyPawnViewManipulator manip = CreateManipulatorWithPawn(out Transform pawn);
        float y0 = pawn.eulerAngles.y;

        // LobbyPawnRotateZoomButtonBindings: TurnLeft -> BeginRotateRight(false), TurnRight -> true.
        manip.BeginRotateRight(rotateRight: false);
        manip.AdvanceHoldRotation(HoldSeconds);
        Assert.Less(
            Mathf.DeltaAngle(y0, pawn.eulerAngles.y),
            0f,
            "turn-left must decrease yaw");

        manip.EndRotate();
        float yMid = pawn.eulerAngles.y;
        manip.BeginRotateRight(rotateRight: true);
        manip.AdvanceHoldRotation(HoldSeconds);
        Assert.Greater(
            Mathf.DeltaAngle(yMid, pawn.eulerAngles.y),
            0f,
            "turn-right must increase yaw");
    }

    [Test]
    public void LoginCameraManager_ZoomIn_then_ZoomOut_toggles_detail_zoom()
    {
        LoginCameraManager manager = LoadCameraManagerFromPrefab();
        Camera male = manager.SelectGenderCamera("Human", "Fighter", "Male");
        Assert.IsNotNull(male);
        Camera head = male.transform.Find(LobbyCameraHierarchy.HeadCameraName).GetComponent<Camera>();
        Assert.IsNotNull(head);

        manager.SwitchCamera(male);
        Assert.IsFalse(manager.IsDetailZoomActive);

        manager.ZoomIn();
        Assert.IsTrue(manager.IsDetailZoomActive);
        Assert.IsTrue(head.enabled);

        manager.ZoomOut();
        Assert.IsFalse(manager.IsDetailZoomActive);
        Assert.IsTrue(male.enabled);
    }

    [Test]
    public void Lobby_char_create_and_select_use_shared_LobbyPawnViewManipulator_path()
    {
        string createUi = File.ReadAllText("Assets/Scripts/UI/Login/CharCreationWindow.Ui.Helpers.cs");
        StringAssert.Contains("LobbyPawnRotateZoomButtonBindings.Bind", createUi);
        StringAssert.Contains("LoginPacketServices.PawnView", createUi);

        string selectUi = File.ReadAllText("Assets/Scripts/Game/Character/CharacterSelector.Select.Helpers.cs");
        StringAssert.Contains("LoginPacketServices.PawnView", selectUi);
        StringAssert.Contains("SetRotationTarget", selectUi);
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
    public void LoginCameraManager_switch_gender_body_without_head_throws()
    {
        LoginCameraManager manager = LoadCameraManagerFromPrefab();
        GameObject bodyGo = new GameObject(LobbyCameraHierarchy.MaleChildName);
        bodyGo.transform.SetParent(_rig.transform, false);
        Camera body = bodyGo.AddComponent<Camera>();

        var ex = Assert.Throws<InvalidOperationException>(() => manager.SwitchCamera(body));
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

    LobbyPawnViewManipulator CreateManipulatorWithPawn(out Transform pawn)
    {
        _rotateTestHost = new GameObject("lobby-rotate-test");
        var pawnObject = new GameObject("pawn");
        pawnObject.transform.SetParent(_rotateTestHost.transform, false);
        pawn = pawnObject.transform;
        var manip = _rotateTestHost.AddComponent<LobbyPawnViewManipulator>();
        manip.SetRotationTarget(pawn);
        return manip;
    }

    LoginCameraManager LoadCameraManagerFromPrefab()
    {
        GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(CamerasPrefab);
        Assert.IsNotNull(prefab, CamerasPrefab);
        _rig = UnityEngine.Object.Instantiate(prefab);
        LoginCameraManager manager = _rig.GetComponent<LoginCameraManager>();
        Assert.IsNotNull(manager, CamerasPrefab + " must carry LoginCameraManager on the rig root.");
        Assert.AreSame(
            manager,
            LoginCameraManager.Instance,
            "instantiated lobby rig must wire LoginCameraManager.Awake against its own Cameras root.");
        return manager;
    }
}