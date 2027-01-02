using UnityEngine;
using VContainer;
using VContainer.Unity;

/// <summary>
/// Minimal lobby VContainer scope for EditMode/PlayMode tests that activate lobby pawns
/// (<see cref="SelectableCharacterEntity"/>) without <see cref="LoginLifetimeScope"/>.
/// </summary>
public sealed class EditModeLobbyScopeHarness : System.IDisposable
{
    public ModelTable Models { get; private set; }
    public CharacterCreator Creator { get; private set; }
    public CharacterBuilder Builder { get; private set; }
    public IScopedObjectResolver Lobby { get; private set; }
    public GameObject Host { get; private set; }

    IObjectResolver _app;
    IObjectResolver _savedApp;
    IObjectResolver _savedGame;

    EditModeLobbyScopeHarness() { }

    public static EditModeLobbyScopeHarness Create(string hostName = "lobby-scope-test")
    {
        var harness = new EditModeLobbyScopeHarness();
        harness._savedApp = App.Container;
        harness._savedGame = App.GameContainer;
        App.Container = null;
        App.GameContainer = null;

        harness.Models = new ModelTable();
        harness.Models.InitializeCharacterSpawnTables();

        harness.Host = new GameObject(hostName);
        harness.Creator = harness.Host.AddComponent<CharacterCreator>();
        harness.Builder = harness.Host.AddComponent<CharacterBuilder>();

        var appBuilder = new ContainerBuilder();
        MotionPipelineRegistration.Register(appBuilder);
        appBuilder.RegisterInstance(harness.Models);
        appBuilder.Register<LogongrpTable>(Lifetime.Singleton);
        harness._app = appBuilder.Build();
        harness.Lobby = harness._app.CreateScope(child =>
        {
            child.RegisterComponent(harness.Creator);
            child.RegisterComponent(harness.Builder);
        });
        harness.Lobby.Inject(harness.Creator);
        harness.Lobby.Inject(harness.Builder);
        HierarchyScopeInjection.BindLobby(harness.Lobby);
        return harness;
    }

    public void Dispose()
    {
        IScopedObjectResolver lobby = Lobby;
        try
        {
            if (Lobby != null)
            {
                Lobby.Dispose();
                Lobby = null;
            }

            if (_app != null)
            {
                _app.Dispose();
                _app = null;
            }

            if (Host != null)
            {
                Object.DestroyImmediate(Host);
                Host = null;
            }
        }
        finally
        {
            App.Container = _savedApp;
            App.GameContainer = _savedGame;
            HierarchyScopeInjection.UnbindLobby(lobby);
        }
    }
}