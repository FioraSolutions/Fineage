using System;
using UnityEngine.UIElements;

/// <summary>English / Русский picker on the login screen (persists via <see cref="PlayerLanguage"/>).</summary>
public sealed class LoginLanguageSwitcher
{
    readonly VisualElement _root;
    OptionWndComboBox _combo;

    public LoginLanguageSwitcher(VisualElement loginRoot)
    {
        _root = loginRoot;
    }

    public void Mount()
    {
        if (_root == null)
            return;

        VisualElement host = _root.Q("LanguageRow");
        if (host == null)
            return;

        Label caption = host.Q<Label>("LanguageCaption");
        if (caption != null)
            L10nUiBinder.SetText(caption, "ui.login.language");

        VisualElement slot = host.Q("LanguageComboSlot");
        if (slot == null)
            return;

        _combo = new OptionWndComboBox(
            "LoginLanguageCombo",
            () => _root.panel != null ? _root.panel.visualTree : _root);
        slot.Add(_combo);
        RefreshChoices();
        _combo.SelectedIndexChanged += OnLanguageIndexChanged;
        FineageLocalization.LanguageChanged += RefreshChoices;
        _root.RegisterCallback<DetachFromPanelEvent>(_ =>
        {
            FineageLocalization.LanguageChanged -= RefreshChoices;
        });
    }

    void OnLanguageIndexChanged(int index)
    {
        string[] tags = PlayerLanguage.AvailableTags;
        if (index < 0 || index >= tags.Length)
            return;
        PlayerLanguage.SetTag(tags[index]);
        RefreshChoices();
    }

    void RefreshChoices()
    {
        if (_combo == null)
            return;
        string[] tags = PlayerLanguage.AvailableTags;
        int index = 0;
        for (int i = 0; i < tags.Length; i++)
        {
            if (tags[i] == PlayerLanguage.Tag)
            {
                index = i;
                break;
            }
        }

        _combo.SetChoices(FineageLocalization.DisplayLanguageNames(), index);
    }
}