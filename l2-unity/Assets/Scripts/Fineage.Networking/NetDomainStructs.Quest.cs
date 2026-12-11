using System;


/// <summary>
/// Fineage Net payload rows shared by the Net domain mapping.
/// Engine-free: no UnityEngine references.
/// </summary>

public struct NetIdCount
{
    public int Id;
    public int Count;
}

public struct NetNpcHtml
{
    public int NpcObjectId;
    public int NpcId;
    public string Html;
    public int ItemId;
}

public struct NetQuestDialog
{
    public int NpcObjectId;
    public int NpcId;
    public int QuestId;
    public string Hook;
    public string Event;
    public string Html;
}
