using System;
using System.Collections;
using System.IO;
using UnityEngine;
using UnityEngine.UIElements;

public sealed partial class InterludeSplashPlayer : MonoBehaviour
{
    static string ReadShotPath()
    {
        try
        {
            if (!File.Exists(ShotPathFile))
                return null;
            string path = File.ReadAllText(ShotPathFile).Trim();
            return string.IsNullOrEmpty(path) ? null : path;
        }
        catch (IOException)
        {
            return null;
        }
    }

    void Update()
    {
        if (_dismissed)
            return;
        if (_pendingDismiss)
        {
            TryCompleteDismiss();
            return;
        }

        if (Time.unscaledTime - _shownAt < SkipLockSeconds)
            return;
        if (PollInput.AnyKeyOrMouseDown)
            RequestDismiss();
        if (InterludeLoginProof.IsArmed)
            RequestDismiss();
    }

    void RequestDismiss()
    {
        if (_dismissed)
            return;
        _pendingDismiss = true;
        TryCompleteDismiss();
    }

    void TryCompleteDismiss()
    {
        if (_dismissed || !_pendingDismiss)
            return;

        if (!LoginPresentationGate.HasStartupFailed && !AppFlow.IsFrontEndEnvironmentReady)
            return;

        Dismiss();
    }

    void OnPointer(PointerDownEvent evt)
    {
        if (Time.unscaledTime - _shownAt < SkipLockSeconds)
            return;
        RequestDismiss();
        evt.StopPropagation();
    }

    void OnKey(KeyDownEvent evt)
    {
        if (Time.unscaledTime - _shownAt < SkipLockSeconds)
            return;
        RequestDismiss();
        evt.StopPropagation();
    }

    void NotifyOpeningCompleteOnce()
    {
        if (_openingNotified)
            return;
        _openingNotified = true;
        LoginOpeningPresentation.NotifySplashFinished();
    }

    void Dismiss()
    {
        _dismissed = true;
        NotifyOpeningCompleteOnce();
        if (_overlay != null && _overlay.parent != null)
            _overlay.RemoveFromHierarchy();
        _overlay = null;
        LoginSplashMusicBridge.Stop?.Invoke();
        if (this != null)
            Destroy(gameObject);
    }

    void OnDestroy()
    {
        NotifyOpeningCompleteOnce();
        if (_overlay != null && _overlay.parent != null)
            _overlay.RemoveFromHierarchy();
    }
}