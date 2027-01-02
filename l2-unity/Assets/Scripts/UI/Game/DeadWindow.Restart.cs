using Fineage.Net.Contract;
using UnityEngine;
using UnityEngine.UIElements;

public sealed partial class DeadWindow
{
    const int SysstringVillage = 372;
    const int SysstringSiegeHq = 373;
    const int SysstringClanHall = 374;
    const int SysstringCastle = 375;
    const int SysstringFixed = 465;

    bool _restartRequestPending;
    DieDto _pendingDie;

    Button _villageButton;
    Button _clanHallButton;
    Button _castleButton;
    Button _siegeHqButton;
    Button _fixedButton;

    public void ShowForDie(DieDto die)
    {
        _pendingDie = die;
        if (IsWindowBuilt)
            ApplyRestartButtons(die);
        ShowWindow();
    }

    public override void HideWindow()
    {
        _pendingDie = null;
        base.HideWindow();
    }

    void WireRestartButtons()
    {
        EnsureDeadWindowLocaleHook();
        _villageButton = _windowEle.Q<Button>("VillageButton");
        _clanHallButton = _windowEle.Q<Button>("ClanHallButton");
        _castleButton = _windowEle.Q<Button>("CastleButton");
        _siegeHqButton = _windowEle.Q<Button>("SiegeHqButton");
        _fixedButton = _windowEle.Q<Button>("FixedButton");

        RegisterRestartClick(_villageButton, ReviveRequestNetMsg.ReviveToVillage);
        RegisterRestartClick(_clanHallButton, ReviveRequestNetMsg.ReviveToClanHall);
        RegisterRestartClick(_castleButton, ReviveRequestNetMsg.ReviveToCastle);
        RegisterRestartClick(_siegeHqButton, ReviveRequestNetMsg.ReviveToSiegeHq);
        RegisterRestartClick(_fixedButton, DieRestartMenu.ReviveToFixedAction);

        if (_pendingDie != null)
            ApplyRestartButtons(_pendingDie);
    }

    void ApplyRestartButtons(DieDto die)
    {
        int flags = die != null ? die.RestartFlags : 0;
        SetButtonVisible(_villageButton, DieRestartMenu.ShowsVillage(flags), SysstringVillage);
        SetButtonVisible(_clanHallButton, DieRestartMenu.ShowsClanHall(flags), SysstringClanHall);
        SetButtonVisible(_castleButton, DieRestartMenu.ShowsCastle(flags), SysstringCastle);
        SetButtonVisible(_siegeHqButton, DieRestartMenu.ShowsSiegeHq(flags), SysstringSiegeHq);
        SetButtonVisible(_fixedButton, DieRestartMenu.ShowsFixed(flags), SysstringFixed);
        _restartRequestPending = false;
        SetRestartButtonsEnabled(true);
    }

    static void SetButtonVisible(Button button, bool visible, int sysstringId)
    {
        if (button == null)
            return;
        button.style.display = visible ? DisplayStyle.Flex : DisplayStyle.None;
        if (!visible)
            return;
        Label label = button.Q<Label>("ButtonLabel");
        if (label == null)
            return;
        if (!TryGetRestartSysstring(sysstringId, out string text))
            return;
        label.text = text;
    }

    static bool TryGetRestartSysstring(int sysstringId, out string text)
    {
        SysStringTable table = TablePacketServices.SysStrings;
        if (table == null)
        {
            Debug.LogError(
                "[DeadWindow] TablePacketServices.SysStrings is not loaded; sysstring "
                + sysstringId
                + " cannot be painted (table path=\""
                + InterludeButtonLabel.TablePath
                + "\").");
            text = null;
            return false;
        }

        text = table.Get(sysstringId);
        if (string.IsNullOrEmpty(text) || text.StartsWith("[text ", System.StringComparison.Ordinal))
        {
            Debug.LogError(
                "[DeadWindow] missing sysstring id="
                + sysstringId
                + " in table path=\""
                + InterludeButtonLabel.TablePath
                + "\".");
            return false;
        }

        return true;
    }

    void RegisterRestartClick(Button button, int reviveAction)
    {
        if (button == null)
            return;
        button.RegisterCallback<MouseUpEvent>(evt =>
        {
            if (_restartRequestPending)
                return;
            _restartRequestPending = true;
            SetRestartButtonsEnabled(false);
            ZoneCommands.Send(new RequestRestartPointCommand(reviveAction));
            HideWindow();
        }, TrickleDown.TrickleDown);
    }

    void SetRestartButtonsEnabled(bool enabled)
    {
        SetButtonEnabled(_villageButton, enabled);
        SetButtonEnabled(_clanHallButton, enabled);
        SetButtonEnabled(_castleButton, enabled);
        SetButtonEnabled(_siegeHqButton, enabled);
        SetButtonEnabled(_fixedButton, enabled);
    }

    static void SetButtonEnabled(Button button, bool enabled)
    {
        if (button == null)
            return;
        button.SetEnabled(enabled);
    }
}