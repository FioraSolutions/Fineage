using System.IO;
using NUnit.Framework;

/// <summary>#2895 — the selected chat tab must keep the active art on hover.</summary>
public sealed class ChatActiveTabHoverEditModeTests
{
    const string StyleSheet = "Assets/Resources/Data/UI/_Elements/L2StyleSheet.uss";

    [Test]
    public void Active_chat_tab_hover_does_not_swap_to_inactive_hover_texture()
    {
        string uss = File.ReadAllText(StyleSheet);
        StringAssert.DoesNotContain(".chat-window .tab-header.active:hover", uss,
            "active chat tabs must not share the inactive hover (chatting_tab2_over) rule");

        int hoverBlock = uss.IndexOf(".chat-window .unity-tab__header:checked:hover", System.StringComparison.Ordinal);
        Assert.Greater(hoverBlock, 0, "chat hover rule block missing");
        string snippet = uss.Substring(hoverBlock, 240);
        StringAssert.Contains("chatting_tab2_over", snippet);
        StringAssert.DoesNotContain("tab-header.active", snippet);
    }

    [Test]
    public void Active_chat_tab_keeps_selected_background_class()
    {
        string uss = File.ReadAllText(StyleSheet);
        int active = uss.IndexOf(".chat-window .tab-header.active {", System.StringComparison.Ordinal);
        Assert.Greater(active, 0);
        string block = uss.Substring(active, uss.IndexOf('}', active) - active);
        StringAssert.Contains("chatting_tab1", block);
    }
}