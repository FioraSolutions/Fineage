using System;
using System.Collections.Generic;
using System.Text;
using UnityEngine;

public static partial class SkillCastSound
{
    public static void NotifyLocalCastBarFinished()
    {
        if (_localReleaseCasterId <= 0)
            return;
        int casterId = _localReleaseCasterId;
        if (_pending.TryGetValue(casterId, out PendingCast pending))
        {
            Debug.Log(
                "[CastSync] SFX.castBarDone skill=" + pending.SkillId +
                " t=" + ElapsedSinceCastStart(pending.StartTime).ToString("F3") +
                " plannedShot=" + pending.ShotDelaySec.ToString("F3") +
                " alreadyShot=" + pending.ShotPlayed);
        }
        _localReleaseCasterId = 0;
        EndCastWithReason(casterId, SkillCastEndReason.Completed, "cast-bar-empty");
    }
}
