using System.Collections;
using System.Reflection;
using System.Text.RegularExpressions;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

/// <summary>
/// #2718: Unity aborts nested coroutines without running outer finally — runtime streaming must
/// flatten loads and always release <c>_streamingBusy</c> for the active load session.
/// </summary>
public sealed class SceneLoaderRuntimeStreaming2718PlayModeTests
{
    const string FailedTile = "22_22";
    const BindingFlags InstanceAny = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;

    [UnityTest]
    public IEnumerator Start_coroutine_nested_exception_clears_streaming_busy()
    {
        MapTileStreamingEditModeTestHooks.Reset();
        System.Type sceneLoaderType = FindSceneLoaderType();
        Assert.IsNotNull(sceneLoaderType, "SceneLoader type must exist in loaded assemblies");

        var hostGo = new GameObject("SceneLoader2718PlayMode");
        var host = hostGo.AddComponent<SceneLoaderRuntimeStreaming2718PlayModeHost>();
        Component sceneLoader = hostGo.AddComponent(sceneLoaderType);

        SetField(sceneLoader, "_worldStreaming", true);
        SetField(sceneLoader, "_streamingBusy", false);

        MapTileStreamingEditModeTestHooks.ForceRuntimeTileLoadException(
            FailedTile,
            new System.InvalidOperationException("[PlayMode] forced runtime tile exception"));
        LogAssert.Expect(LogType.Exception, new Regex("forced runtime tile exception"));

        MethodInfo eventLoad = sceneLoaderType.GetMethod("EventLoadSWMap", InstanceAny);
        Assert.IsNotNull(eventLoad);
        Coroutine running = host.StartCoroutine((IEnumerator)eventLoad.Invoke(sceneLoader, new object[] { FailedTile }));

        float deadline = Time.realtimeSinceStartup + 5f;
        while (GetBool(sceneLoader, "_streamingBusy") && Time.realtimeSinceStartup < deadline)
            yield return null;

        Assert.IsFalse(GetBool(sceneLoader, "_streamingBusy"), "active load session must clear streaming busy");
        Assert.IsTrue(GetBool(sceneLoader, "_worldStreaming"));
        Assert.IsNotNull(running);

        MapTileStreamingEditModeTestHooks.Reset();
        Object.Destroy(hostGo);
    }

    sealed class SceneLoaderRuntimeStreaming2718PlayModeHost : MonoBehaviour
    {
    }

    static System.Type FindSceneLoaderType()
    {
        System.Reflection.Assembly[] assemblies = System.AppDomain.CurrentDomain.GetAssemblies();
        for (int i = 0; i < assemblies.Length; i++)
        {
            System.Type type = assemblies[i].GetType("SceneLoader");
            if (type != null)
                return type;
        }

        return null;
    }

    static void SetField(object target, string name, object value) =>
        target.GetType().GetField(name, InstanceAny)?.SetValue(target, value);

    static bool GetBool(object target, string name) =>
        (bool)target.GetType().GetField(name, InstanceAny).GetValue(target);
}