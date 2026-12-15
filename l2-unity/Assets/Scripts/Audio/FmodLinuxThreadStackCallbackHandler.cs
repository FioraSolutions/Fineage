using System;
using UnityEngine;

/// <summary>
/// FMOD platform callback handler (FMOD's official pre-initialize hook, assigned in
/// FMODStudioSettings → Default platform → Callback Handler).
///
/// On Linux the FMOD threads get small default stacks, and FMOD's debug callback
/// (RuntimeManager.DEBUG_CALLBACK → Debug.LogWarning, which captures a managed stack trace)
/// runs on those threads. During editor shutdown FMOD reports
/// "OutputALSA::updateMixer : Under-run detected", the callback overflows the thread stack and
/// Unity sometimes never exits, so the CI unity-playmode job hangs until its timeout (#2296).
/// FMOD's documented workaround is to give every FMOD thread a larger stack before the system
/// is initialized (FMOD.Thread.SetAttributes).
/// </summary>
[CreateAssetMenu(fileName = "FmodLinuxThreadStackCallbackHandler", menuName = "Fineage/Audio/FMOD Linux Thread Stack Callback Handler")]
public sealed class FmodLinuxThreadStackCallbackHandler : FMODUnity.PlatformCallbackHandler
{
    /// <summary>1 MiB per FMOD thread, the size FMOD recommends for this workaround.</summary>
    public const uint StackSizeBytes = 1024 * 1024;

    public override void PreInitialize(FMOD.Studio.System system, Action<FMOD.RESULT, string> reportResult)
    {
        if (!IsLinuxPlatform())
            return;

        for (int i = 0; i < (int)FMOD.THREAD_TYPE.MAX; i++)
        {
            var type = (FMOD.THREAD_TYPE)i;
            FMOD.RESULT result = FMOD.Thread.SetAttributes(
                type,
                FMOD.THREAD_AFFINITY.GROUP_DEFAULT,
                FMOD.THREAD_PRIORITY.DEFAULT,
                (FMOD.THREAD_STACK_SIZE)StackSizeBytes);
            reportResult(result, $"FMOD.Thread.SetAttributes({type}, stackSize={StackSizeBytes})");
        }
    }

    static bool IsLinuxPlatform()
    {
        switch (Application.platform)
        {
            case RuntimePlatform.LinuxEditor:
            case RuntimePlatform.LinuxPlayer:
            case RuntimePlatform.LinuxServer:
                return true;
            default:
                return false;
        }
    }
}
