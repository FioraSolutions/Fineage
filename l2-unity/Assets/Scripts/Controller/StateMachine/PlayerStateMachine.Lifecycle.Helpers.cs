using System;
using UnityEngine;
using System.Collections.Generic;

public partial class PlayerStateMachine : MonoBehaviour
{
    private void Update()
    {
        _stateInstance?.Update();
        _intentionInstance?.Update();
    }

    public void ChangeState(PlayerState newState)
    {
        PlayerState prev = _currentState;
        //if (_enableLogs) Debug.Log($"[StateMachine][STATE] {prev} → {newState}");
        if (CombatTrace.Enabled && prev != newState)
            CombatTrace.Write("anim.state", "who=local from=" + prev + " to=" + newState + " intention=" + _currentIntention);

        _stateInstance?.Exit();
        _currentState = newState;
        InitializeState();
        _stateInstance?.Enter();
    }

    public void ChangeIntention(Intention intention)
    {
        ChangeIntention(intention, null);
    }

    public void ChangeIntention(Intention newIntention, object arg0)
    {
        Intention prev = _currentIntention;
        if (!DeadIntentionGate.Allows(_currentState, newIntention))
        {
            // Only Revive ends death. Name the caller so a stale swing/cast callback is findable in the trace.
            if (CombatTrace.Enabled)
            {
                CombatTrace.Write("intent.refused-dead", "who=local from=" + prev + " to=" + newIntention
                    + " caller=" + IntentionCaller());
            }
            return;
        }
        //if (_enableLogs) Debug.Log($"[Player->StateMachine][INTENTION] {prev} → {newIntention}");
        if (CombatTrace.Enabled)
            CombatTrace.Write("intent", "who=local from=" + prev + " to=" + newIntention + " state=" + _currentState);
        _intentionInstance?.Exit();
        _currentIntention = newIntention;
        InitializeIntention();
        _intentionInstance?.Enter(arg0);
    }

    static string IntentionCaller()
    {
        var frames = new System.Diagnostics.StackTrace(2, false).GetFrames();
        if (frames == null)
            return "unknown";
        for (int i = 0; i < frames.Length; i++)
        {
            System.Reflection.MethodBase m = frames[i].GetMethod();
            if (m != null && m.Name != nameof(ChangeIntention))
                return m.DeclaringType + "." + m.Name;
        }
        return "unknown";
    }
}
