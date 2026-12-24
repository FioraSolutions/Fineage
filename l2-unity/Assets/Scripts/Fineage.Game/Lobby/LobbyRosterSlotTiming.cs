using System.Diagnostics;
using UnityEngine;
using Debug = UnityEngine.Debug;

/// <summary>
/// Per-slot stopwatch checkpoints for char-select roster pawn builds (diagnostic only).
/// </summary>
public sealed class LobbyRosterSlotTiming
{
    readonly Stopwatch _sw = Stopwatch.StartNew();
    long _afterContainer;
    long _afterGear;
    long _afterFace;
    long _beforeSetActive;
    long _afterSetActive;
    long _beforeLobbyAnim;
    long _afterAnim;
    long _afterPlace;

    public void MarkAfterContainer() => _afterContainer = _sw.ElapsedMilliseconds;
    public void MarkAfterGear() => _afterGear = _sw.ElapsedMilliseconds;
    public void MarkAfterFace() => _afterFace = _sw.ElapsedMilliseconds;
    public void MarkBeforeSetActive() => _beforeSetActive = _sw.ElapsedMilliseconds;
    public void MarkAfterSetActive() => _afterSetActive = _sw.ElapsedMilliseconds;
    public void MarkBeforeLobbyAnim() => _beforeLobbyAnim = _sw.ElapsedMilliseconds;
    public void MarkAfterAnim() => _afterAnim = _sw.ElapsedMilliseconds;
    public void MarkAfterPlace() => _afterPlace = _sw.ElapsedMilliseconds;

    public void Log(int slotIndex, CharacterRaceAnimation race)
    {
#if UNITY_EDITOR || DEVELOPMENT_BUILD
        long end = _afterPlace > 0 ? _afterPlace : _sw.ElapsedMilliseconds;
        long placeLeadMs = Delta(_afterFace, _beforeSetActive);
        long setActiveMs = Delta(_beforeSetActive, _afterSetActive);
        long placeMidMs = Delta(_afterSetActive, _beforeLobbyAnim);
        long animMs = Delta(_beforeLobbyAnim, _afterAnim);
        long placeTailMs = Delta(_afterAnim, _afterPlace);
        Debug.Log(
            "[LobbyRosterTiming] slot=" + slotIndex
            + " race=" + race
            + " totalMs=" + end
            + " containerMs=" + _afterContainer
            + " gearMs=" + Delta(_afterContainer, _afterGear)
            + " faceMs=" + Delta(_afterGear, _afterFace)
            + " setActiveMs=" + setActiveMs
            + " animMs=" + animMs
            + " placeMs=" + (placeLeadMs + placeMidMs + placeTailMs));
#endif
    }

    static long Delta(long from, long to)
    {
        if (from == 0 || to <= from)
            return 0;
        return to - from;
    }
}