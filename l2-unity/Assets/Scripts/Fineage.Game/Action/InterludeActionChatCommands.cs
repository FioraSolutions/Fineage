using System;
using System.Collections.Generic;
using System.Text.RegularExpressions;
using UnityEngine;

/// <summary>
/// Chat slash command → ActionWnd / <c>RequestActionUse</c> id, built from the Interlude actionname table
/// (<c>ActionName-Interlude-eu.txt</c>): the row <c>desc</c> and every <c>(/cmd)</c> listed in the row <c>name</c>.
/// Retail lists the slash form of an action on the action itself (e.g. id=0 "Toggle Sit/Stand. (/sit, /stand)",
/// id=12 "… (/socialhello)"), so the chat command and the ActionWnd button are the same action and go out on the
/// same <c>RequestActionUse</c> path. No per-command table in code.
/// </summary>
public static class InterludeActionChatCommands
{
    static readonly Regex SlashCommand = new Regex(@"(?<![A-Za-z0-9_])/([A-Za-z0-9_]+)", RegexOptions.Compiled);

    static Dictionary<string, int> _byCommand = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
    static bool _loaded;

    public static bool TryResolveActionId(string chatCommand, out int actionId)
    {
        EnsureLoaded();
        actionId = -1;
        if (string.IsNullOrEmpty(chatCommand))
            return false;
        string key = chatCommand.Trim();
        if (key.StartsWith("/", StringComparison.Ordinal))
            key = key.Substring(1);
        int space = key.IndexOf(' ');
        if (space >= 0)
            key = key.Substring(0, space);
        return key.Length > 0 && _byCommand.TryGetValue(key, out actionId);
    }

    static void EnsureLoaded()
    {
        if (_loaded)
            return;
        _loaded = true;

        if (!InterludeActionNameFile.TryLoad(out InterludeActionNameFile.Row[] rows))
        {
            Debug.LogError(
                "[ActionChat] Cannot map chat commands to actions: StreamingAssets/" +
                InterludeActionNameFile.RelativePath + " not loaded.");
            return;
        }

        _byCommand = Build(rows);
    }

    /// <summary>Exposed for EditMode tests: same builder the runtime uses.</summary>
    public static Dictionary<string, int> Build(InterludeActionNameFile.Row[] rows)
    {
        var map = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        for (int i = 0; i < rows.Length; i++)
        {
            InterludeActionNameFile.Row row = rows[i];
            // desc is the action's command keyword (/sitstand, /socialhello …). Skill shortcut rows reuse one desc
            // ("skill7002") for many ids and are not chat commands, so they are not indexed.
            string desc = row.Desc != null ? row.Desc.Trim() : string.Empty;
            if (desc.Length > 0 && !IsSkillShortcutDesc(desc))
                Add(map, desc, row.Id);

            if (!string.IsNullOrEmpty(row.Name))
            {
                foreach (Match m in SlashCommand.Matches(row.Name))
                    Add(map, m.Groups[1].Value, row.Id);
            }
        }

        return map;
    }

    static bool IsSkillShortcutDesc(string desc)
    {
        if (!desc.StartsWith("skill", StringComparison.OrdinalIgnoreCase) || desc.Length == 5)
            return false;
        for (int i = 5; i < desc.Length; i++)
        {
            if (!char.IsDigit(desc[i]))
                return false;
        }
        return true;
    }

    static void Add(Dictionary<string, int> map, string command, int actionId)
    {
        if (map.TryGetValue(command, out int existing))
        {
            if (existing != actionId)
            {
                Debug.LogError(
                    "[ActionChat] chat command '/" + command + "' maps to two ActionWnd ids: " + existing +
                    " and " + actionId + " in StreamingAssets/" + InterludeActionNameFile.RelativePath +
                    "; keeping " + existing + ".");
            }
            return;
        }

        map.Add(command, actionId);
    }
}
