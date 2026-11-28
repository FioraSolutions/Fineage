using System;
using System.Collections.Generic;
using UnityEngine;
using VContainer;

public partial class HitManager
{
    /// <summary>
    /// [agent 1] A booked melee swing. Its hit rows are presented ONLY by the animation: one row per
    /// AnimNotify_AttackShot of the playing clip (<see cref="PresentHitAtAttackShot"/>), or all remaining rows when the
    /// swing ends / is replaced / the attacker is not rendered (<see cref="PresentRemainingHits"/>). There is no cycle
    /// timer (the old Mobius timeAtk/2 fallback showed the hit 0.14 s after the authored shot on a gremlin).
    /// </summary>
    sealed class RemoteMeleeHit
    {
        public int AttackerId;
        public Entity Attacker;
        public Entity Target;
        public int NextHitIndex;
        public int HitCount;
        public AttackDto Packet;
        public int BookedFrame;
        public AnimNotifyPlayback Playback;
        public bool PlaybackLookedUp;
    }

    /// <summary>
    /// Melee Attack packets (local and remote) present every hit row on the clip's AttackShot clock.
    /// Bow stays on the arrow.
    /// </summary>
}
