using System;

/// <summary>
/// The one validation of an enum value written in data (catalog JSON): only the exact enum member name is accepted.
/// <see cref="Enum.TryParse{TEnum}(string, bool, out TEnum)"/> also accepts numeric strings ("0", "1", " 2", "+1"),
/// which would silently map a wrong value onto a member; those are rejected here, like names-only validation in
/// scripts/gen-magic-skill-use-kinds.py validate().
/// </summary>
public static class ExactEnumName
{
    public static bool TryParse<TEnum>(string raw, out TEnum value) where TEnum : struct, Enum
    {
        value = default;
        if (string.IsNullOrEmpty(raw))
            return false;
        foreach (string name in Enum.GetNames(typeof(TEnum)))
        {
            if (string.Equals(name, raw, StringComparison.Ordinal))
            {
                value = (TEnum)Enum.Parse(typeof(TEnum), name);
                return Enum.IsDefined(typeof(TEnum), value);
            }
        }
        return false;
    }
}
