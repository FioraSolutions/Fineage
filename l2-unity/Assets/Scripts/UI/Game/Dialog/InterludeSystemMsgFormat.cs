using UnityEngine;

/// <summary>
/// Interlude <c>MakeFullSystemMsg(GetSystemMessage(id), s1, s2)</c>: fill placeholders and leave no raw token.
/// Rows come from <see cref="SystemMessageTable.InterludeSystemMsgRelativePath"/> (C6 <c>systemmsg-e.dat</c>).
/// </summary>
public static class InterludeSystemMsgFormat
{
    /// <summary>The table every lookup runs against, named in errors when the table is not loaded.</summary>
    public const string TablePath = "StreamingAssets/" + SystemMessageTable.InterludeSystemMsgRelativePath;

    /// <summary>
    /// Fills <paramref name="id"/>'s message with <paramref name="s1"/> / <paramref name="s2"/> for both
    /// <c>$s1</c> and <c>$c1</c> spellings via <see cref="InterludeSystemMsgTemplate"/>.
    /// </summary>
    public static string Format(int id, string s1, string s2 = "")
    {
        SystemMessageTable table = TablePacketServices.SystemMessages;
        if (table == null)
        {
            Debug.LogError(
                "InterludeSystemMsgFormat: TablePacketServices.SystemMessages is not loaded; systemmsg "
                + id
                + " path=\""
                + TablePath
                + "\"");
            return "[text " + id + "]";
        }

        SystemMessageDat message = table.GetSystemMessage(id);
        string template = message != null ? message.Message : null;
        if (string.IsNullOrEmpty(template))
            return "[text " + id + "]";

        return InterludeSystemMsgTemplate.Fill(template, s1, s2);
    }
}