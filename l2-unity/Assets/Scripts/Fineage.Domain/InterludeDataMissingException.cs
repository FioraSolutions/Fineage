using System;

/// <summary>
/// A piece of Interlude data the client must have is absent: a sysstring, a system message, an item
/// template, a window layout or a control inside it.
/// <para>
/// This is a hard failure, not a warning. The rule is "no silent fallbacks": a question that would paint
/// " is requesting a trade" or a button with no face is a bug, and the error has to name the id and the
/// file it was looked up in so it can be fixed from the log alone. Callers do not catch it to carry on
/// with a placeholder — the apply pump logs the exception and the frame that raised it is dropped.
/// </para>
/// </summary>
public sealed class InterludeDataMissingException : Exception
{
    /// <summary>What kind of data is missing (<c>systemmsg</c>, <c>sysstring</c>, <c>control</c>, ...).</summary>
    public string DataKind { get; }

    /// <summary>The id or control path that was requested.</summary>
    public string DataId { get; }

    /// <summary>The file, table or window the lookup ran against.</summary>
    public string DataSource { get; }

    public InterludeDataMissingException(string kind, string id, string source, string detail = null)
        : base(
            "Interlude data missing: " + (kind ?? "data")
            + " id='" + (id ?? "") + "'"
            + " in '" + (source ?? "") + "'"
            + (string.IsNullOrEmpty(detail) ? "." : ". " + detail))
    {
        DataKind = kind ?? "";
        DataId = id ?? "";
        DataSource = source ?? "";
    }
}
