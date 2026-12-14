using System;
using UnityEngine;
using VContainer;
using VContainer.Unity;

public sealed partial class GameLifetimeScope : LifetimeScope
{
    protected override void Configure(IContainerBuilder builder) => Install(builder);

    /// <summary>
    /// Registrations <see cref="Configure"/> uses. EditMode builds from here:
    /// <see cref="LifetimeScope.Awake"/> can defer <c>Build</c> and leave <c>Container</c> null.
    /// </summary>
    public void Install(IContainerBuilder builder)
    {
        RegisterWorldServices(builder);
        RegisterUiServices(builder);
    }


    private void RegisterIfFound<T>(IContainerBuilder builder) where T : MonoBehaviour
        => LifetimeScopeMonoRegistration.RegisterIfFound<T>(builder);

    /// <summary>
    /// Registers a type that is created after the scope is built (prefab-instantiated
    /// MonoBehaviours such as <see cref="PlayerInventory"/> / <see cref="TargetManager"/>).
    /// Generic Find/LateBound lives in Fineage.Di (#131). No static PacketServices bridge: those getters resolve
    /// from this same container, so a bridge would re-enter the registration being built (#2238).
    /// </summary>
    private void RegisterLateBound<T>(IContainerBuilder builder) where T : MonoBehaviour
        => LifetimeScopeMonoRegistration.RegisterLateBound<T>(builder);

    /// <summary>
    /// Registers a scene MonoBehaviour when present; otherwise a live singleton that resolves by a scene search.
    /// </summary>
    private void RegisterLiveMono<T>(IContainerBuilder builder) where T : MonoBehaviour
        => LifetimeScopeMonoRegistration.RegisterLiveMono<T>(builder);

}
