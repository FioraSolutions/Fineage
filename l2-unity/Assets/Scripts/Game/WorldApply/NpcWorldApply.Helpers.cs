using UnityEngine;

public sealed partial class NpcWorldApply : EntityWorldApply
{
    public override void OnMagicSkillUse(Entity entity, MagicSkillUseDto dto)
    {
        if (entity == null || entity.IsDead())
            return;
        if (EntityActionSkill.TryApplyWeaponCharge(entity, dto))
            return;
        _actions.Set(entity, EntityActionKind.Skill, dto);
    }

    public override void OnAutoAttackStart(Entity entity, AutoAttackStartDto dto)
    {
        _actions.StartAttackStance(entity);
    }

    public override void OnAutoAttackStop(Entity entity, AutoAttackStopDto dto)
    {
        _actions.StopAttack(entity);
    }

    public override void OnSocialAction(Entity entity, SocialActionDto dto)
    {
        _actions.Social(entity, dto);
    }

    public override void OnMagicSkillCanceled(Entity entity, MagicSkillCanceledDto dto)
    {
        if (entity != null && entity.IsDead())
            return;
        _actions.Set(entity, EntityActionKind.Idle, null);
    }

    public override void OnNpcHtml(Entity entity, NpcHtmlMessageDto dto)
    {
        // Turning belongs to the server heading (StopRotation on PositionCorrection, Zone ApplyHeadingTurn), applied in
        // EntityWorldApply.SnapTransform. The old LookRotation snap here was a second, client-only dialog turn (#2109).
        if (_html == null || dto == null)
            return;

        _html.ShowNpcDialog(dto.GetNpcId(), dto.GetNpcId(), dto.Html);
        _html.ShowWindowToCenter();
    }
}
