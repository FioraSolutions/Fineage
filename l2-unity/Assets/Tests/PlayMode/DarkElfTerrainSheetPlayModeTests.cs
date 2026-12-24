using System.Collections;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

/// <summary>
/// #2274 regression: the 20_18 terrain sheet must render and collide everywhere
/// the retail QuadVisibilityBitmap leaves quads visible, and must have no
/// collision over the hidden cave hole at the dark-elf temple spawn.
/// The sheet used to be hidden wholesale by a runtime gate component, which
/// left the village street over a void.
///
/// The tile is loaded through the production path only:
/// Menu scene -> Game prefab (GameManager + SceneLoader, DontDestroyOnLoad)
/// -> AppLifetimeScope -> LocalPlayerInfo -> SceneLoader.LoadSWMap()
/// -> FinishLoadSWMap -> OnWorldSceneLoaded -> World.SpawnPlayer.
/// Nothing here assembles a scene or a tile by hand.
///
/// This fixture lives in Fineage.PlayModeTests and drives the world
/// through asmdef seams only: ISceneLoader and
/// IZoneTransport.PlayerInfo from Fineage.Di, and
/// ILocalPlayerSlot / IWorldEntityLookup from the
/// Game scope. On dev (gate present) the sheet is force-hidden while the
/// player is underground and the street raycast dead-ends on the swapped
/// walkable mesh, so this test is red; after the gate deletion it is green.
/// </summary>
public sealed class DarkElfTerrainSheetPlayModeTests
{
    const string Tile = "20_18";
    const string GameScene = "Game";
    const string MenuScene = "Menu";
    const string LobbyScene = "l2_lobby";

    // Temple (underground) start, Interlude UE2 units (x, y-height, z).
    static readonly Vector3 TempleSpawnUe = new Vector3(28295f, 11063f, -4224f);
    // Village street on the same tile, Unity XZ (200, 300); quad visible in the bitmap.
    static readonly Vector2 StreetUnityXz = new Vector2(200f, 300f);

    static readonly string[] ScenesToUnload =
    {
        GameScene, MenuScene, LobbyScene
    };

    const int PlayerProbeId = 2274;

    GameObject _gameRoot;
    IZoneTransport _transport;
    Transform _playerTransform;
    CharacterController _playerController;
    MeshRenderer _sheetRenderer;
    MeshCollider _sheetCollider;
    Mesh _sourceMesh;

    [UnityTest]
    [Timeout(600000)] // production boot + LoadSWMap can exceed 300s on loaded CI runners (see #2274).
    public IEnumerator DarkElfTerrainSheet()
    {
        // Production boot logs data gaps (e.g. ModelTable slots whose .mat is
        // not committed) through Debug.LogError. The Unity test runner fails
        // the test on the first unhandled error log, which would mask the
        // sheet behaviour this fixture proves — the same posture as
        // L2Ue2MaterialChainEditModeTests. Restored before teardown assertions.
        bool previousIgnoreFailingMessages = LogAssert.ignoreFailingMessages;
        LogAssert.ignoreFailingMessages = true;
        yield return BootProductionWorld(TempleSpawnUe);
        LogAssert.ignoreFailingMessages = previousIgnoreFailingMessages;
        AssertSheetBound("after production LoadSWMap of tile " + Tile);

            // --- Underground temple spawn: feet below the sheet, over the hidden hole.
            Assert.IsTrue(ResolveLocalPlayerSlot().TryGetPosition(out Vector3 spawnFeet),
                "local player slot has no position after production spawn");
            Assert.AreEqual(TempleSpawnUe.y, VectorUtils.ConvertPosUnityToL2j(spawnFeet).y, 1f,
                "player must stand at the temple spawn height (UE y), got Unity " + spawnFeet);
            yield return AdvanceFrames(3);
            AssertSheetDraws("player underground at the temple spawn");
            AssertRayMissesSheet(spawnFeet,
                "downward ray from the temple spawn must pass through the hidden cave hole (no collision on hidden quads)");

            // --- Village street: same sheet, visible quad. Ray must land on the sheet.
            Vector3 streetFeet = StreetGroundPoint();
            TeleportPlayer(streetFeet);
            yield return AdvanceFrames(3);
            AssertSheetDraws("player on the village street");
            Vector3 streetHit = AssertRayHitsSheet(streetFeet,
                "downward ray on the village street must hit the 20_18 ground sheet");
            Assert.AreEqual(streetFeet.y, streetHit.y, 1.5f,
                "street ray must land on sheet height, hit=" + streetHit + " expectedY=" + streetFeet.y);
            Assert.Less(Mathf.Abs(streetHit.x - streetFeet.x), 0.01f, "street ray drifted in X");
            Assert.Less(Mathf.Abs(streetHit.z - streetFeet.z), 0.01f, "street ray drifted in Z");

            // --- Back underground: the sheet must still collide nowhere over the hole,
            // and must still render (retail hides quads in the mesh, never the whole sheet).
            Vector3 templeFeet = VectorUtils.ConvertPosToUnity(TempleSpawnUe);
            TeleportPlayer(templeFeet);
            yield return AdvanceFrames(3);
            AssertSheetDraws("player back underground at the temple spawn");
        AssertRayMissesSheet(templeFeet,
            "downward ray from the temple spawn must keep passing through the hidden cave hole");
        yield return TeardownProductionWorld();
    }

    IEnumerator BootProductionWorld(Vector3 spawnUe)
    {
        for (int i = 0; i < ScenesToUnload.Length; i++)
        {
            Scene s = SceneManager.GetSceneByName(ScenesToUnload[i]);
            if (s.IsValid() && s.isLoaded)
            {
                yield return SceneManager.UnloadSceneAsync(s);
            }
        }

        // Single mode, like the player build where Menu is the startup scene and
        // therefore the active scene. Loaded additively, Menu is not active, so
        // GameManager.Start -> SceneLoader.LoadMenu sees a non-Menu active scene
        // and SwitchScene reloads Menu in single mode (20-40 s in CI) before the
        // lobby loads. Menu carries the Game prefab, so that is the production boot.
        var menu = SceneManager.LoadSceneAsync(MenuScene, LoadSceneMode.Single);
        while (menu != null && !menu.isDone)
            yield return null;
        Scene menuScene = SceneManager.GetSceneByName(MenuScene);
        Assert.IsTrue(menuScene.IsValid() && menuScene.isLoaded, "Menu scene did not load");
        // A single-mode load already makes Menu the active scene.
        if (SceneManager.GetActiveScene() != menuScene)
        {
            Assert.IsTrue(SceneManager.SetActiveScene(menuScene),
                "could not make the Menu scene active before the production Game prefab boots");
        }
        Assert.AreEqual(MenuScene, SceneManager.GetActiveScene().name,
            "Menu must be the active scene before GameManager.Start, otherwise LoadMenu reloads it");

        // Production boot: instantiate the Game prefab (GameManager +
        // SceneLoader, DontDestroyOnLoad). GameManager.Awake raises
        // AppLifetimeScope, which registers ISceneLoader / IZoneTransport /
        // ITableInitializer; SceneLoader registration finds the loader on
        // this same prefab root. The GameManager.Start table load may not
        // have ticked before LoadSWMap in the test player loop, so the
        // Tables are loaded once, by GameManager.Start.
        LoginPresentationGate.Reset();
        GameObject gamePrefab = Resources.Load<GameObject>("Prefab/Game");
        Assert.IsNotNull(gamePrefab, "production Game prefab missing at Resources/Prefab/Game");
        _gameRoot = UnityEngine.Object.Instantiate(gamePrefab);
        float bootDeadline = Time.realtimeSinceStartup + 60f;
        while (Time.realtimeSinceStartup < bootDeadline)
        {
            if (AppContainers.HasContainer)
            {
                _transport = AppContainers.Resolve<IZoneTransport>();
                if (_transport != null)
                    break;
            }
            yield return null;
        }
        Assert.IsNotNull(_transport,
            "AppLifetimeScope did not publish IZoneTransport — production boot incomplete");

        // GameManager.Start frames table load across frames (#2762). Wait for the
        // deferred world phase before LoadSWMap, which needs full caches.
        float tableDeadline = Time.realtimeSinceStartup + 300f;
        while (!LoginPresentationGate.IsWorldPhaseSettled && Time.realtimeSinceStartup < tableDeadline)
            yield return null;
        Assert.IsFalse(LoginPresentationGate.HasStartupFailed,
            "production boot must not record a startup failure");
        Assert.IsTrue(LoginPresentationGate.IsWorldReady,
            "production boot did not finish deferred world table load");
        ConfigurePlayerInfo(spawnUe);

        ISceneLoader loader = AppContainers.Resolve<ISceneLoader>();
        Assert.IsNotNull(loader, "ISceneLoader from AppLifetimeScope missing");
        loader.LoadSWMap();

        float deadline = Time.realtimeSinceStartup + 120f;
        while (Time.realtimeSinceStartup < deadline)
        {
            if (_playerTransform == null)
                TryResolvePlayer();
            if (_sheetRenderer == null)
                TryBindSheet();
            if (_playerTransform != null && _sheetRenderer != null && _sheetCollider != null)
                yield break;
            yield return null;
        }

        Assert.Fail("production LoadSWMap did not deliver tile " + Tile
            + " and a spawned local player within 120s (player="
            + (_playerTransform != null ? _playerTransform.name : "null")
            + ", sheetRenderer=" + (_sheetRenderer != null ? "bound" : "missing") + ")");
    }

    IEnumerator TeardownProductionWorld()
    {
        _sheetRenderer = null;
        _sheetCollider = null;
        _sourceMesh = null;
        _playerTransform = null;
        _playerController = null;
        _transport = null;

        // The Game prefab instance is DontDestroyOnLoad; AppLifetimeScope.
        // OnDestroy unbinds ZoneCommands when its host object dies. Resolve
        // live roots through the scene instead of holding ACS types.
        for (int i = SceneManager.sceneCount - 1; i >= 0; i--)
        {
            Scene s = SceneManager.GetSceneAt(i);
            if (s.IsValid() && s.isLoaded && s.name != null)
            {
                AsyncOperation op = SceneManager.UnloadSceneAsync(s);
                while (op != null && !op.isDone)
                    yield return null;
            }
        }
        if (_gameRoot != null)
        {
            UnityEngine.Object.Destroy(_gameRoot);
            _gameRoot = null;
            yield return null;
        }
        yield return null;
    }

    void ConfigurePlayerInfo(Vector3 spawnUe)
    {
        var identity = new EntityIdentity();
        identity.SetL2jPos(spawnUe.x, spawnUe.y, spawnUe.z);
        identity.Id = PlayerProbeId;
        identity.Name = "DarkElfSheetProbe";
        identity.EntityType = EntityType.Player;
        identity.PlayerClass = (int)ClassId.DARK_FIGHTER;

        var appearance = new PlayerAppearance
        {
            Race = (int)CharacterRace.DarkElf,
            Sex = 1,
            BaseClass = (int)BaseClass.Fighter,
            Running = true
        };

        IZoneTransport transport = AppContainers.Resolve<IZoneTransport>();
        transport.PlayerInfo = new PlayerInfoInterlude
        {
            Identity = identity,
            Status = new PlayerStatus(),
            Stats = new PlayerStats(),
            Appearance = appearance
        };
        _transport = transport;
    }

    static T ResolveGame<T>() where T : class
    {
        Assert.IsTrue(AppContainers.GameContainer != null,
            "Game scope container missing — GameLifetimeScope did not raise");
        object resolved = AppContainers.GameContainer.Resolve(typeof(T), null);
        Assert.IsInstanceOf<T>(resolved, "Game scope did not register " + typeof(T).Name);
        return (T)resolved;
    }

    static ILocalPlayerSlot ResolveLocalPlayerSlot()
    {
        return ResolveGame<ILocalPlayerSlot>();
    }

    void TryResolvePlayer()
    {
        if (AppContainers.GameContainer == null)
            return;
        ILocalPlayerSlot slot = ResolveGame<ILocalPlayerSlot>();
        if (slot == null || !slot.TryGetPosition(out Vector3 pos))
            return;
        IWorldEntityLookup lookup = ResolveGame<IWorldEntityLookup>();
        if (lookup == null)
        {
            // Fall back to the character controller the world spawns for the
            // local player: same body, never a hand-built scene object.
            CharacterController cc = UnityEngine.Object.FindFirstObjectByType<CharacterController>(FindObjectsInactive.Include);
            if (cc != null && Vector3.Distance(cc.transform.position, pos) < 0.01f)
            {
                _playerTransform = cc.transform;
                _playerController = cc;
            }
            return;
        }
        Transform player = lookup.FindTransformNoLock(PlayerProbeId);
        if (player == null && slot.TryGetName(out string name) && !string.IsNullOrEmpty(name))
        {
            GameObject go = GameObject.Find(name);
            if (go != null)
                player = go.transform;
        }
        if (player != null)
        {
            _playerTransform = player;
            _playerController = player.GetComponent<CharacterController>();
        }
    }

    void TeleportPlayer(Vector3 feet)
    {
        Assert.IsNotNull(_playerTransform, "player transform missing before teleport");
        if (_playerController != null)
        {
            _playerController.enabled = false;
            _playerTransform.position = feet;
            _playerController.enabled = true;
        }
        else
        {
            _playerTransform.position = feet;
        }
    }

    void TryBindSheet()
    {
        MeshRenderer[] renderers = UnityEngine.Object.FindObjectsByType<MeshRenderer>(
            FindObjectsInactive.Include, FindObjectsSortMode.None);
        for (int i = 0; i < renderers.Length; i++)
        {
            MeshRenderer r = renderers[i];
            if (r == null || r.gameObject.scene.name != GameScene)
                continue;
            MeshFilter filter = r.GetComponent<MeshFilter>();
            Mesh mesh = filter != null ? filter.sharedMesh : null;
            if (r.gameObject.name == Tile || (mesh != null && mesh.name == Tile + "_Mesh"))
            {
                _sheetRenderer = r;
                _sheetCollider = r.GetComponent<MeshCollider>();
                _sourceMesh = mesh;
                Transform root = r.transform.root;
                _gameRoot = root != null ? root.gameObject : r.gameObject;
                return;
            }
        }
    }

    void AssertSheetBound(string phase)
    {
        Assert.IsNotNull(_sheetRenderer, phase + ": " + Tile + " sheet renderer not bound");
        Assert.IsNotNull(_sheetCollider, phase + ": " + Tile + " sheet MeshCollider missing (production tile must carry collision)");
        Assert.IsTrue(_sheetCollider.enabled, phase + ": sheet collider disabled");
        _sourceMesh = _sheetCollider.sharedMesh;
        Assert.IsNotNull(_sourceMesh, phase + ": sheet collider has no shared mesh");
    }

    void AssertSheetDraws(string phase)
    {
        Assert.IsNotNull(_sheetRenderer, phase + ": sheet renderer missing");
        Assert.IsTrue(_sheetRenderer.enabled, phase + ": sheet renderer disabled");
        Assert.IsFalse(_sheetRenderer.forceRenderingOff, phase + ": sheet forceRenderingOff is set");
        Assert.IsTrue(_sheetCollider.enabled, phase + ": sheet collider disabled");
        Assert.AreSame(_sourceMesh, _sheetCollider.sharedMesh,
            phase + ": sheet collider mesh was swapped at runtime");
    }

    Vector3 StreetGroundPoint()
    {
        // Street quad is visible in the bitmap; take sheet height from a vertical
        // cast against the sheet collider itself, then stand the player there.
        Vector3 origin = new Vector3(StreetUnityXz.x, 300f, StreetUnityXz.y);
        Ray ray = new Ray(origin, Vector3.down);
        Assert.IsTrue(_sheetCollider.Raycast(ray, out RaycastHit hit, 600f),
            "street cast from above must hit the sheet before the player is placed");
        Assert.AreSame(_sheetCollider, hit.collider, "street cast hit a different collider");
        return hit.point;
    }

    void AssertRayMissesSheet(Vector3 feet, string message)
    {
        Ray ray = new Ray(feet + Vector3.up * 2f, Vector3.down);
        bool hitSheet = _sheetCollider.Raycast(ray, out RaycastHit hit, 400f);
        Assert.IsFalse(hitSheet,
            message + " (feet=" + feet + ", unexpected hit=" + (hitSheet ? hit.point.ToString() : "-") + ")");
    }

    Vector3 AssertRayHitsSheet(Vector3 feet, string message)
    {
        Ray ray = new Ray(feet + Vector3.up * 2f, Vector3.down);
        bool hitSheet = _sheetCollider.Raycast(ray, out RaycastHit hit, 400f);
        Assert.IsTrue(hitSheet, message + " (feet=" + feet + ")");
        Assert.AreSame(_sheetCollider, hit.collider, message + " (wrong collider)");
        return hit.point;
    }

    static IEnumerator AdvanceFrames(int frames)
    {
        for (int i = 0; i < frames; i++)
            yield return null;
    }
}
