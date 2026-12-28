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
    /// A bow swing (<see cref="Ranged"/>) is booked the same way; its AttackShot releases the arrow and the rows are
    /// shown when the arrow arrives (HitManager.Ranged.cs).
    /// </summary>
    sealed class RemoteMeleeHit
    {
        AttackDto _packet;

        public int AttackerId;
        public Entity Attacker;
        public Entity Target;
        public int NextShotIndex;
        public int HitCount;
        public AttackHitShotPlan ShotPlan { get; private set; }
        public AttackDto Packet
        {
            get => _packet;
            set
            {
                _packet = value;
                ShotPlan = value != null ? AttackHitPresentation.ShotPlan(value) : default;
            }
        }
        public int BookedFrame;
        public AnimNotifyPlayback Playback;
        public bool PlaybackLookedUp;
        /// <summary>Bow swing: AttackShot releases an arrow, the rows wait for it to arrive.</summary>
        public bool Ranged;
        /// <summary>Physical skill swing (MagicSkillUse). Its rows arrive later on MagicSkillLaunched; Packet is null until then.</summary>
        public int SkillId;
        /// <summary>AttackShot notifies a skill swing fired before its rows arrived (melee: rows due now on arrival).</summary>
        public int ShotsFired;
        /// <summary>The skill's first arrow left the hand before the rows arrived.</summary>
        public bool ArrowReleased;
        /// <summary>That arrow already reached its target; the rows are shown the moment they arrive.</summary>
        public bool ArrowArrived;
    }
}
