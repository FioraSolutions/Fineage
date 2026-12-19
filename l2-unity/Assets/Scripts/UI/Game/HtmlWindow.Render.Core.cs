using System;
using System.Collections;
using System.Text.RegularExpressions;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UIElements;
using VContainer;

public partial class HtmlWindow
{
    public void InjectToWindow(string html)
    {
        _normalHtml = html ?? "";

        ApplyNormalWindowMode();
        RenderHtml(_normalHtml, "");
    }

    /// <summary>TutorialShowHtml page: its links are tutorial events, not NPC bypasses.</summary>
    public void ShowTutorial(string html)
    {
        _pageKind = HtmlPageKind.Tutorial;
        InjectToWindow(html);
        Show();
    }

    public void ShowNpcDialog(int npcObjectId, int npcId, string html)
    {
        _pageKind = HtmlPageKind.Npc;
        NetNpcSession.OpenDialog(npcObjectId);
        if (npcObjectId > 0)
            NpcDialogClientFacing.OnDialogOpened(npcObjectId);
        string titled = html ?? "";
        if (string.IsNullOrEmpty(ExtractTitle(titled)))
        {
            string name = NetNpcSession.NameOf(npcObjectId);
            if (string.IsNullOrEmpty(name))
                name = "NPC";
            titled = "<title>" + name + "</title>" + titled;
        }

        _ = npcId;
        InjectToWindow(titled);
        Show();
    }

    private void RenderHtml(string html, string defaultTitle)
    {
        if (_content == null)
            return;

        _content.Clear();

        string title = ExtractTitle(html);
        SetWindowTitle(!string.IsNullOrEmpty(title) ? title : defaultTitle);

        L2HtmlRenderer renderer = new L2HtmlRenderer(_content, OnHtmlAction);
        renderer.Render(html);
    }
}
