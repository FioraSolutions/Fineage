/// <summary>
/// Animation roster <c>World</c> injects and drops when an actor leaves (#131 S38f).
/// <c>AppLifetimeScope</c> registers <c>AnimationManager</c> as this interface.
/// The rest of <c>IAnimationManager</c> stays Assembly-CSharp.
/// </summary>
public interface IAnimationRoster
{
    /// <summary>
    /// Drops the pawn generation <paramref name="expected"/> (the handle RegisterController returned).
    /// A late teardown of an older generation after a newer registration of the same objectId is a no-op.
    /// </summary>
    void UnregisterController(EntityHandle expected);
}
