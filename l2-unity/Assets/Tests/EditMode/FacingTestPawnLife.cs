using UnityEngine;

/// <summary>Stand-in for Entity's death flag in <see cref="PawnFacingTrackerEditModeTests"/>.</summary>
public sealed class FacingTestPawnLife : MonoBehaviour, IPawnLifeState
{
    public bool Dead;

    public bool IsPawnDead => Dead;
}
