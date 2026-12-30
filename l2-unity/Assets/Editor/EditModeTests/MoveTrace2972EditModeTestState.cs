using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using System.Reflection;

/// <summary>EditMode isolation for <see cref="MoveTrace2972"/> statics without *ForTests hooks in production.</summary>
internal static class MoveTrace2972EditModeTestState
{
    public static void Reset()
    {
        Type type = typeof(MoveTrace2972);
        FieldInfo gateField = RequireGate(type);
        object gate = gateField.GetValue(null);
        ClearList(type, "Buffer", gate);
        SetStatic(type, "_dropped", 0);
        SetStatic(type, "_clickId", 0);
        SetStatic(type, "_resolved", false);
        SetStatic(type, "_enabled", false);
        SetStatic(type, "_path", null);
        SetStatic(type, "_monoOriginTicks", Stopwatch.GetTimestamp());
    }

    public static int BufferedLineCount
    {
        get
        {
            Type type = typeof(MoveTrace2972);
            FieldInfo gateField = RequireGate(type);
            object gate = gateField.GetValue(null);
            IList buffer = (IList)GetField(type, "Buffer", gate);
            lock (gate)
                return buffer.Count;
        }
    }

    public static string[] CopyBufferedLines()
    {
        Type type = typeof(MoveTrace2972);
        FieldInfo gateField = RequireGate(type);
        object gate = gateField.GetValue(null);
        IList buffer = (IList)GetField(type, "Buffer", gate);
        lock (gate)
        {
            var copy = new string[buffer.Count];
            for (int i = 0; i < buffer.Count; i++)
                copy[i] = (string)buffer[i];
            return copy;
        }
    }

    static FieldInfo RequireGate(Type type)
    {
        FieldInfo gateField = type.GetField("Gate", BindingFlags.Static | BindingFlags.NonPublic);
        if (gateField == null)
            throw new MissingFieldException(type.FullName, "Gate");
        return gateField;
    }

    static object GetField(Type type, string name, object gate)
    {
        FieldInfo field = type.GetField(name, BindingFlags.Static | BindingFlags.NonPublic);
        if (field == null)
            throw new MissingFieldException(type.FullName, name);
        return field.GetValue(null);
    }

    static void SetStatic(Type type, string fieldName, object value)
    {
        FieldInfo field = type.GetField(fieldName, BindingFlags.Static | BindingFlags.NonPublic);
        if (field == null)
            throw new MissingFieldException(type.FullName, fieldName);
        field.SetValue(null, value);
    }

    static void ClearList(Type type, string listName, object gate)
    {
        IList list = (IList)GetField(type, listName, gate);
        lock (gate)
            list.Clear();
    }
}