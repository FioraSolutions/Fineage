using UnityEngine;

public partial class EntityIdentity
{
    [SerializeField] private EntityType _entityType;
    [SerializeField] private int _id;
    [SerializeField] private string _name;
    [SerializeField] private string _title;
    [SerializeField] private string _titleColor = "9CE8A9FF";
    [SerializeField] private int _resetTick = 0;

    [Header("Npc")]
    [SerializeField] private int _npcId;
    [SerializeField] private string _npcClass;

    [Header("Player")]
    [SerializeField] private int _playerClass;

    [Header("Transform")]
    [SerializeField] private Vector3 _position = new Vector3(4724, -68, -1731);
    [SerializeField] private Quaternion _heading;

    /// <summary>
    /// Last server-authored Unity position. Visual snaps must not overwrite this;
    /// retries and gravity use its Y as the grounding authority.
    /// </summary>
    Vector3 _serverPosition;
    bool _hasServerPosition;

    private float _origHeading;
    private int _clanId;
    private int _clanCrestId;
    private int _allyCrestId;

    [SerializeField] private bool _owned = false;
    private bool _isHideHpBar = false;
    public bool IsRunning { get; set; }
    /// <summary>PetInfo summon byte. 2 means the pet just appeared.</summary>
    public byte SummonState { get; set; }
    /// <summary>
    /// Owner object id from the spawn tail (Mobius NpcInfo Summon / CharInfo). 0 for a plain NPC or a peer's
    /// summon; <see cref="Owned"/> is the "mine" flag derived from it.
    /// </summary>
    public int SummonOwnerObjectId { get; set; }
    public EntityType EntityType { get => _entityType; set => _entityType = value; }
    public int Id { get => _id; set => _id = value; }

    public int ClanId { get => _clanId; set => _clanId = value; }
    public int ClanCrestId { get => _clanCrestId; set => _clanCrestId = value; }
    public int AllyCrestId { get => _allyCrestId; set => _allyCrestId = value; }
    public int NpcId { get => _npcId; set => _npcId = value; }
    public string NpcClass { get => _npcClass; set => _npcClass = value; }
    public string Name { get => _name; set => _name = value; }
    public string Title { get => _title; set => _title = value; }
    public string TitleColor { get => _titleColor; set => _titleColor = value; }
    public Vector3 Position { get => _position; set => _position = value; }
    public Vector3 ServerPosition => _hasServerPosition ? _serverPosition : _position;

    public void RememberServerPosition()
    {
        if (_hasServerPosition)
            return;
        _serverPosition = _position;
        _hasServerPosition = true;
    }

    public void SetServerPosition(Vector3 unityPos)
    {
        _serverPosition = unityPos;
        _hasServerPosition = true;
    }
    public Quaternion Heading { get => _heading; set => _heading = value; }

    public float OrigHeading { get => _origHeading; set => _origHeading = value; }

    public bool Owned { get => _owned; set => _owned = value; }
    public int PlayerClass { get => _playerClass; set => _playerClass = value; }
    public int ResetTick { get => _resetTick; set => _resetTick = value; }

    public bool IsHideHpBar { get => _isHideHpBar; }









}
