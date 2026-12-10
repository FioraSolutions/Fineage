using Fineage.Net.Contract;
using UnityEngine;
using UnityEngine.UIElements;

/// <summary>
/// Mobius tutorial packets. HTML pages go to <see cref="HtmlWindow"/>; the question mark is the retail HUD
/// button <c>TutorialBtnWnd</c> owned by <see cref="HudNotificationButtons"/> (the old 48x48 centre-screen
/// LineageDecos Q_t00 quad was a placeholder, not an Interlude window, and is removed).
/// </summary>
public sealed class TutorialQuestOverlay : MonoBehaviour
{
    private static TutorialQuestOverlay _instance;
    private UIDocument _document;
    private VisualElement _root;
    private VisualElement _htmlHost;

    private void Awake()
    {
        if (_instance == null)
        {
            _instance = this;
            TutorialPacketServices.Bind(this);
        }
        else
        {
            Destroy(this);
        }
    }

    private void OnDestroy()
    {
        if (_instance == this)
            _instance = null;
    }

    void EnsureUi()
    {
        if (_root != null)
            return;
        _document = gameObject.GetComponent<UIDocument>() ?? gameObject.AddComponent<UIDocument>();
        _root = new VisualElement { name = "TutorialOverlay" };
        _root.style.position = Position.Absolute;
        _root.style.left = 0;
        _root.style.right = 0;
        _root.style.top = 0;
        _root.style.bottom = 0;
        _root.pickingMode = PickingMode.Ignore;
        _document.rootVisualElement.Add(_root);

        _htmlHost = new VisualElement { name = "TutorialHtml" };
        _htmlHost.style.display = DisplayStyle.None;
        _htmlHost.style.width = 320;
        _htmlHost.style.minHeight = 120;
        _htmlHost.style.position = Position.Absolute;
        _htmlHost.style.left = Length.Percent(50);
        _htmlHost.style.top = 180;
        _root.Add(_htmlHost);
    }

    public void Apply(TutorialUiNetMsg msg)
    {
        EnsureUi();
        switch (msg.Kind)
        {
            case TutorialUiKind.ShowHtml:
                if (string.IsNullOrEmpty(msg.Html))
                {
                    Debug.LogError("[Tutorial] ShowHtml with empty body.");
                    return;
                }
                HtmlWindow html = GameWindowPacketServices.Html;
                if (html == null)
                {
                    Debug.LogError("[Tutorial] HtmlWindow is not bound.");
                    return;
                }
                // TutorialShowHtml: the window must remember the page source so link clicks go to
                // RequestTutorialLinkHtml, not to the NPC bypass path.
                html.ShowTutorial(msg.Html);
                break;
            case TutorialUiKind.CloseHtml:
                GameWindowPacketServices.Html?.HideWindow();
                break;
            case TutorialUiKind.QuestionMark:
                if (msg.On)
                {
                    HudNotificationButtons buttons = TutorialPacketServices.Buttons;
                    if (buttons == null)
                        Debug.LogError("[Tutorial] TutorialShowQuestionMark but HudNotificationButtons is not bound.");
                    else
                        buttons.ShowQuestionMark(msg.EventId);
                }
                break;
            case TutorialUiKind.EnableClientEvent:
                // Client flags hook for RequestTutorialClientEvent — stored for input bridge.
                QuestTutorialClientEvents.SetEnabled(msg.EventId, msg.On);
                break;
        }
    }
}
