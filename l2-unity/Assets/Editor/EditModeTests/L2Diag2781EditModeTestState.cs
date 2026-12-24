using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;

/// <summary>
/// EditMode isolation for <see cref="L2DiagPaths"/> / combat diag statics without *ForTests hooks in production scripts.
/// </summary>
internal static class L2Diag2781EditModeTestState
{
    public static void ResetDiagCache()
    {
        int unresolved = ReadL2DiagUnresolvedState();
        SetStatic(typeof(L2DiagPaths), "_diagState", unresolved);
        SetStatic(typeof(L2DiagPaths), "_cachedDiagDir", null);
        SetStatic(typeof(L2DiagPaths), "_loggedDiagDisabled", false);
        SetStatic(typeof(L2DiagPaths), "_testSimulateStandalonePlayer", false);
        SetStatic(typeof(L2DiagPaths), "_testTryCreateDirectory", null);
    }

    public static void SetSimulateStandalonePlayer(bool simulate) =>
        SetStatic(typeof(L2DiagPaths), "_testSimulateStandalonePlayer", simulate);

    public static void SetTryCreateDirectory(Func<string, bool> handler) =>
        SetStatic(typeof(L2DiagPaths), "_testTryCreateDirectory", handler);

    public static void ResetCombatTrace()
    {
        SetStatic(typeof(CombatTrace), "_enabled", null);
        SetStatic(typeof(CombatTrace), "_path", null);
        SetStatic(typeof(CombatTrace), "_mainThreadId", -1);
        ClearDictionaryField(typeof(CombatTrace), "DieWall", RequireGateField(typeof(CombatTrace)));
    }

    public static void ResetCombatDiag()
    {
        SetStatic(typeof(CombatDiag), "_enabled", null);
        SetStatic(typeof(CombatDiag), "_path", null);
        SetStatic(typeof(CombatDiag), "_mainThreadId", -1);
        ClearDictionaryField(typeof(CombatDiag), "Swings", RequireGateField(typeof(CombatDiag)));
    }

    static int ReadL2DiagUnresolvedState()
    {
        FieldInfo field = typeof(L2DiagPaths).GetField(
            "Unresolved", BindingFlags.Static | BindingFlags.NonPublic);
        if (field == null)
            throw new MissingFieldException(typeof(L2DiagPaths).FullName, "Unresolved");
        return (int)field.GetRawConstantValue();
    }

    static FieldInfo RequireGateField(Type type)
    {
        FieldInfo gateField = type.GetField("Gate", BindingFlags.Static | BindingFlags.NonPublic);
        if (gateField == null)
            throw new MissingFieldException(type.FullName, "Gate");
        return gateField;
    }

    static void SetStatic(Type type, string fieldName, object value)
    {
        FieldInfo field = type.GetField(fieldName, BindingFlags.Static | BindingFlags.NonPublic);
        if (field == null)
            throw new MissingFieldException(type.FullName, fieldName);
        field.SetValue(null, value);
    }

    static void ClearDictionaryField(Type type, string dictName, FieldInfo gateField)
    {
        FieldInfo dictField = type.GetField(dictName, BindingFlags.Static | BindingFlags.NonPublic);
        if (dictField == null)
            throw new MissingFieldException(type.FullName, dictName);
        object gate = gateField.GetValue(null);
        if (gate == null)
            throw new InvalidOperationException(type.FullName + "." + gateField.Name + " is null");
        object dictObject = dictField.GetValue(null);
        if (dictObject is not IDictionary dict)
            throw new InvalidOperationException(
                type.FullName + "." + dictName + " is not IDictionary: " + (dictObject?.GetType().FullName ?? "null"));
        lock (gate)
            dict.Clear();
    }
}