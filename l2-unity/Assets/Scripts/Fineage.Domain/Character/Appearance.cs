using System.Collections.Generic;
using UnityEngine;
using System;

[System.Serializable]
public class Appearance {
    public float CollisionHeight;
    public float CollisionRadius;
    public int LHand;
    public int RHand;
    /// <summary>Mobius / Interlude <c>NpcInfo</c> / <c>CharInfo</c> abnormal visual effect normal bitmask.</summary>
    public uint AbnormalVisualEffectMask;
    
    public float PhisicalAttackRange { get { return CollisionRadius; } }
    
}
