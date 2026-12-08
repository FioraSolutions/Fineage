using UnityEngine;

/// <summary>
/// "Remember me" on the login screen: account and password saved in Unity PlayerPrefs
/// (local to this machine; plain text, no OS vault). PlayerPrefs never asks for a system password.
/// </summary>
public static class LoginRememberStore
{
    public const string AccountKey = "fineage.login.account";
    public const string PasswordKey = "fineage.login.password";

    /// <summary>True when a remembered account is stored; fills <paramref name="account"/> and <paramref name="password"/>.</summary>
    public static bool TryLoad(out string account, out string password)
    {
        account = PlayerPrefs.GetString(AccountKey, "");
        password = PlayerPrefs.GetString(PasswordKey, "");
        if (string.IsNullOrEmpty(account) && string.IsNullOrEmpty(password))
        {
            account = null;
            password = null;
            return false;
        }

        return true;
    }

    public static void Save(string account, string password)
    {
        PlayerPrefs.SetString(AccountKey, account ?? "");
        PlayerPrefs.SetString(PasswordKey, password ?? "");
        PlayerPrefs.Save();
    }

    public static void Clear()
    {
        PlayerPrefs.DeleteKey(AccountKey);
        PlayerPrefs.DeleteKey(PasswordKey);
        PlayerPrefs.Save();
    }
}
