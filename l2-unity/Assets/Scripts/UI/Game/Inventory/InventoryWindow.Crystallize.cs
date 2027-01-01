using UnityEngine.UIElements;

public partial class InventoryWindow
{
    Button _crystallizeButton;

    void BindCrystallizeChrome()
    {
        _crystallizeButton = GetElementById("CrystallizeButton") as Button;
        RefreshCrystallizeButtonVisibility();
    }

    public void RefreshCrystallizeButtonVisibility()
    {
        if (_crystallizeButton == null)
            return;

        bool show = InterludeCrystallizeRules.HasCrystallizeAbility();
        _crystallizeButton.style.display = show ? DisplayStyle.Flex : DisplayStyle.None;
    }
}