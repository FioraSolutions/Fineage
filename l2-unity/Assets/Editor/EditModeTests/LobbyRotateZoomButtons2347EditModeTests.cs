using System;
using System.Collections.Generic;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.UIElements;
using VContainer;
using Object = UnityEngine.Object;

/// <summary>
/// #2347: char-create TurnLeftButton / ZoomButton / TurnRightButton.
/// Drives the same CharacterCreator entry points the buttons call (BeginRotatePawn / StopRotatingPawn / PawnView.ToggleDetailZoom)
/// on the real Cameras.prefab rig and a lobby pawn carrying SelectableCharacterEntity.
/// </summary>
public sealed class LobbyRotateZoomButtons2347EditModeTests
{
    const string CamerasPath = "Assets/Resources/Data/Maps/l2_lobby/Cameras.prefab";
    const string CharCreateUxmlPath = "Assets/Resources/Data/UI/_Elements/Login/CharCreationWindow.uxml";

    readonly List<GameObject> _spawned = new List<GameObject>();
    IObjectResolver _app;
    IScopedObjectResolver _lobby;
    CharacterCreator _creator;
    LoginCameraManager _camera;

    GameObject Spawn(string name)
    {
        var go = new GameObject(name);
        _spawned.Add(go);
        return go;
    }

    [SetUp]
    public void SetUp()
    {
        _app = null;
        _lobby = null;

        GameObject rigPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(CamerasPath);
        Assert.IsNotNull(rigPrefab, CamerasPath + " missing");
        GameObject rig = Object.Instantiate(rigPrefab);
        _spawned.Add(rig);
        _camera = rig.GetComponentInChildren<LoginCameraManager>(true);
        if (_camera == null)
            _camera = rig.AddComponent<LoginCameraManager>();
        Assert.IsNotNull(_camera);

        var appBuilder = new ContainerBuilder();
        MotionPipelineRegistration.Register(appBuilder);
        _app = appBuilder.Build();
        _lobby = _app.CreateScope(child => { });
        HierarchyScopeInjection.BindLobby(_lobby);

        GameObject host = Spawn("creator");
        _creator = host.AddComponent<CharacterCreator>();
    }


    Camera RigCamera(string path)
    {
        Transform t = _camera.transform.Find(path);
        Assert.IsNotNull(t, "Cameras rig missing " + path);
        return t.GetComponent<Camera>();
    }

    // EditMode cannot run the FMOD StudioListener bootstrap (DontDestroyOnLoad is play-mode only).
    // LoginCameraManager enables the target camera before attaching the listener, so the camera switch
    // itself has happened when that bootstrap throws here.
    static void IgnoreEditModeAudioBootstrap(System.Action action)
    {
        try { action(); }
        catch (InvalidOperationException e) when (e.Message.Contains("DontDestroyOnLoad")) { }
    }

    void Switch(Camera c) { IgnoreEditModeAudioBootstrap(() => _camera.SwitchCamera(c)); }
    static void Zoom(System.Action a) { IgnoreEditModeAudioBootstrap(a); }

    [TearDown]
    public void TearDown()
    {
        UnityEngine.TestTools.LogAssert.ignoreFailingMessages = false;
        if (_camera != null)
            _camera.DisableLoginCameras();
        foreach (GameObject go in _spawned)
            if (go != null)
                Object.DestroyImmediate(go);
        _spawned.Clear();
        if (_lobby != null)
        {
            HierarchyScopeInjection.UnbindLobby(_lobby);
            _lobby.Dispose();
        }
        if (_app != null)
            _app.Dispose();
    }

    SelectableCharacterEntity MakeLobbyPawn(float slotYaw)
    {
        GameObject pawn = Spawn("lobby-pawn");
        pawn.SetActive(false);
        SelectableCharacterEntity entity = pawn.AddComponent<SelectableCharacterEntity>();
        pawn.SetActive(true);
        pawn.transform.eulerAngles = new Vector3(0f, slotYaw, 0f);
        return entity;
    }

    static float Yaw(Transform t)
    {
        return Mathf.DeltaAngle(0f, t.eulerAngles.y);
    }

    static void RunLobbyArrivalFacing(SelectableCharacterEntity entity)
    {
        // EditMode does not tick MonoBehaviour.Update; run the pawn's own arrival-facing step.
        entity.TickLobbyArrival();
    }

    [Test]
    public void CharCreate_uxml_has_the_three_rotate_zoom_buttons()
    {
        var uxml = AssetDatabase.LoadAssetAtPath<VisualTreeAsset>(CharCreateUxmlPath);
        Assert.IsNotNull(uxml, CharCreateUxmlPath);
        TemplateContainer tree = uxml.Instantiate();
        VisualElement rotate = tree.Q<VisualElement>("CharacterRotateWindow");
        Assert.IsNotNull(rotate);
        Assert.IsNotNull(rotate.Q<Button>("TurnLeftButton"));
        Assert.IsNotNull(rotate.Q<Button>("ZoomButton"));
        Assert.IsNotNull(rotate.Q<Button>("TurnRightButton"));
    }

    [TestCase(+1, 1)]
    [TestCase(-1, -1)]
    public void Hold_rotate_turns_pawn_and_pawn_keeps_yaw_after_release(int dir, int expectedSign)
    {
        SelectableCharacterEntity pawn = MakeLobbyPawn(30f);
        var slot = new Logongrp { Yaw = 30f / 360f * 65536f };
        pawn.SetDestination(slot);

        // EditMode does not run LoginCameraManager.Awake, so drive the shared controller directly
        // (CharacterCreator.PawnView builds the same LobbyPawnViewManipulator in play mode).
        var view = new LobbyPawnViewManipulator(_camera);
        view.SetRotationTarget(pawn.transform);
        if (dir > 0) view.BeginRotateLeft(); else view.BeginRotateRight();

        for (int i = 0; i < 10; i++)
        {
            view.AdvanceHoldRotation(0.1f);
            RunLobbyArrivalFacing(pawn);
        }

        float turned = Mathf.DeltaAngle(30f, Yaw(pawn.transform));
        Assert.AreEqual(expectedSign, System.Math.Sign(turned), "yaw delta=" + turned);
        Assert.AreEqual(69f, Mathf.Abs(turned), 1.5f, "1 s hold should turn ~69 deg, got " + turned);

        view.EndRotate();
        for (int i = 0; i < 10; i++)
        {
            view.AdvanceHoldRotation(0.1f);
            RunLobbyArrivalFacing(pawn);
        }

        float kept = Mathf.DeltaAngle(30f, Yaw(pawn.transform));
        Assert.AreEqual(turned, kept, 0.5f, "pawn snapped back to slot yaw after release");
    }

    [Test]
    public void Zoom_toggles_between_gender_body_and_face_camera_for_every_race()
    {
        UnityEngine.TestTools.LogAssert.ignoreFailingMessages = true; // LoginForestMusic error without FMOD in EditMode
        string[] races = { "Human", "Elf", "DarkElf", "Dwarf", "Orc" };
        foreach (string race in races)
        {
            Transform raceRoot = _camera.transform.root.Find(race);
            if (raceRoot == null)
                raceRoot = GameObject.Find(race)?.transform;
            Assert.IsNotNull(raceRoot, race);
            foreach (Transform cls in Children(raceRoot))
            foreach (Transform body in Children(cls))
            {
                Camera bodyCam = body.GetComponent<Camera>();
                Assert.IsNotNull(bodyCam, body.name);
                Switch(bodyCam);
                Assert.IsFalse(_camera.IsDetailZoomActive, race + "/" + cls.name + "/" + body.name);

                Zoom(() => _camera.ZoomIn());
                Assert.IsTrue(_camera.IsDetailZoomActive, "zoom in " + race + "/" + cls.name + "/" + body.name);
                Camera face = body.GetChild(0).GetComponent<Camera>();
                Assert.IsTrue(face.enabled, "face camera not enabled " + race + "/" + cls.name + "/" + body.name);
                Assert.IsFalse(bodyCam.enabled, "body camera still enabled");

                Zoom(() => _camera.ZoomOut());
                Assert.IsFalse(_camera.IsDetailZoomActive);
                Assert.IsTrue(bodyCam.enabled, "body camera not restored");
            }
        }
    }

    static IEnumerable<Transform> Children(Transform t)
    {
        for (int i = 0; i < t.childCount; i++)
            yield return t.GetChild(i);
    }

    [Test]
    public void Zoom_from_face_view_after_appearance_arrows_goes_back_to_body()
    {
        UnityEngine.TestTools.LogAssert.ignoreFailingMessages = true; // LoginForestMusic error without FMOD in EditMode
        Camera head = RigCamera("Human/Fighter/Male/Head");
        Assert.IsNotNull(head);
        Switch(head);
        Assert.IsTrue(_camera.IsDetailZoomActive);

        Zoom(() => _camera.ZoomIn()); // must not throw GetChild on the leaf face camera
        Assert.IsTrue(_camera.IsDetailZoomActive);

        Zoom(() => _camera.ZoomOut());
        Assert.IsFalse(_camera.IsDetailZoomActive);
        Camera body = RigCamera("Human/Fighter/Male");
        Assert.IsTrue(body.enabled);
        Assert.IsFalse(head.enabled);
    }
}
