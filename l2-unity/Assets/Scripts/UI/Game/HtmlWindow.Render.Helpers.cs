using System;
using System.Text.RegularExpressions;
using System.Collections;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UIElements;
using VContainer;

public partial class HtmlWindow
{
    private string ExtractTitle(string html)
    {
        if (string.IsNullOrEmpty(html))
            return null;

        var match = Regex.Match(
            html,
            @"<title>(.*?)</title>",
            RegexOptions.IgnoreCase | RegexOptions.Singleline
        );

        if (match.Success)
            return match.Groups[1].Value.Trim();

        return null;
    }

    private void OnHtmlAction(string action)
    {
        if (string.IsNullOrEmpty(action))
            return;

        // Retail routing by page kind: tutorial pages send tutorial packets, everything else is a bypass.
        // "close" on a tutorial page is TutorialCloseHtml (Mobius RequestTutorialLinkHtml).
        switch (_pageKind)
        {
            case HtmlPageKind.Tutorial:
                if (action.Equals("close", StringComparison.OrdinalIgnoreCase))
                {
                    GameWindowPacketServices.Html?.HideWindow();
                    return;
                }
                ZoneCommands.Send(new RequestTutorialLinkHtmlCommand(action));
                return;
            case HtmlPageKind.Community:
            case HtmlPageKind.Npc:
            default:
                ZoneCommands.Send(new RequestBypassToServerCommand(action));
                return;
        }
    }

    public void UseActionCommand(string command)
    {
        OnHtmlAction(command);
    }

    private void SetWindowTitle(string title)
    {
        if (_windowEle != null)
            InterludeWindowTitleChrome.SetRuntimeWindowTitle(_windowEle, title);
        else if (_titleLabel != null)
            _titleLabel.text = title;
    }
}
