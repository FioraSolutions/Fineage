using System;
using System.Collections.Generic;
using UnityEngine;
using VContainer;
using static UnityEngine.GraphicsBuffer;

public partial class PlayerActions : MonoBehaviour
{
    private void OnDestroy()
    {
        if (_instance == this)
            _instance = null;
    }

    private void Update()
    {
        ListenToKeybindedActions();
    }

    private void ListenToKeybindedActions()
    {
        InputManager input = _input != null ? _input : ActionPacketServices.Input;
        if (input == null)
            return;

        if (input.Attack)
            UseAction(ActionType.Attack);

        if (input.NextTarget)
            UseAction(ActionType.NextTarget);
    }

    /// <summary>Interlude /attack and /attackforce: wire force is explicit, not Ctrl OR.</summary>
    public void UseAttackAction(bool wireForceAttack)
    {
        if (_actions != null &&
            _actions.TryGetValue(ActionType.Attack, out L2Action action) &&
            action is AttackAction attack)
        {
            attack.UseAction(wireForceAttack);
            return;
        }

        Debug.LogError("[Action] Attack action not registered.");
    }

    public void UseAction(ActionType actionType)
    {
        if (_actions != null && _actions.TryGetValue(actionType, out L2Action action))
        {
            action.UseAction();
            return;
        }

        int actionId = (int)actionType;
        if (InterludeActionCatalog.TryGet(actionId, out InterludeActionCatalog.Entry entry) &&
            (entry.Section == InterludeActionSection.Pet || entry.Section == InterludeActionSection.Summon))
        {
            InterludeRequestActionUse.TrySend(actionId, GameCtrl.IsHeld, false);
            return;
        }

        Debug.LogError("[Action] no handler registered for ActionType id=" + actionId + ".");
    }

    public void UseSkill(int skillId)
    {
        if (!ZoneCommands.IsConnected)
            return;
        if (ConnectionHealth.BlocksActions)
            return;
        ZoneCommands.Send(new RequestMagicSkillUseCommand(skillId, GameCtrl.AsInt, 0));
    }
}
