namespace Fineage.Net.Contract
{
    /// <summary>Mobius <c>RadarControl</c> mapped to client model: <see cref="Show"/> is true for add, false for delete.</summary>
    public sealed class QuestDirectionNetMsg
    {
        public int QuestId { get; set; }
        /// <summary>Add radar target (wire <c>showRadar</c> 0). False = delete (wire 1).</summary>
        public bool Show { get; set; }
        public int X { get; set; }
        public int Y { get; set; }
        public int Z { get; set; }
    }

    /// <summary>Mobius <c>ExShowQuestMark</c>: the quest whose step just changed.</summary>
    public sealed class ShowQuestMarkNetMsg
    {
        public int QuestId { get; set; }
    }

    public enum TutorialUiKind : byte
    {
        ShowHtml = 1,
        CloseHtml = 2,
        QuestionMark = 3,
        EnableClientEvent = 4,
    }

    public sealed class TutorialUiNetMsg
    {
        public TutorialUiKind Kind { get; set; }
        public string Html { get; set; } = "";
        public int EventId { get; set; }
        public bool On { get; set; }
    }

    /// <summary>Mobius <c>RequestTutorialLinkHtml</c> / <c>RequestTutorialPassCmdToServer</c>: the link or command text.</summary>
    public sealed class RequestTutorialTextNetMsg
    {
        public string Text { get; set; } = "";
    }

    /// <summary>Mobius <c>RequestTutorialQuestionMark</c> (question number) / <c>RequestTutorialClientEvent</c> (event id).</summary>
    public sealed class RequestTutorialNumberNetMsg
    {
        public int Number { get; set; }
    }
}
