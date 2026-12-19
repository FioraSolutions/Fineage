using UnityEngine;

/// <summary>
/// Marks the EntityClick pick-volume subtree. Renderers under this root are excluded from
/// crowd-tier mesh draw (<see cref="PawnCrowdDrawVisibility"/>).
/// </summary>
[DisallowMultipleComponent]
public sealed class EntityPickVolumeRoot : MonoBehaviour
{
}