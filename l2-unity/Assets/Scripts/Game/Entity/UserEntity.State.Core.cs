using UnityEngine;
using VContainer;

public partial class UserEntity : NetworkEntity
{
    public void BeginAttackVisual(float durationSec)
    {
        float d = Mathf.Max(0.1f, durationSec);
        _attackVisualUntil = Time.time + d;
        MagicGaitTrace.Event(this, "BeginAttackVisual", "dur=" + d.ToString("F3"));
    }

    public float AttackVisualLeftSec()
    {
        if (_attackVisualUntil <= 0f)
            return -1f;
        return _attackVisualUntil - Time.time;
    }

    public bool IsAttackVisualPlaying()
    {
        return _attackVisualUntil > 0f && Time.time < _attackVisualUntil;
    }

    public bool ShouldReturnFromAttack()
    {
        return _attackVisualUntil > 0f && Time.time >= _attackVisualUntil;
    }
}
