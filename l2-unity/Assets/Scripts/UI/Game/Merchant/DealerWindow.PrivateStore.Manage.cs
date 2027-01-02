using UnityEngine;
using UnityEngine.UIElements;

/// <summary>Private-store setup chrome from Interlude <c>PrivateShopWnd.json</c> (message, package sale, manage footer).</summary>
public partial class DealerWindow
{
    const int SystemMsgEnterStoreMessage = 334;

    Button _stopButton;
    Button _messageButton;
    Toggle _checkBulk;
    Label _bottomCountText;
    VisualElement _footerButtons;
    int _privateStoreCartMax;

    void BindPrivateStoreManageChrome(VisualElement root)
    {
        if (_windowEle == null)
            return;

        _footerButtons = GetElementById("FooterButtons");
        _stopButton = (Button)GetElementById("StopButton");
        _messageButton = (Button)GetElementById("MessageButton");
        _checkBulk = (Toggle)GetElementById("CheckBulk");
        _bottomCountText = (Label)GetElementById("BottomCountText");

        if (_stopButton != null)
            _stopButton.RegisterCallback<ClickEvent>(_ => OnPrivateStoreStopClicked());
        if (_messageButton != null)
            _messageButton.RegisterCallback<ClickEvent>(_ => PromptPrivateStoreMessage());
        if (_checkBulk != null)
        {
            _checkBulk.RegisterValueChangedCallback(evt =>
                SetPrivateStorePackaged(evt.newValue ? 1 : 0));
        }

        ApplyPrivateStoreManageChromeVisibility();
    }

    public void SetPrivateStoreCartMax(int max) => _privateStoreCartMax = max < 0 ? 0 : max;

    void ApplyPrivateStoreManageChromeVisibility()
    {
        bool manage = IsManageStoreSetup(_productType);
        bool manageSell = _productType == ProductType.PrivateStoreManageSell;

        SetChromeShown(_footerButtons, true);
        if (_footerButtons != null)
        {
            if (manage)
                _footerButtons.AddToClassList("il-native-dealer-footer-manage");
            else
                _footerButtons.RemoveFromClassList("il-native-dealer-footer-manage");
        }

        SetChromeShown(_stopButton, manage);
        SetChromeShown(_messageButton, manage);
        SetChromeShown(_checkBulk, manageSell);
        SetChromeShown(_bottomCountText, manage);
        SetChromeShown(GetElementById("CloseButton"), !manage);

        if (_checkBulk != null && manageSell)
            _checkBulk.SetValueWithoutNotify(_privateStorePackaged > 0);

        if (_checkBulk != null && TryGetSysstring(DealerWindowCatalog.SysstringPackageSale, out string bulk))
        {
            Label bulkLabel = _checkBulk.Q<Label>("CheckBulkLabel");
            if (bulkLabel != null)
                bulkLabel.text = bulk;
        }

        if (manage)
            ApplyPrivateStoreManageButtonLabels();
        else
            ApplyOkCancelLabels();

        RefreshPrivateStoreBottomCount();
    }

    static void SetChromeShown(VisualElement element, bool shown)
    {
        if (element == null)
            return;
        if (shown)
            element.RemoveFromClassList("il-native-ui-hidden");
        else
            element.AddToClassList("il-native-ui-hidden");
    }

    void ApplyPrivateStoreManageButtonLabels()
    {
        try
        {
            InterludeButtonLabel.Apply(_stopButton, DealerWindowCatalog.SysstringPrivateStoreAbort, "DealerWindow");
            InterludeButtonLabel.Apply(_messageButton, DealerWindowCatalog.SysstringPrivateStoreMessageBtn, "DealerWindow");
            InterludeButtonLabel.Apply(
                (Button)GetElementById("SuccessButton"),
                DealerWindowCatalog.SysstringPrivateStoreStart,
                "DealerWindow");
        }
        catch (InterludeDataMissingException ex)
        {
            Debug.LogError("[DealerWindow] " + ex.Message);
        }
    }

    void PromptPrivateStoreMessage()
    {
        DialogBoxWindow dialog = DialogBoxPacketServices.Ensure();
        string prompt = ResolveSystemMessage(SystemMsgEnterStoreMessage);
        bool shown = dialog.ShowTextEdit(
            DialogBoxIds.EditShopMessage,
            prompt,
            _privateStoreMessage,
            DealerWindowCatalog.PrivateStoreMessageMaxLength,
            defaultOkOnEnter: true,
            OnPrivateStoreMessageChosen,
            _ => { });
        if (!shown)
            Debug.LogError("[PrivateStore] message dialog refused (DialogBox in use).");
    }

    static string ResolveSystemMessage(int id)
    {
        SystemMessageTable table = TablePacketServices.SystemMessages;
        if (table == null)
        {
            Debug.LogError("[PrivateStore] SystemMessages table is not loaded for id=" + id);
            return "[text systemmsg " + id + "]";
        }

        SystemMessageDat row = table.GetSystemMessage(id);
        string text = row != null ? row.Message : null;
        if (string.IsNullOrEmpty(text) || text.StartsWith("[text ", System.StringComparison.Ordinal))
        {
            Debug.LogError("[PrivateStore] missing system message id=" + id);
            return "[text systemmsg " + id + "]";
        }

        return text;
    }

    void OnPrivateStoreMessageChosen(int id, string message)
    {
        SetPrivateStoreMessage(message ?? "");
    }

    void OnPrivateStoreStopClicked()
    {
        ZoneCommands.Send(new RequestPrivateStoreQuitCommand());
        HideWindow();
    }

    public void RefreshPrivateStoreBottomCount()
    {
        if (_bottomCountText == null || !IsManageStoreSetup(_productType))
            return;

        int count = _listSell?.Count ?? 0;
        if (_privateStoreCartMax > 0)
            _bottomCountText.text = "(" + count + "/" + _privateStoreCartMax + ")";
        else
            _bottomCountText.text = "(" + count + ")";
    }

    public void ApplyPrivateStoreWindowTitle(bool packaged, string sellerSuffix)
    {
        if (!TryGetSysstring(DealerWindowCatalog.SysstringPrivateStoreTitle, out string baseTitle))
            return;

        int modeId = _productType switch
        {
            ProductType.PrivateStoreManageSell => DealerWindowCatalog.SysstringPrivateStoreSellMode,
            ProductType.PrivateStoreManageBuy => DealerWindowCatalog.SysstringPrivateStoreBuyMode,
            ProductType.PrivateStorePurchase when packaged => DealerWindowCatalog.SysstringPackageSale,
            ProductType.PrivateStorePurchase => DealerWindowCatalog.SysstringPrivateStoreSellMode,
            ProductType.PrivateStoreSellTo => DealerWindowCatalog.SysstringPrivateStoreBuyMode,
            _ => 0,
        };

        if (modeId > 0 && TryGetSysstring(modeId, out string mode))
        {
            string title = baseTitle + "(" + mode + ")";
            if (!string.IsNullOrEmpty(sellerSuffix))
                title += " - " + sellerSuffix;
            InterludeWindowTitleChrome.SetRuntimeWindowTitle(_windowEle, title);
        }
        else
            ApplyWindowTitleSysstring(_titleSysstringId > 0 ? _titleSysstringId : DealerWindowCatalog.SysstringPrivateStoreTitle);
    }
}