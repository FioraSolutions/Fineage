using System.IO;
using Fineage.Net.Contract;
using NUnit.Framework;
using UnityEngine;

/// <summary>#3596: gate confirm system messages and DoorGateAnswer wire.</summary>
public sealed class DoorGateConfirm3596EditModeTests
{
    [TestCase(1)]
    [TestCase(0)]
    public void DoorGateAnswer_roundtrip(int response)
    {
        var msg = new DoorGateAnswerNetMsg { Response = response };
        var back = NetCodec.DecodeDoorGateAnswer(NetCodec.EncodeDoorGateAnswer(msg));
        Assert.AreEqual(response, back.Response);
    }

    [Test]
    public void DoorGateAnswer_opcode_is_0x0400()
    {
        Assert.AreEqual(0x0400, NetOpcode.DoorGateAnswer);
    }

    [TestCase(DoorGateConfirmAsk.SysMsgOpenGate, 1)]
    [TestCase(DoorGateConfirmAsk.SysMsgCloseGate, 0)]
    public void Gate_sysmsg_yes_sends_answer_1(int sysMsgId, int _)
    {
        int sent = -1;
        string shownText = null;
        var ask = new DoorGateConfirmAsk(
            (text, onYes, _) =>
            {
                shownText = text;
                onYes();
                return true;
            },
            r => sent = r);
        ask.Handle(sysMsgId, "prompt from zone");
        Assert.AreEqual("prompt from zone", shownText);
        Assert.AreEqual(DoorGateAnswerNetMsg.Yes, sent);
    }

    [TestCase(DoorGateConfirmAsk.SysMsgOpenGate)]
    [TestCase(DoorGateConfirmAsk.SysMsgCloseGate)]
    public void Gate_sysmsg_no_sends_answer_0(int sysMsgId)
    {
        int sent = -1;
        var ask = new DoorGateConfirmAsk(
            (_, _, onNo) =>
            {
                onNo();
                return true;
            },
            r => sent = r);
        ask.Handle(sysMsgId, "Would you like?");
        Assert.AreEqual(DoorGateAnswerNetMsg.No, sent);
    }

    [Test]
    public void ResolvePrompt_prefers_resolved_text_from_zone()
    {
        Assert.AreEqual(
            "Would you like to open the gate?",
            DoorGateConfirmAsk.ResolvePrompt(
                DoorGateConfirmAsk.SysMsgOpenGate,
                "Would you like to open the gate?"));
    }

    [Test]
    public void ResolvePrompt_with_empty_text_returns_non_empty_fallback()
    {
        string prompt = DoorGateConfirmAsk.ResolvePrompt(DoorGateConfirmAsk.SysMsgOpenGate, "");
        Assert.IsFalse(string.IsNullOrEmpty(prompt));
    }

    [Test]
    public void Double_yes_invoke_sends_only_one_DoorGateAnswer()
    {
        int sentCount = 0;
        var ask = new DoorGateConfirmAsk(
            (_, onYes, _) =>
            {
                onYes();
                onYes();
                return true;
            },
            _ => sentCount++);
        ask.Handle(DoorGateConfirmAsk.SysMsgOpenGate, "open?");
        Assert.AreEqual(1, sentCount);
    }

    [Test]
    public void Double_no_invoke_sends_only_one_DoorGateAnswer()
    {
        int sentCount = 0;
        var ask = new DoorGateConfirmAsk(
            (_, _, onNo) =>
            {
                onNo();
                onNo();
                return true;
            },
            _ => sentCount++);
        ask.Handle(DoorGateConfirmAsk.SysMsgCloseGate, "close?");
        Assert.AreEqual(1, sentCount);
    }

    [Test]
    public void IsGateConfirmMessage_matches_only_1140_and_1141()
    {
        Assert.IsTrue(DoorGateConfirmAsk.IsGateConfirmMessage(1140));
        Assert.IsTrue(DoorGateConfirmAsk.IsGateConfirmMessage(1141));
        Assert.IsFalse(DoorGateConfirmAsk.IsGateConfirmMessage(1510));
    }

    [Test]
    public void ApplySystemMessage_handler_references_gate_confirm_flow()
    {
        string src = File.ReadAllText(Path.Combine(
            Application.dataPath,
            "Scripts/Networking/Net/NetSession.ZoneApply.Social.Core.cs"));
        Assert.That(src, Does.Contain("DoorGateConfirmAsk.IsGateConfirmMessage"));
        Assert.That(src, Does.Contain("DoorGateConfirmAsk.HandleFromSystemMessage"));
    }
}