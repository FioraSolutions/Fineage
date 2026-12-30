using System;
using System.Collections.Generic;
using System.Globalization;
using System.Reflection;
using Fineage.Net.Contract;
using NUnit.Framework;
using UnityEngine;

/// <summary>
/// Step 2 of #2223: real <see cref="NetCodec.DecodeAbnormalStatusUpdate"/> bytes from Fineage-Backend#1560
/// through DTO mapping, abnormal catalog resolution, <see cref="EntityAbnormalVisuals"/>, movement block,
/// rooted attack allowance, and late AOI peer replay.
/// </summary>
public sealed class DebuffAbnormalWire2223EditModeTests
{
    const int PeerObjectId = 2223991;
    const int LocalObjectId = 2223992;
    const int AttackTargetId = 2223993;
    const BindingFlags Priv = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Static;

    readonly List<UnityEngine.Object> _cleanup = new List<UnityEngine.Object>();

    PacketApplyQueue _previousQueue;
    StatusApplyService _previousStatus;
    StatusApplyService _statusApply;
    World _previousWorld;
    PlayerEntity _previousLocalPlayer;
    PlayerController _previousPlayer;
    PlayerStateMachine _previousMachine;
    TargetManager _previousTargets;
    IZoneTransport _previousTransport;
    World _previousLocatorWorld;

    [TearDown]
    public void TearDown()
    {
        for (int i = _cleanup.Count - 1; i >= 0; i--)
        {
            if (_cleanup[i] != null)
                UnityEngine.Object.DestroyImmediate(_cleanup[i]);
        }
        _cleanup.Clear();

        QueueApplyIncomingPacketServices.Bind(applyQueue: _previousQueue);
        ApplyServices.Bind(status: _previousStatus);
        _statusApply = null;
        NetworkingPacketServices.Bind(world: _previousWorld);
        DomainPacketServices.Bind(localPlayer: _previousLocalPlayer);
        ControllerPacketServices.Bind(player: _previousPlayer);
        typeof(PlayerStatePacketServices).GetField("_playerState", Priv)?.SetValue(null, _previousMachine);
        ControllerPacketServices.Bind(targets: _previousTargets);
        ZoneCommands.Bind(_previousTransport);
        RestoreLocatorGameWorld();
        ApplyServices.Reset();
    }

    public static IEnumerable<GoldenDebuffRow> GoldenRows() => GoldenDebuffRow.All;

    [TestCaseSource(nameof(GoldenRows))]
    public void Wire_decode_through_dto_resolves_expected_ave_flag(GoldenDebuffRow row)
    {
        AbnormalStatusUpdateDto dto = DecodeWireDto(row.PeerHex);
        AbnormalAveFlags flags = AbnormalVisualCatalog.ResolveFlags(dto.ListEffect);
        Assert.AreEqual(row.ExpectedFlag, flags & row.ExpectedFlag,
            row.Label + " must map to " + row.ExpectedFlag);
    }

    [TestCaseSource(nameof(GoldenRows))]
    public void Wire_decode_through_entity_abnormal_visuals_matches_prefab_policy(GoldenDebuffRow row)
    {
        GameObject pawn = Track(new GameObject("debuff-" + row.SkillId));
        Entity entity = pawn.AddComponent<Entity>();
        if (row.ExpectedFlag == AbnormalAveFlags.FleshStone)
        {
            GameObject body = GameObject.CreatePrimitive(PrimitiveType.Cube);
            body.transform.SetParent(pawn.transform, false);
            Shader shader = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            body.GetComponent<MeshRenderer>().sharedMaterial = new Material(shader);
        }
        else if (row.RequiresEffectBoneAlias)
        {
            var head = new GameObject("Bip01 Head");
            head.transform.SetParent(pawn.transform, false);
        }

        AbnormalStatusUpdateDto dto = DecodeWireDto(row.PeerHex);
        entity.ReplaceTargetEffects(dto.ListEffect);
        EntityAbnormalVisuals visuals = pawn.GetComponent<EntityAbnormalVisuals>();
        Assert.IsNotNull(visuals, row.Label);

        Assert.AreEqual(row.ExpectedFlag, visuals.ActiveFlags & row.ExpectedFlag, row.Label + " ActiveFlags");

        switch (row.VisualKind)
        {
            case DebuffVisualExpectation.ActiveLoopPrefab:
                Assert.IsTrue(visuals.TryGetActiveFx(row.ExpectedFlag, out GameObject fx), row.Label + " prefab");
                Assert.IsNotNull(fx);
                break;
            case DebuffVisualExpectation.PeriodicBurstPrefab:
                Assert.IsTrue(visuals.TryGetActiveFx(row.ExpectedFlag, out _), row.Label + " periodic prefab");
                break;
            case DebuffVisualExpectation.MaterialTintAndFreeze:
                Assert.IsTrue(visuals.IsAnimFrozen, row.Label + " freeze");
                Assert.IsTrue(visuals.IsTinted, row.Label + " stone tint");
                Assert.IsFalse(visuals.TryGetActiveFx(row.ExpectedFlag, out _), row.Label + " has no AVE prefab");
                break;
            case DebuffVisualExpectation.NoPersistentAveDocumentedGap:
                Assert.IsFalse(visuals.TryGetActiveFx(row.ExpectedFlag, out _), row.Label + ": Interlude has no persistent AVE prefab");
                Assert.AreEqual(0, visuals.ActiveFxCount, row.Label + " ActiveFxCount");
                break;
        }
    }

    [Test]
    public void Sleep_from_real_wire_blocks_local_movement_but_not_after_clear()
    {
        SetupLocalPlayerMovementHarness();
        PlayerEntity local = DomainPacketServices.LocalPlayer;
        Assert.IsNotNull(local);

        ApplySelfAbnormalWire(GoldenDebuffRow.BySkillId(1069).PeerHex);
        Assert.IsTrue(LocalMovementReconcile.IsLocalPlayerMovementBlocked());
        AssertSleepEffectActive(local, expectedActive: true);

        PredictClick(new Vector3(20f, 0f, 0f));
        Assert.IsFalse(ControllerPacketServices.Player.RunningToDestination);

        ApplySelfAbnormalWire(GoldenDebuffRow.ClearedAbnormalHex);
        Assert.IsFalse(LocalMovementReconcile.IsLocalPlayerMovementBlocked());
        AssertSleepEffectActive(local, expectedActive: false);

        PredictClick(new Vector3(20f, 0f, 0f));
        Assert.IsTrue(ControllerPacketServices.Player.RunningToDestination,
            "after cleared AbnormalStatusUpdate wire, click prediction must resume locomotion");
    }

    [Test]
    public void Sleep_from_real_wire_stays_blocked_without_cleared_abnormal_wire()
    {
        SetupLocalPlayerMovementHarness();
        ApplySelfAbnormalWire(GoldenDebuffRow.BySkillId(1069).PeerHex);
        Assert.IsTrue(LocalMovementReconcile.IsLocalPlayerMovementBlocked());

        PredictClick(new Vector3(20f, 0f, 0f));
        Assert.IsFalse(ControllerPacketServices.Player.RunningToDestination,
            "guard: omitting cleared abnormal wire must keep sleep movement block");
    }

    [Test]
    public void Root_from_real_wire_blocks_movement_but_attack_request_still_sends()
    {
        SetupLocalPlayerMovementHarness();
        var transport = new RecordingZoneTransport();
        ZoneCommands.Bind(transport);

        ApplySelfAbnormalWire(GoldenDebuffRow.BySkillId(1201).PeerHex);
        Assert.IsTrue(LocalMovementReconcile.IsLocalPlayerMovementBlocked());

        PredictClick(new Vector3(20f, 0f, 0f));
        Assert.IsFalse(ControllerPacketServices.Player.RunningToDestination);

        GameObject mob = SpawnAttackableMonster(AttackTargetId);
        var attack = new AttackAction();
        attack.Bind(ControllerPacketServices.Targets);
        ControllerPacketServices.Targets.SetTarget(new ObjectData(mob), "#ffffff");
        attack.UseAction(wireForceAttack: false);

        Assert.AreEqual(1, transport.Commands.Count);
        Assert.IsInstanceOf<ClickActionCommand>(transport.Commands[0]);
    }

    [Test]
    public void Observer_peer_abnormal_before_spawn_replays_on_flush_with_active_visual()
    {
        GoldenDebuffRow row = GoldenDebuffRow.BySkillId(1069);
        AbnormalStatusUpdateDto dto = DecodeWireDto(row.PeerHex);
        dto.ObjectId = PeerObjectId;

        SaveLocatorGameWorld();
        var status = new StatusApplyService(new NullLateBound<BufferPanel>());
        ApplyServices.Bind(status: status);
        QueueApplyIncomingPacketServices.Bind(applyQueue: new PacketApplyQueue(new InlinePump()));

        var registry = new WorldEntityRegistry<Entity>();
        var worldGo = Track(new GameObject("aoi-world"));
        World world = worldGo.AddComponent<World>();
        InjectWorldEntities(world, registry);

        status.ApplyPeerAbnormalStatusUpdate(dto);
        AssertPendingPeerCount(status, 1);

        GameObject peerGo = Track(new GameObject("aoi-peer"));
        var peer = peerGo.AddComponent<UserEntity>();
        peer.Identity = new EntityIdentity { Id = PeerObjectId };
        var head = new GameObject("Bip01 Head");
        head.transform.SetParent(peerGo.transform, false);

        registry.TryRegisterUser(PeerObjectId, peer);
        LocatorApplyIncomingPacketServices.Bind(gameWorld: world);
        AbnormalStatusUpdateApplyIncomingPacketServices.FlushPendingPeerAbnormals(PeerObjectId);

        EntityAbnormalVisuals visuals = peerGo.GetComponent<EntityAbnormalVisuals>();
        Assert.IsNotNull(visuals);
        Assert.IsTrue(visuals.TryGetActiveFx(AbnormalAveFlags.Sleep, out _), "late AOI observer must see sleep AVE");
        AssertPendingPeerCount(status, 0);
    }

    void ApplySelfAbnormalWire(string hex)
    {
        AbnormalStatusUpdateDto dto = DecodeWireDto(hex);
        dto.ObjectId = LocalObjectId;
        Assert.IsNotNull(_statusApply, "movement harness must bind StatusApplyService for wire apply");
        _statusApply.ApplyAbnormalStatusUpdate(dto);
    }

    static void AssertSleepEffectActive(PlayerEntity local, bool expectedActive)
    {
        bool hasSleepRow = false;
        for (int i = 0; i < local.TargetEffects.Count; i++)
        {
            EffectHolder row = local.TargetEffects[i];
            if (row.Id == 1069 || row.Slot == "SLEEP")
                hasSleepRow = true;
        }

        Assert.AreEqual(expectedActive, hasSleepRow, "sleep row on DomainPacketServices.LocalPlayer.TargetEffects");

        AbnormalAveFlags flags = AbnormalVisualCatalog.ResolveFlags(
            local.AbnormalEffectMask,
            local.SpecialAbnormalEffectMask,
            local.TargetEffects,
            out _,
            out _);
        Assert.AreEqual(expectedActive, (flags & AbnormalAveFlags.Sleep) != 0, "sleep resolved AVE flag");

        EntityAbnormalVisuals visuals = local.GetComponent<EntityAbnormalVisuals>();
        if (expectedActive)
        {
            Assert.IsNotNull(visuals, "sleep AVE component");
            Assert.IsTrue(visuals.TryGetActiveFx(AbnormalAveFlags.Sleep, out _), "active sleep prefab");
        }
        else if (visuals != null)
            Assert.IsFalse(visuals.TryGetActiveFx(AbnormalAveFlags.Sleep, out _), "sleep prefab must be gone after clear wire");
    }

    void SetupLocalPlayerMovementHarness()
    {
        _previousQueue = (PacketApplyQueue)typeof(QueueApplyIncomingPacketServices)
            .GetField("_applyQueue", Priv)?.GetValue(null);
        _previousStatus = ApplyServices.Status;
        _previousWorld = NetworkingPacketServices.GameWorld;
        _previousLocalPlayer = DomainPacketServices.LocalPlayer;
        _previousPlayer = ControllerPacketServices.Player;
        _previousMachine = PlayerStatePacketServices.PlayerState;
        _previousTargets = ControllerPacketServices.Targets;
        _previousTransport = ZoneCommands.Transport;
        ConnectionHealth.ResetForTests();

        QueueApplyIncomingPacketServices.Bind(applyQueue: new PacketApplyQueue(new InlinePump()));
        _statusApply = new StatusApplyService(new NullLateBound<BufferPanel>());
        ApplyServices.Bind(status: _statusApply);

        var machineGo = Track(new GameObject("move-machine"));
        var machine = machineGo.AddComponent<PlayerStateMachine>();
        typeof(PlayerStateMachine).GetMethod("Awake", Priv)?.Invoke(machine, null);
        machine.ChangeState(PlayerState.IDLE);
        typeof(PlayerStatePacketServices).GetField("_playerState", Priv)?.SetValue(null, machine);

        var pawnGo = Track(new GameObject("local-pawn"));
        pawnGo.AddComponent<CharacterController>();
        var head = new GameObject("Bip01 Head");
        head.transform.SetParent(pawnGo.transform, false);
        var playerEntity = pawnGo.AddComponent<PlayerEntity>();
        playerEntity.Identity = new EntityIdentity { Id = LocalObjectId };
        DomainPacketServices.Bind(localPlayer: playerEntity);

        var pawn = pawnGo.AddComponent<PlayerController>();
        typeof(PlayerController).GetField("_intention", Priv)?.SetValue(pawn, new PlayerIntentionSlot());
        typeof(PlayerController).GetField("_placement", Priv)?.SetValue(pawn, new WorldPlacementAdapter());
        typeof(PlayerController).GetField("_spawned", Priv)?.SetValue(pawn, new SpawnedEntityCatalog(new WorldEntityRegistry<Entity>()));
        pawn.Initialize();
        ControllerPacketServices.Bind(player: pawn);

        var clickGo = Track(new GameObject("clicks"));
        clickGo.AddComponent<ClickManager>();

        var targetsGo = Track(new GameObject("targets"));
        ControllerPacketServices.Bind(targets: targetsGo.AddComponent<TargetManager>());
    }

    void PredictClick(Vector3 destination)
    {
        MethodInfo predict = typeof(ClickManager).GetMethod("PredictLocalMoveTo", Priv);
        Assert.IsNotNull(predict);
        predict.Invoke(UnityEngine.Object.FindObjectOfType<ClickManager>(), new object[] { destination });
    }

    GameObject SpawnAttackableMonster(int objectId)
    {
        var go = Track(new GameObject("mob-" + objectId));
        var mob = go.AddComponent<MonsterEntity>();
        mob.Identity = new EntityIdentity { Id = objectId };
        mob.Status = new Status();
        mob.Status.SetHp(100);
        return go;
    }

    /// <summary>Decode contiguous hex (no spaces) like other EditMode terrain fixtures — not <c>Convert.FromHexString</c> (unavailable on Unity's runtime).</summary>
    static byte[] WireHexToBytes(string hex)
    {
        if (hex == null || (hex.Length & 1) != 0)
            throw new ArgumentException("wire hex payload must have even length", nameof(hex));

        var bytes = new byte[hex.Length / 2];
        for (int i = 0; i < bytes.Length; i++)
        {
            bytes[i] = byte.Parse(
                hex.Substring(i * 2, 2),
                NumberStyles.HexNumber,
                CultureInfo.InvariantCulture);
        }

        return bytes;
    }

    static AbnormalStatusUpdateDto DecodeWireDto(string hex)
    {
        byte[] payload = WireHexToBytes(hex);
        AbnormalStatusUpdateNetMsg msg = NetCodec.DecodeAbnormalStatusUpdate(payload);
        var effects = new NetAbnormalEffect[msg.Effects.Length];
        for (int i = 0; i < effects.Length; i++)
        {
            AbnormalEffectNet e = msg.Effects[i] ?? new AbnormalEffectNet();
            effects[i] = new NetAbnormalEffect
            {
                Id = e.Id,
                Value = e.Value,
                DurationSeconds = e.DurationSeconds,
                Slot = e.Slot,
                Visual = e.Visual,
            };
        }

        return AbnormalStatusUpdateDto.FromZoneEffects(msg.ObjectId, effects);
    }

    static void InjectWorldEntities(World world, WorldEntityRegistry<Entity> entities)
    {
        typeof(World).GetField("_entities", Priv)?.SetValue(world, entities);
    }

    void SaveLocatorGameWorld()
    {
        _previousLocatorWorld = (World)typeof(LocatorApplyIncomingPacketServices)
            .GetField("_gameWorld", Priv)?.GetValue(null);
    }

    void RestoreLocatorGameWorld()
    {
        typeof(LocatorApplyIncomingPacketServices).GetField("_gameWorld", Priv)
            ?.SetValue(null, _previousLocatorWorld);
    }

    static void AssertPendingPeerCount(StatusApplyService status, int expected)
    {
        var field = typeof(StatusApplyService).GetField("_pendingPeers", Priv);
        Assert.IsNotNull(field);
        var dict = field.GetValue(status) as Dictionary<int, AbnormalStatusUpdateDto>;
        Assert.IsNotNull(dict);
        Assert.AreEqual(expected, dict.Count);
    }

    GameObject Track(GameObject go)
    {
        _cleanup.Add(go);
        return go;
    }

    sealed class InlinePump : IMainThreadApplyPump
    {
        public void QueueOnMainThread(Action action) => action();
    }

    sealed class NullLateBound<T> : ILateBound<T> where T : class
    {
        public T Value => null;
    }

    sealed class RecordingZoneTransport : IZoneTransport
    {
        public readonly List<INetworkCommand> Commands = new List<INetworkCommand>();

        public bool Connected => true;
        public bool HasSession => true;
        public ZoneConnectionState ConnectionState => ZoneConnectionState.Connected;
        public int SessionObjectId => LocalObjectId;
        public bool IsZoneLobbyActive => false;
        public PlayerInfoInterlude PlayerInfo { get; set; }

#pragma warning disable 0067
        public event Action OnDisconnected;
#pragma warning restore 0067

        public void BeginSession(string account, string password) { }
        public void BeginZoneLobbyRestartToCharacterSelect() { }
        public void NotifyZoneLobbyFrontEndReady() { }
        public void CloseZoneLobbyForRelogin() { }
        public void Disconnect() { }
        public void NotifyDisconnected() { }
        public void ReleaseSessionHost() { }
        public void SendMove(Vector3 fromUnity, Vector3 toUnity) { }

        public bool TrySendGameCommand(INetworkCommand command)
        {
            if (command == null)
                return false;
            Commands.Add(command);
            return true;
        }
    }

    public enum DebuffVisualExpectation
    {
        ActiveLoopPrefab,
        PeriodicBurstPrefab,
        MaterialTintAndFreeze,
        NoPersistentAveDocumentedGap,
    }

    public sealed class GoldenDebuffRow
    {
        public int SkillId { get; }
        public string Label { get; }
        public string PeerHex { get; }
        public AbnormalAveFlags ExpectedFlag { get; }
        public DebuffVisualExpectation VisualKind { get; }
        public bool RequiresEffectBoneAlias { get; }

        GoldenDebuffRow(
            int skillId,
            string label,
            string peerHex,
            AbnormalAveFlags expectedFlag,
            DebuffVisualExpectation visualKind,
            bool requiresEffectBoneAlias)
        {
            SkillId = skillId;
            Label = label;
            PeerHex = peerHex;
            ExpectedFlag = expectedFlag;
            VisualKind = visualKind;
            RequiresEffectBoneAlias = requiresEffectBoneAlias;
        }

        public static readonly GoldenDebuffRow[] All =
        {
            new GoldenDebuffRow(92, "Stun",
                "01000000010000005C000000010000007800000004005354554E04005354554E",
                AbnormalAveFlags.Stun, DebuffVisualExpectation.ActiveLoopPrefab, true),
            new GoldenDebuffRow(1064, "Silence",
                "0100000001000000280400000100000078000000070053494C454E4345070053494C454E4345",
                AbnormalAveFlags.Silence, DebuffVisualExpectation.ActiveLoopPrefab, true),
            new GoldenDebuffRow(1069, "Sleep",
                "01000000010000002D04000001000000780000000500534C4545500500534C454550",
                AbnormalAveFlags.Sleep, DebuffVisualExpectation.ActiveLoopPrefab, true),
            new GoldenDebuffRow(1092, "Fear (TURN_FLEE)",
                "010000000100000044040000010000007800000009005455524E5F464C454509005455524E5F464C4545",
                AbnormalAveFlags.TurnFlee, DebuffVisualExpectation.NoPersistentAveDocumentedGap, false),
            new GoldenDebuffRow(1168, "Poison (DOT_POISON)",
                "01000000010000009004000001000000780000000600504F49534F4E0A00444F545F504F49534F4E",
                AbnormalAveFlags.DotPoison, DebuffVisualExpectation.PeriodicBurstPrefab, true),
            new GoldenDebuffRow(1170, "Paralysis (FLESH_STONE)",
                "01000000010000009204000001000000780000000800504152414C595A450B00464C4553485F53544F4E45",
                AbnormalAveFlags.FleshStone, DebuffVisualExpectation.MaterialTintAndFreeze, false),
            new GoldenDebuffRow(1201, "Root (ROOT_MAGICALLY)",
                "0100000001000000B104000001000000780000000E00524F4F545F4D41474943414C4C590400524F4F54",
                AbnormalAveFlags.Root, DebuffVisualExpectation.ActiveLoopPrefab, false),
        };

        public static GoldenDebuffRow BySkillId(int skillId)
        {
            for (int i = 0; i < All.Length; i++)
            {
                if (All[i].SkillId == skillId)
                    return All[i];
            }

            throw new ArgumentOutOfRangeException(nameof(skillId));
        }

        /// <summary>
        /// Golden cleared row from <c>debuff-abnormal-wire-reference.json</c> (zero-effect full abnormal snapshot).
        /// </summary>
        public const string ClearedAbnormalHex = "0100000000000000";
    }
}