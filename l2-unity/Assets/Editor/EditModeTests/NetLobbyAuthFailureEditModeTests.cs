using System.Reflection;
using System.Threading.Tasks;
using Fineage.Net.Contract;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.UIElements;

/// <summary>#2899 — failed AuthResult must dispose the lobby so a later eof cannot overwrite the banner.</summary>
public sealed class NetLobbyAuthFailureEditModeTests
{
    GameObject _stubRoot;

    [SetUp]
    public void SetUp()
    {
        _stubRoot = new GameObject("NetLobbyAuthFailureStubs");
        var login = _stubRoot.AddComponent<LoginWindow>();
        SetField(login, "_labelError", new Label());
        PinLegacySingleton(login, typeof(LoginWindow));
    }

    [TearDown]
    public void TearDown()
    {
        if (_stubRoot != null)
            Object.DestroyImmediate(_stubRoot);
        LoginPacketServices.ClearLoginRuntime();
    }

    [TestCase("invalid_credentials", "Unknown account or password.")]
    [TestCase("rate_limited", "Too many login attempts. Please wait and try again.")]
    [TestCase("server_busy", "Login server is busy. Please try again later.")]
    public void Failed_auth_keeps_message_when_lobby_eof_arrives(string code, string message)
    {
        NetLobbyFlow flow = CreateFlow();
        var transport = new NetTransport(_ => { });
        SetField(flow, "_lobby", transport);
        SetField(flow, "_awaitingLoginUi", true);

        var failed = new AuthResultMsg { Ok = false, Code = code, Message = message };
        byte[] payload = NetCodec.EncodeAuthResult(failed);
        var envelope = new PacketEnvelope { Opcode = NetOpcode.AuthResult, Payload = payload };

        InvokeHandleLobby(flow, envelope);

        var login = LoginPacketServices.LoginWindow;
        Assert.AreEqual(message, GetErrorText(login));
        Assert.IsFalse(flow.IsLobbyConnected, "DisposeLobby clears _lobby after failed auth");

        InvokeOnLobbyClosed(flow, transport, "eof");
        Assert.AreEqual(message, GetErrorText(login), "OnLobbyClosed must not overwrite with Connection lost.");
    }

    [Test]
    public void Reject_while_awaiting_login_keeps_message_when_lobby_eof_arrives()
    {
        const string message = "Wrong password (reject packet).";
        NetLobbyFlow flow = CreateFlow();
        var transport = new NetTransport(_ => { });
        SetField(flow, "_lobby", transport);
        SetField(flow, "_awaitingLoginUi", true);

        var reject = new RejectMsg { Code = "auth_failed", Message = message };
        byte[] payload = NetCodec.EncodeReject(reject);
        var envelope = new PacketEnvelope { Opcode = NetOpcode.Reject, Payload = payload };

        InvokeHandleLobby(flow, envelope);

        var login = LoginPacketServices.LoginWindow;
        Assert.AreEqual(message, GetErrorText(login));
        Assert.IsFalse(flow.IsLobbyConnected);

        InvokeOnLobbyClosed(flow, transport, "eof");
        Assert.AreEqual(message, GetErrorText(login), "Reject + eof must not become Connection lost.");
    }

    [Test]
    public void Lobby_eof_without_server_reply_shows_connection_lost()
    {
        NetLobbyFlow flow = CreateFlow();
        var transport = new NetTransport(_ => { });
        SetField(flow, "_lobby", transport);
        SetField(flow, "_awaitingLoginUi", true);

        InvokeOnLobbyClosed(flow, transport, "eof");

        Assert.AreEqual("Connection lost.", GetErrorText(LoginPacketServices.LoginWindow));
    }

    [Test]
    public void Auth_failure_handler_disposes_lobby_without_extra_flags()
    {
        string helpers = System.IO.File.ReadAllText("Assets/Scripts/Networking/Net/NetLobbyFlow.Flow.Helpers.cs");
        int authFail = helpers.IndexOf("if (result.Ok)", System.StringComparison.Ordinal);
        Assert.Greater(authFail, 0);
        string block = helpers.Substring(authFail, helpers.IndexOf("case NetOpcode.CharacterRoster", authFail, System.StringComparison.Ordinal) - authFail);
        StringAssert.Contains("ShowLoginFailure(authLine);", block);
        StringAssert.Contains("DisposeLobby();", block);
        StringAssert.DoesNotContain("_suppress", block);
        StringAssert.DoesNotContain("_ignoreLobbyClosed", block);

        string rejectBlock = ExtractSwitchCaseBlock(helpers, "case NetOpcode.Reject:");
        StringAssert.Contains("if (_awaitingLoginUi)", rejectBlock);
        StringAssert.Contains("ShowLoginFailure(line);", rejectBlock);
        StringAssert.Contains("DisposeLobby();", rejectBlock);
    }

    static NetLobbyFlow CreateFlow()
    {
        return new NetLobbyFlow(
            () => 1,
            action => action(),
            () => { },
            _ => { },
            () => { },
            _ => Task.CompletedTask,
            () => null,
            () => false,
            () => false,
            null,
            null,
            null,
            null);
    }

    static void InvokeHandleLobby(NetLobbyFlow flow, PacketEnvelope envelope)
    {
        MethodInfo method = typeof(NetLobbyFlow).GetMethod("HandleLobby", BindingFlags.Instance | BindingFlags.NonPublic);
        Assert.IsNotNull(method, "HandleLobby missing");
        method.Invoke(flow, new object[] { envelope });
    }

    static void InvokeOnLobbyClosed(NetLobbyFlow flow, NetTransport closed, string reason)
    {
        MethodInfo method = typeof(NetLobbyFlow).GetMethod("OnLobbyClosed", BindingFlags.Instance | BindingFlags.NonPublic);
        Assert.IsNotNull(method, "OnLobbyClosed missing");
        method.Invoke(flow, new object[] { closed, reason });
    }

    static void SetField(object target, string name, object value)
    {
        FieldInfo field = target.GetType().GetField(name, BindingFlags.Instance | BindingFlags.NonPublic);
        Assert.IsNotNull(field, "field " + name + " missing on " + target.GetType().Name);
        field.SetValue(target, value);
    }

    static void PinLegacySingleton(Component component, System.Type holderType)
    {
        FieldInfo field = holderType.GetField("_instance", BindingFlags.Static | BindingFlags.NonPublic);
        Assert.IsNotNull(field, holderType.Name + "._instance missing");
        field.SetValue(null, component);
    }

    static string ExtractSwitchCaseBlock(string source, string caseLabel)
    {
        int caseStart = source.IndexOf(caseLabel, System.StringComparison.Ordinal);
        Assert.Greater(caseStart, 0, "missing switch case " + caseLabel);
        int braceStart = source.IndexOf('{', caseStart);
        Assert.Greater(braceStart, caseStart, "missing opening brace for " + caseLabel);
        int depth = 0;
        for (int i = braceStart; i < source.Length; i++)
        {
            char c = source[i];
            if (c == '{')
                depth++;
            else if (c == '}')
            {
                depth--;
                if (depth == 0)
                    return source.Substring(caseStart, i - caseStart + 1);
            }
        }

        Assert.Fail("unbalanced braces in switch case " + caseLabel);
        return null;
    }

    static string GetErrorText(LoginWindow login)
    {
        Assert.IsNotNull(login);
        FieldInfo field = typeof(LoginWindow).GetField("_labelError", BindingFlags.Instance | BindingFlags.NonPublic);
        Assert.IsNotNull(field, "LoginWindow._labelError missing");
        var label = (Label)field.GetValue(login);
        Assert.IsNotNull(label);
        return label.text;
    }
}