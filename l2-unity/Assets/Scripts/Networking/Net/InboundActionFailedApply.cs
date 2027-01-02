/// <summary>
/// Mobius <c>ActionFailed</c> (retail 0x25): unlock client input without movement, cast swing, or gait changes.
/// Refs #1481.
/// </summary>
public static class InboundActionFailedApply
{
    public static void Apply()
    {
        LocalMovementReconcile.OnActionFailed();
        SkillActivationGate.OnActionFailed();
    }
}