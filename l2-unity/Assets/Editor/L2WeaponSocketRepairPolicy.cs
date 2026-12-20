#if UNITY_EDITOR
using UnityEngine;

/// <summary>
/// Pure rules for <see cref="L2WeaponSocketRepair"/> clip retargeting (#2621).
/// Constant socket curves that match the pre-repair rig offset are drift pins and may be
/// rewritten to the body-authored bind. Curves at any other constant (original Interlude
/// sequence track, e.g. Wait_Hand_MOrc Weapon_R_Bone at -0.089 m vs bind -0.103 m) are left alone.
/// </summary>
public static class L2WeaponSocketRepairPolicy
{
    public const float ChannelTolerance = 0.0015f;

    public struct SocketTRS
    {
        public Vector3 pos;
        public Quaternion rot;
    }

    /// <summary>
    /// Returns the authored bind channel, or NaN when the property is not a supported socket channel.
    /// </summary>
    public static float AuthoredChannel(string propertyName, SocketTRS authored) =>
        TargetConstant(propertyName, authored);

    /// <summary>
    /// Returns the pre-repair rig channel, or NaN when the property is not a supported socket channel.
    /// </summary>
    public static float RigChannel(string propertyName, SocketTRS rigBeforeRepair) =>
        TargetConstant(propertyName, rigBeforeRepair);

    /// <summary>
    /// Whether a constant socket curve should be rewritten from the drift pin to body-authored bind.
    /// </summary>
    public static bool ShouldRetargetConstantCurve(
        string propertyName,
        float constantValue,
        SocketTRS authored,
        SocketTRS rigBeforeRepair)
    {
        float bind = AuthoredChannel(propertyName, authored);
        if (float.IsNaN(bind))
            return false;
        if (Mathf.Abs(constantValue - bind) < 1e-6f)
            return false;

        float rig = RigChannel(propertyName, rigBeforeRepair);
        if (float.IsNaN(rig))
            return false;

        // Only stomp curves that pin the broken rig offset. Anything else is an authored anim track.
        return Mathf.Abs(constantValue - rig) <= ChannelTolerance;
    }

    static float TargetConstant(string propertyName, SocketTRS t)
    {
        if (propertyName.EndsWith(".x", System.StringComparison.Ordinal))
            return EndsWith(propertyName, "m_LocalPosition") ? t.pos.x : t.rot.x;
        if (propertyName.EndsWith(".y", System.StringComparison.Ordinal))
            return EndsWith(propertyName, "m_LocalPosition") ? t.pos.y : t.rot.y;
        if (propertyName.EndsWith(".z", System.StringComparison.Ordinal))
            return EndsWith(propertyName, "m_LocalPosition") ? t.pos.z : t.rot.z;
        if (propertyName.EndsWith(".w", System.StringComparison.Ordinal))
            return t.rot.w;
        return float.NaN;
    }

    static bool EndsWith(string value, string suffix) =>
        value.IndexOf(suffix, System.StringComparison.Ordinal) == 0;
}
#endif