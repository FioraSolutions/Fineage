using System.Reflection;
using NUnit.Framework;
using UnityEngine;

/// <summary>
/// EditMode harness for <see cref="UnityMainThreadDispatcher"/> and initialized sysstring bindings.
/// EditMode does not tick <c>MonoBehaviour.Update</c>; drain the queue after inventory publishes enqueue work.
/// </summary>
public static class EditModeMainThreadDispatcherHarness
{
    const BindingFlags StaticNonPublic = BindingFlags.Static | BindingFlags.NonPublic;
    const BindingFlags InstanceAny = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;

    public static UnityMainThreadDispatcher CaptureDispatcherBinding()
    {
        FieldInfo field = typeof(DispatcherPacketServices).GetField("_dispatcher", StaticNonPublic);
        Assert.IsNotNull(field, "DispatcherPacketServices._dispatcher not found");
        return (UnityMainThreadDispatcher)field.GetValue(null);
    }

    public static void RestoreDispatcherBinding(UnityMainThreadDispatcher previous)
    {
        FieldInfo field = typeof(DispatcherPacketServices).GetField("_dispatcher", StaticNonPublic);
        Assert.IsNotNull(field, "DispatcherPacketServices._dispatcher not found");
        field.SetValue(null, previous);
    }

    public static void ClearUnityMainThreadDispatcherStaticInstance()
    {
        FieldInfo instanceField = typeof(UnityMainThreadDispatcher).GetField("_instance", StaticNonPublic);
        Assert.IsNotNull(instanceField, "UnityMainThreadDispatcher._instance not found");
        instanceField.SetValue(null, null);
    }

    public static UnityMainThreadDispatcher InstallOn(GameObject host)
    {
        ClearUnityMainThreadDispatcherStaticInstance();
        UnityMainThreadDispatcher dispatcher = host.AddComponent<UnityMainThreadDispatcher>();
        DispatcherPacketServices.Bind(dispatcher: dispatcher);
        Assert.IsTrue(DispatcherPacketServices.Exists, "DispatcherPacketServices.Exists after EditMode install");
        return dispatcher;
    }

    /// <summary>EditMode does not tick <see cref="UnityMainThreadDispatcher.Update"/>; drain after enqueue.</summary>
    public static void Drain(UnityMainThreadDispatcher dispatcher)
    {
        Assert.IsNotNull(dispatcher);
        MethodInfo update = typeof(UnityMainThreadDispatcher).GetMethod("Update", InstanceAny);
        Assert.IsNotNull(update, "UnityMainThreadDispatcher.Update reflection failed");
        update.Invoke(dispatcher, null);
    }

    public static SysStringTable CaptureSysStringsBinding()
    {
        FieldInfo field = typeof(TablePacketServices).GetField("_sysStrings", StaticNonPublic);
        Assert.IsNotNull(field, "TablePacketServices._sysStrings not found");
        return (SysStringTable)field.GetValue(null);
    }

    public static void RestoreSysStringsBinding(SysStringTable previous)
    {
        FieldInfo field = typeof(TablePacketServices).GetField("_sysStrings", StaticNonPublic);
        Assert.IsNotNull(field, "TablePacketServices._sysStrings not found");
        field.SetValue(null, previous);
    }

    public static SysStringTable BindInitializedSysStrings()
    {
        var sysStrings = new SysStringTable();
        sysStrings.Initialize();
        FieldInfo field = typeof(TablePacketServices).GetField("_sysStrings", StaticNonPublic);
        Assert.IsNotNull(field, "TablePacketServices._sysStrings not found");
        field.SetValue(null, sysStrings);
        TablePacketServices.Bind(sysStrings: sysStrings);
        return sysStrings;
    }
}