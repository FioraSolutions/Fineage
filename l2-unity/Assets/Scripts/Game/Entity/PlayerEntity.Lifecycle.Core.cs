using System;
using UnityEngine;
using VContainer;

public partial class PlayerEntity : Entity
{
    [Inject] ILocalPlayerSlot _localPlayerSlot;

    protected override void Awake()
    {
        base.Awake();

        if (_instance == null)
        {
            _instance = this;
            RandomName = pAtkList[0];
            CountAtk = 2;

        }
        else
        {
            Destroy(this);
        }

        WireEntityPacketServices();
    }

    private void Start()
    {
        WireEntityPacketServices();
    }

    void WireEntityPacketServices()
    {
        PlayerController local = _playerController != null
            ? _playerController
            : GetComponent<PlayerController>();
        EntityPacketServices.Bind(player: local);
        DomainPacketServices.Bind(localPlayer: this);
        AbnormalStatusUpdateApplyIncomingPacketServices.FlushPendingSelfTargetEffects();
        GameEventPacketServices.Bind(localPlayer: this);
        if (_instance != this)
            return;

        if (_localPlayerSlot == null)
        {
            throw new InvalidOperationException(
                "[PlayerEntity] ILocalPlayerSlot missing — GameLifetimeScope did not register LocalPlayerSlot, so the local player was not published.");
        }

        _localPlayerSlot.Attach(this);
    }

    public override void Initialize()
    {
        base.Initialize();

        _characterAnimationAudioHandler = GetComponentInChildren<CharacterAnimationAudioHandler>();

        if (_instance == null)
        {
            _instance = this;
        }

        EquipAllArmors();

        EntityLoaded = true;
    }
}
