using NUnit.Framework;
using VContainer;

/// <summary>
/// <see cref="HierarchyScopeInjection"/> lobby stack — test harness scopes must survive
/// transient <see cref="LoginLifetimeScope"/> teardown in PlayMode.
/// </summary>
public sealed class HierarchyScopeInjectionEditModeTests
{
    [Test]
    public void UnbindLobby_restores_the_previous_lobby_scope()
    {
        var outerBuilder = new ContainerBuilder();
        var innerBuilder = new ContainerBuilder();
        IObjectResolver outer = outerBuilder.Build();
        IObjectResolver inner = innerBuilder.Build();
        try
        {
            HierarchyScopeInjection.BindLobby(outer);
            HierarchyScopeInjection.BindLobby(inner);
            Assert.AreSame(inner, HierarchyScopeInjection.Lobby);

            HierarchyScopeInjection.UnbindLobby(inner);
            Assert.AreSame(outer, HierarchyScopeInjection.Lobby);

            HierarchyScopeInjection.UnbindLobby(outer);
            Assert.IsNull(HierarchyScopeInjection.Lobby);
        }
        finally
        {
            HierarchyScopeInjection.UnbindLobby(inner);
            HierarchyScopeInjection.UnbindLobby(outer);
            inner.Dispose();
            outer.Dispose();
        }
    }

    [Test]
    public void RebindLobby_same_scope_moves_it_to_top()
    {
        var firstBuilder = new ContainerBuilder();
        var secondBuilder = new ContainerBuilder();
        IObjectResolver first = firstBuilder.Build();
        IObjectResolver second = secondBuilder.Build();
        try
        {
            HierarchyScopeInjection.BindLobby(first);
            HierarchyScopeInjection.BindLobby(second);
            HierarchyScopeInjection.BindLobby(first);

            Assert.AreSame(first, HierarchyScopeInjection.Lobby);
            HierarchyScopeInjection.UnbindLobby(first);
            Assert.AreSame(second, HierarchyScopeInjection.Lobby);
        }
        finally
        {
            HierarchyScopeInjection.UnbindLobby(first);
            HierarchyScopeInjection.UnbindLobby(second);
            second.Dispose();
            first.Dispose();
        }
    }
}