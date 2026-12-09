using System;

/// <summary>
/// Interlude <c>MakeFullSystemMsg(GetSystemMessage(id), s1, s2)</c> substitution, without the table lookup.
/// <para>
/// The retail table mixes two spellings for one slot: <c>$s1</c> and <c>$c1</c>. Trade (100) and party (66)
/// questions use <c>$c1</c>, so filling only <c>$s1</c> painted " is requesting a trade" with the partner name
/// missing. Chat has always filled both (<c>SystemMessage.ReplacePlaceholders</c>); this is the same rule for a
/// modal that paints a sysstring directly.
/// </para>
/// </summary>
public static class InterludeSystemMsgTemplate
{
    /// <summary>Fills <paramref name="s1"/> / <paramref name="s2"/> and drops every remaining slot token.</summary>
    public static string Fill(string template, string s1, string s2 = "")
    {
        if (template == null)
            throw new ArgumentNullException(nameof(template));

        string text = FillSlot(template, 1, s1);
        text = FillSlot(text, 2, s2);
        // MakeFullSystemMsg passes "" for the slots it does not use; an unfilled token would print as "$s3".
        for (int i = 3; i <= 9; i++)
            text = FillSlot(text, i, "");
        return text;
    }

    private static string FillSlot(string text, int slot, string value)
    {
        string filled = value ?? "";
        return text.Replace("$s" + slot, filled).Replace("$c" + slot, filled);
    }
}
