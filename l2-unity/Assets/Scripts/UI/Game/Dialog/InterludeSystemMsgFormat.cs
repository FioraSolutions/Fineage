using System;

/// <summary>
/// Interlude <c>MakeFullSystemMsg(GetSystemMessage(id), s1, s2)</c>: fill the sysstring the caller names and
/// leave no raw token in the painted text.
/// <para>
/// The table (<c>SystemMsg_Classic-eu.txt</c>) mixes two spellings for the same slot: the retail <c>$s1</c>
/// form and the <c>$c1</c> form the trade / party questions use
/// (<c>100 = "$c1 is requesting a trade. Do you wish to continue?"</c>,
/// <c>66 = "$c1 is inviting you to join a party…"</c>). The substitution itself lives in
/// <see cref="InterludeSystemMsgTemplate"/> so it is testable without the tables; this class adds the lookup
/// and the hard failure when a row is absent.
/// </para>
/// </summary>
public static class InterludeSystemMsgFormat
{
    /// <summary>The table every lookup runs against, named in the error when an id is absent.</summary>
    public const string TablePath = "StreamingAssets/Data/Meta/SystemMsg_Classic-eu.txt";

    /// <summary>
    /// The sysstring <paramref name="id"/> with <paramref name="s1"/> / <paramref name="s2"/> filled into
    /// both spellings of their slot and every other placeholder dropped.
    /// </summary>
    /// <exception cref="InterludeDataMissingException">
    /// The table is not loaded, or it has no row for <paramref name="id"/>. Both are hard failures: a
    /// question painted from a missing row is an empty dialog the player cannot answer.
    /// </exception>
    public static string Format(int id, string s1, string s2 = "")
    {
        SystemMessageTable table = TablePacketServices.SystemMessages;
        if (table == null || table.SystemMessages == null)
        {
            throw new InterludeDataMissingException(
                "systemmsg table", TablePath, TablePath,
                "TablePacketServices.SystemMessages is not loaded; systemmsg " + id + " cannot be rendered.");
        }

        SystemMessageDat message = table.GetSystemMessage(id);
        if (message == null || string.IsNullOrEmpty(message.Message))
        {
            throw new InterludeDataMissingException(
                "systemmsg", id.ToString(), TablePath,
                "The row is absent, so the question would paint nothing.");
        }

        return InterludeSystemMsgTemplate.Fill(message.Message, s1, s2);
    }
}
