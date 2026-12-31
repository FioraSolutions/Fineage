using System.Globalization;
using System.Text;
using UnityEngine;

/// <summary>Captures locomotion + animation fields for <see cref="MoveTrace2972"/> (local hero only).</summary>
public static class MoveTrace2972Snapshot
{
    public static void Append(StringBuilder sb)
    {
        PlayerEntity local = DomainPacketServices.LocalPlayer;
        PlayerController pawn = ControllerPacketServices.Player;
        PlayerStateMachine machine = PlayerStatePacketServices.PlayerState;

        int objId = local?.Identity != null ? local.Identity.Id : 0;
        sb.Append("objId=").Append(objId);

        if (machine != null)
            sb.Append(" ps=").Append(machine.State);
        if (machine != null)
            sb.Append(" moveToPawn=").Append(machine.IsMoveToPawn ? 1 : 0);

        if (local != null)
        {
            sb.Append(" running=").Append(local.Running ? 1 : 0);
            Stats stats = local.Stats;
            if (stats != null)
            {
                sb.Append(" runReal=").Append(stats.RunRealSpeed.ToString("F2", CultureInfo.InvariantCulture));
                sb.Append(" walkReal=").Append(stats.WalkRealSpeed.ToString("F2", CultureInfo.InvariantCulture));
                sb.Append(" baseRun=").Append(stats.BaseRunSpeed);
                sb.Append(" speedStat=").Append(stats.Speed);
                bool speedBuff = stats.BaseRunSpeed > 0
                                 && stats.RunRealSpeed > stats.BaseRunSpeed * 1.02f;
                sb.Append(" speedBuff=").Append(speedBuff ? 1 : 0);
            }
        }

        if (pawn != null)
        {
            sb.Append(" liveSpd=").Append(pawn.GetLiveMoveSpeed().ToString("F3", CultureInfo.InvariantCulture));
            sb.Append(" keepsRun=").Append(pawn.KeepsRunGait() ? 1 : 0);
            sb.Append(" walkGait=").Append(pawn.IsWalkGait() ? 1 : 0);
        }

        AppendAnimator(sb, local);
    }

    static void AppendAnimator(StringBuilder sb, PlayerEntity local)
    {
        if (local == null || local.Identity == null)
            return;

        IAnimationController controller = PlayerLocomotionPoseSync.ResolveController(local);
        Animator animator = controller != null ? controller.GetAnimator() : null;
        if (animator == null)
        {
            sb.Append(" anim=missing");
            return;
        }

        int layer = 0;
        AnimatorStateInfo state = animator.GetCurrentAnimatorStateInfo(layer);
        string clip = PlayerLocomotionPoseSync.ClipNameFromAnimator(animator, layer);
        bool inTransition = animator.IsInTransition(layer);
        string nextClip = null;
        float nextNorm = -1f;
        if (inTransition)
        {
            AnimatorStateInfo next = animator.GetNextAnimatorStateInfo(layer);
            nextNorm = next.normalizedTime;
            AnimatorClipInfo[] nextClips = animator.GetNextAnimatorClipInfo(layer);
            if (nextClips.Length > 0 && nextClips[0].clip != null)
                nextClip = nextClips[0].clip.name;
        }

        float crossFade = LocomotionCrossFadeSettings.ResolveDuration(
            clip ?? "wait",
            controller);
        float playback = animator.speed;

        sb.Append(" clip=").Append(clip ?? "?");
        sb.Append(" normT=").Append(state.normalizedTime.ToString("F3", CultureInfo.InvariantCulture));
        sb.Append(" crossFade=").Append(crossFade.ToString("F3", CultureInfo.InvariantCulture));
        sb.Append(" animSpd=").Append(playback.ToString("F3", CultureInfo.InvariantCulture));
        sb.Append(" trans=").Append(inTransition ? 1 : 0);
        if (inTransition)
        {
            sb.Append(" nextClip=").Append(nextClip ?? "?");
            sb.Append(" nextNormT=").Append(nextNorm.ToString("F3", CultureInfo.InvariantCulture));
        }
    }

    public static string BuildFields(string prefixFields = null)
    {
        var sb = new StringBuilder(256);
        if (!string.IsNullOrEmpty(prefixFields))
            sb.Append(prefixFields).Append(' ');
        Append(sb);
        return sb.ToString();
    }

    public static void Record(string eventName, string extraFields = null)
    {
        if (!MoveTrace2972.Enabled)
            return;
        MoveTrace2972.Record(eventName, BuildFields(extraFields));
    }
}