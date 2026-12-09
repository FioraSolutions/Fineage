using System;

/// <summary>
/// The <c>m_bInUse</c> gate of <c>DialogBox.uc ShowDialog</c>.
/// <para>
/// The original holds one id and one set of callbacks: a second <c>ShowDialog</c> while a dialog is up logs
/// "Error!! DialogBox in Use" and refuses it. Callers must ask <see cref="TryBegin"/> <b>before</b> they write
/// their id and callbacks — writing first let a second caller silently steal the visible question, so the
/// player's OK answered for the wrong request (a trade request answering a party invite).
/// </para>
/// </summary>
public sealed class InterludeModalGate
{
    /// <summary>True while a question is on screen.</summary>
    public bool InUse { get; private set; }

    /// <summary>The id of the question that currently owns the dialog.</summary>
    public int Id { get; private set; } = -1;

    /// <summary>The style the owning question was raised with.</summary>
    public int Style { get; private set; } = -1;

    /// <summary>
    /// Claims the dialog for <paramref name="id"/> / <paramref name="style"/>.
    /// </summary>
    /// <returns>
    /// <c>false</c> when a question is already open. Nothing is written in that case, so the visible dialog
    /// keeps its own id, style and callbacks.
    /// </returns>
    public bool TryBegin(int id, int style)
    {
        if (InUse)
            return false;

        Id = id;
        Style = style;
        InUse = true;
        return true;
    }

    /// <summary>Releases the dialog after an answer, a cancel or a timeout.</summary>
    public void End()
    {
        InUse = false;
        Id = -1;
        Style = -1;
    }
}
