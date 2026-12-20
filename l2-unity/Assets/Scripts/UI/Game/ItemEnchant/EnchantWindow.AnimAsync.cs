using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;

public partial class EnchantWindow
{
    private const float LoadingPhaseSeconds = 0.75f;
    private const float ResultPhaseSeconds = 0.70f;

    private IEnumerator PlayEnchantAnimationCoroutine(bool isSuccess)
    {
        if (_animElement != null)
        {
            _animElement.style.display = DisplayStyle.Flex;
            _animElement.BringToFront();
        }

        yield return PlayFrameSequence(_loadingAnimWaitPng, LoadingPhaseSeconds);

        PlayEnchantResultSound(isSuccess);

        if (isSuccess)
        {
            ApplySuccessFeedback(_selectItem);
            yield return PlayFrameSequence(_loadingAnimSuccessPng, ResultPhaseSeconds);
        }
        else
        {
            ApplyFailureFeedback(_selectItem);
            yield return PlayFrameSequence(_loadingAnimFailPng, ResultPhaseSeconds);
        }

        if (_animElement != null)
            _animElement.style.display = DisplayStyle.None;

        _animCoroutine = null;
        bool shouldClose = _state.FinishAnimation();
        ItemEnchantPacketServices.ReleaseInventoryReveal();
        if (shouldClose)
            CloseFromServer();
    }

    private IEnumerator PlayFrameSequence(List<Texture2D> frames, float durationSeconds)
    {
        if (_animElement == null || frames == null || frames.Count == 0)
        {
            if (durationSeconds > 0f)
                yield return new WaitForSeconds(durationSeconds);
            yield break;
        }

        float frameDelay = durationSeconds / frames.Count;
        for (int i = 0; i < frames.Count; i++)
        {
            if (_animElement != null && frames[i] != null)
                _animElement.style.backgroundImage = new StyleBackground(frames[i]);
            yield return new WaitForSeconds(frameDelay);
        }
    }

    private static void PlayEnchantResultSound(bool isSuccess)
    {
        if (AudioPacketServices.Audio == null)
            return;

        string soundToken = InterludeItemEnchantWnd.ResultSoundToken(isSuccess);
        AudioPacketServices.Audio.PlayUISound(soundToken);
    }
}
