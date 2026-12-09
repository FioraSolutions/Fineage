using NUnit.Framework;
using UnityEngine;

/// <summary>
/// "Remember me" persists the account and password in PlayerPrefs only.
/// </summary>
public sealed class LoginRememberStoreEditModeTests
{
    bool _hadAccount;
    bool _hadPassword;
    string _savedAccount;
    string _savedPassword;

    [SetUp]
    public void SetUp()
    {
        _hadAccount = PlayerPrefs.HasKey(LoginRememberStore.AccountKey);
        _hadPassword = PlayerPrefs.HasKey(LoginRememberStore.PasswordKey);
        _savedAccount = PlayerPrefs.GetString(LoginRememberStore.AccountKey, "");
        _savedPassword = PlayerPrefs.GetString(LoginRememberStore.PasswordKey, "");
        LoginRememberStore.Clear();
    }

    [TearDown]
    public void TearDown()
    {
        LoginRememberStore.Clear();
        if (_hadAccount)
            PlayerPrefs.SetString(LoginRememberStore.AccountKey, _savedAccount);
        if (_hadPassword)
            PlayerPrefs.SetString(LoginRememberStore.PasswordKey, _savedPassword);
        PlayerPrefs.Save();
    }

    [Test]
    public void Save_then_load_returns_account_and_password()
    {
        LoginRememberStore.Save("localplay", "p@ss word");
        string account;
        string password;
        Assert.IsTrue(LoginRememberStore.TryLoad(out account, out password));
        Assert.AreEqual("localplay", account);
        Assert.AreEqual("p@ss word", password);
    }

    [Test]
    public void Save_overwrites_the_previous_values()
    {
        LoginRememberStore.Save("first", "one");
        LoginRememberStore.Save("second", "two");
        string account;
        string password;
        Assert.IsTrue(LoginRememberStore.TryLoad(out account, out password));
        Assert.AreEqual("second", account);
        Assert.AreEqual("two", password);
    }

    [Test]
    public void Clear_drops_account_and_password_together()
    {
        LoginRememberStore.Save("localplay", "localplay1");
        LoginRememberStore.Clear();

        Assert.IsFalse(PlayerPrefs.HasKey(LoginRememberStore.AccountKey));
        Assert.IsFalse(PlayerPrefs.HasKey(LoginRememberStore.PasswordKey));
        string account;
        string password;
        Assert.IsFalse(LoginRememberStore.TryLoad(out account, out password));
        Assert.IsNull(account);
        Assert.IsNull(password);
    }

    [Test]
    public void Nothing_saved_means_nothing_to_load()
    {
        string account;
        string password;
        Assert.IsFalse(LoginRememberStore.TryLoad(out account, out password));
    }
}
