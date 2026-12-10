using System.Collections.Generic;
using Fineage.Net.Contract;
using UnityEngine;

/// <summary>One quest/radar target in L2 world UU.</summary>
public readonly struct QuestTarget
{
    public QuestTarget(int questId, int x, int y, int z, bool showInRadar, bool showArrow)
    {
        QuestId = questId;
        X = x;
        Y = y;
        Z = z;
        ShowInRadar = showInRadar;
        ShowArrow = showArrow;
    }

    public int QuestId { get; }
    public int X { get; }
    public int Y { get; }
    public int Z { get; }
    public bool ShowInRadar { get; }
    public bool ShowArrow { get; }

    public QuestTarget WithoutArrow() => new QuestTarget(QuestId, X, Y, Z, ShowInRadar, false);
    public bool SamePlace(int x, int y, int z) => X == x && Y == y && Z == z;
}

/// <summary>
/// The one quest target store read by the radar, the overhead arrow and the map.
/// Two retail sources, nothing else writes targets:
/// <list type="bullet">
/// <item>journal: QuestTreeWnd.UpdateTargetInfo → QuestAPI.SetQuestTargetInfo(on, showInRadar, showArrow, pos, questId)
/// (Location box + selected step; until the #2076 tree lands the tracked quest's questname step target with the Tracking box);</item>
/// <item>server: Mobius RadarControl (our QuestDirection opcode 0x0344) — UIAPI_RADAR.AddTarget / DeleteTarget list.</item>
/// </list>
/// Arrow (Engine.dll UCanvas::DrawQuestArrow 0x10544600): the journal target when it asks for the arrow, otherwise the first
/// radar target (arrow mode follows the radar target, as the tutorial's "follow the arrow" after addRadar expects).
/// Within <see cref="ArriveUu"/> (3D) the engine drops the arrow target.
/// </summary>
public static class QuestTargetService
{
    /// <summary>DrawQuestArrow: arrow target cleared when |target − pawn| ≤ 128 UU (DAT_108adda0).</summary>
    public const float ArriveUu = 128f;

    /// <summary>Radius of the CH3 radar disc in L2 UU for placing target blips.</summary>
    public const float RadarRadiusUu = 4000f;

    static QuestTarget? _journal;
    static readonly List<QuestTarget> _radar = new();

    public static QuestTarget? Journal => _journal;
    public static IReadOnlyList<QuestTarget> ServerRadarTargets => _radar;

    public static void Reset()
    {
        _journal = null;
        _radar.Clear();
    }

    /// <summary>QuestAPI.SetQuestTargetInfo; null = "off".</summary>
    public static void SetJournalTarget(QuestTarget? target) => _journal = target;

    /// <summary>
    /// Journal source until the QuestTreeWnd tree (#2076): tracked quest's current questname step target, gated by the
    /// journal's Tracking box. Steps without a world target send "off".
    /// </summary>
    public static void RefreshJournalTarget()
    {
        if (!QuestPacketServices.IsTrackingEnabled())
        {
            _journal = null;
            return;
        }

        QuestInstance quest = QuestJournalState.TrackedQuest();
        if (quest == null)
        {
            _journal = null;
            return;
        }

        QuestName row = QuestJournalResolver.ResolveStep(quest);
        if (row == null || !row.HasWorldTarget)
        {
            _journal = null;
            return;
        }

        _journal = new QuestTarget(quest.QuestID, row.QuestWorldX, row.QuestWorldY, row.QuestWorldZ, showInRadar: true, showArrow: true);
    }

    /// <summary>RadarControl: show adds the point (once), hide deletes it; hide at (0,0,0) deletes every server target.</summary>
    public static void ApplyRadarControl(QuestDirectionNetMsg msg)
    {
        if (msg == null)
            return;

        if (msg.Show)
        {
            if (msg.X == 0 && msg.Y == 0)
            {
                Debug.LogError($"[QuestTarget] RadarControl show without coordinates quest id={msg.QuestId}.");
                return;
            }

            for (int i = 0; i < _radar.Count; i++)
            {
                if (_radar[i].SamePlace(msg.X, msg.Y, msg.Z))
                    return;
            }

            _radar.Add(new QuestTarget(msg.QuestId, msg.X, msg.Y, msg.Z, showInRadar: true, showArrow: true));
            return;
        }

        if (msg.X == 0 && msg.Y == 0 && msg.Z == 0)
        {
            _radar.Clear();
            return;
        }

        _radar.RemoveAll(t => t.SamePlace(msg.X, msg.Y, msg.Z));
    }

    /// <summary>Every target the radar draws: journal (when shown in radar) then server targets.</summary>
    public static void CollectRadarTargets(List<QuestTarget> into)
    {
        into.Clear();
        if (_journal.HasValue && _journal.Value.ShowInRadar)
            into.Add(_journal.Value);
        into.AddRange(_radar);
    }

    public static bool TryArrowTarget(out QuestTarget target)
    {
        if (_journal.HasValue && _journal.Value.ShowArrow)
        {
            target = _journal.Value;
            return true;
        }

        for (int i = 0; i < _radar.Count; i++)
        {
            if (_radar[i].ShowArrow)
            {
                target = _radar[i];
                return true;
            }
        }

        target = default;
        return false;
    }

    /// <summary>First target for the map pin / map "target location" button: arrow target, else first radar target.</summary>
    public static bool TryPrimary(out QuestTarget target)
    {
        if (TryArrowTarget(out target))
            return true;
        if (_journal.HasValue)
        {
            target = _journal.Value;
            return true;
        }
        if (_radar.Count > 0)
        {
            target = _radar[0];
            return true;
        }
        target = default;
        return false;
    }

    /// <summary>DrawQuestArrow arrival: the arrow target is dropped (the radar keeps the point).</summary>
    public static void ArriveArrow(QuestTarget target)
    {
        if (_journal.HasValue && _journal.Value.SamePlace(target.X, target.Y, target.Z))
        {
            _journal = _journal.Value.WithoutArrow();
            return;
        }

        for (int i = 0; i < _radar.Count; i++)
        {
            if (_radar[i].SamePlace(target.X, target.Y, target.Z))
            {
                _radar[i] = _radar[i].WithoutArrow();
                return;
            }
        }
    }

    public static Vector3 PlayerL2()
    {
        PlayerEntity player = DomainPacketServices.LocalPlayer;
        return player == null ? Vector3.zero : VectorUtils.ConvertPosUnityToL2j(player.transform.position);
    }

    public static float PlanarUu(float fromX, float fromY, float toX, float toY)
    {
        float dx = toX - fromX;
        float dy = toY - fromY;
        return Mathf.Sqrt(dx * dx + dy * dy);
    }
}
