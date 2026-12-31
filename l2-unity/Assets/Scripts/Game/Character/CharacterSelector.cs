using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using VContainer;
using Object = UnityEngine.Object;

public partial class CharacterSelector : MonoBehaviour
{
    [SerializeField] private int _selectedCharacterSlot;
    [SerializeField] private CharSelectionInfoPackage _selectedCharacter;
    [SerializeField] private CharSelectInfoPackage _selectedCharacterInterlude;
    [SerializeField] private List<CharSelectionInfoPackage> _characters;
    [SerializeField] private List<CharSelectInfoPackage> _charactersInterlude;
    private List<LobbyCharacter> _lobbyCharacters;
    private bool _lobbyMode;
    private int _selectedLobbyIndex = -1;
    [SerializeField] private LayerMask _characterMask;
    [SerializeField] private Camera _charSelectCamera;
    private Dictionary<int, float> dict;
    private GameObject _container;
    private List<Logongrp> _pawnData;
    private List<GameObject> _characterGameObjects;
    private readonly List<ulong> _lobbySlotFingerprints = new List<ulong>();
    private readonly VersionedWorkSession _lobbyRosterBuild = new VersionedWorkSession();
    private bool _lobbyRosterBuildActive;
    private LobbyRosterWorkHost.Handle _lobbyRosterBuildHandle;
    private LobbyRosterBatchRevealCoordinator _lobbyRosterBatchReveal;
    private bool _pendingLobbyRosterBuild;
    private int _pendingLobbyRosterBuildGeneration;
    private int _pendingLobbyRosterPreselectId;
    private int _activeLobbyRosterBuildGeneration;
    private int _activeLobbyRosterPreselectId;
    private readonly bool[] _lobbyRebuildScratch = new bool[LobbyRosterVisualRebuildPlanner.MaxLobbyPawnSlots];
    private readonly List<int> _lobbyBuildOrderScratch = new List<int>();

    [Inject] private LogongrpTable _logonGrps;

    private List<Logongrp> LogonGrps => TablePacketServices.LogonGrps.LogonGrps;

    public Camera Camera { get { return _charSelectCamera; } set { _charSelectCamera = value; } }
    public int SelectedSlot { get { return _selectedCharacterSlot; } }

    public CharSelectInfoPackage SelectedInterludeCharacter => _selectedCharacterInterlude;

    /// <summary>Spawned lobby pawns (Interlude / legacy select row).</summary>
    public IReadOnlyList<GameObject> CharacterPawns => _characterGameObjects;

    /// <summary>True while a roster pass is building hidden pawns (hall camera should stay off).</summary>
    public bool IsLobbyRosterPresentationPending() =>
        LobbyRosterPresentationPolicy.ShouldDeferCharSelectHallCamera(
            _lobbyRosterBuildActive,
            _lobbyRosterBatchReveal != null);


    private static CharacterSelector _instance;
    [System.Obsolete("Use LoginPacketServices.Characters instead")]
        public static CharacterSelector Instance { get { return _instance; } }

    void Awake() {
        if (_instance == null) {
            _instance = this;
            dict = new Dictionary<int, float>();
            App.InjectGameObject(gameObject);
            WireCharacterPacketServices();
        } else if (_instance != this) {
            Destroy(this);
        }
    }

    private void Start()
    {
        WireCharacterPacketServices();
    }

    void OnEnable()
    {
        if (!_pendingLobbyRosterBuild || !_lobbyRosterBuild.IsCurrent(_pendingLobbyRosterBuildGeneration))
            return;
        _pendingLobbyRosterBuild = false;
        StartLobbyRosterBuildCoroutine(_pendingLobbyRosterBuildGeneration, _pendingLobbyRosterPreselectId);
    }

    void OnDisable()
    {
        bool resumeBuild = _lobbyRosterBuildActive
            && _lobbyRosterBuild.IsCurrent(_activeLobbyRosterBuildGeneration);
        if (resumeBuild)
        {
            _pendingLobbyRosterBuild = true;
            _pendingLobbyRosterBuildGeneration = _activeLobbyRosterBuildGeneration;
            _pendingLobbyRosterPreselectId = _activeLobbyRosterPreselectId;
        }

        if (_lobbyRosterBuildHandle.IsValid)
            LobbyRosterWorkHost.Stop(_lobbyRosterBuildHandle);

        if (_lobbyRosterBuild.IsCurrent(_activeLobbyRosterBuildGeneration))
        {
            _lobbyRosterBuildActive = false;
            _lobbyRosterBuildHandle = default;
        }

        if (_lobbyRosterBatchReveal != null)
            ReleaseLobbyRosterBatchReveal(_lobbyRosterBatchReveal);

        LobbyCharSelectHallPresentation.ScheduleCharSelectHallWatchdogIfNeeded(
            LobbyCharSelectEntryPresentation.ActiveEntryGeneration);
    }

    void OnDestroy()
    {
        CancelLobbyRosterBuild();
    }

    private void WireCharacterPacketServices()
    {
        CharacterPacketServices.Bind();
        TablePacketServices.Bind(logonGrps: _logonGrps);
    }
}