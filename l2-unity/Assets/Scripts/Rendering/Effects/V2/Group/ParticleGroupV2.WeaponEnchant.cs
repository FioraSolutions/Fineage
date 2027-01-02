using UnityEngine;

public partial class ParticleGroupV2
{
    int _weaponEnchantAuthoredCps;
    int _weaponEnchantAuthoredMax;
    bool _weaponEnchantAuthoredCaptured;

    /// <summary>
    /// Scales authored UC emission by retail <c>Env.int</c> [EnchantEffect] <c>Num</c> for weapon-attached c_u.
    /// </summary>
    public void ApplyWeaponEnchantNumScale(float numScale)
    {
        if (!_weaponEnchantAuthoredCaptured)
        {
            _weaponEnchantAuthoredCps = _countPerSecond;
            _weaponEnchantAuthoredMax = _maxCount;
            _weaponEnchantAuthoredCaptured = true;
        }

        if (numScale <= 0f)
        {
            _countPerSecond = 0;
            _maxCount = 0;
            return;
        }

        _countPerSecond = Mathf.Max(1, Mathf.RoundToInt(_weaponEnchantAuthoredCps * numScale));
        _maxCount = Mathf.Max(1, Mathf.RoundToInt(_weaponEnchantAuthoredMax * numScale));
    }
}