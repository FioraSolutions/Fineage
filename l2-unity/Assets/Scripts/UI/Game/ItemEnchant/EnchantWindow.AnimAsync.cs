using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;

public partial class EnchantWindow
{
    private IEnumerator PlayEnchantAnimationCoroutine(bool isSuccess)
    {
        if (_animElement != null)
        {
            _animElement.BringToFront();
            _animElement.style.display = DisplayStyle.Flex;
        }

        yield return PlayFrameSequenceCoroutine(_loadingAnimWaitPng, WaitAnimDuration);

        PlayEnchantResultSound(isSuccess);
        if (isSuccess)
        {
            SetResultTextSuccess(_selectItem);
            yield return PlayFrameSequenceCoroutine(_loadingAnimSuccessPng, ResultAnimDuration);
        }
        else
        {
            SetResultTextFail();
            if (_selectItem != null)
                SetSelectedCellCrystal(_selectItem.GetItemGrade());
            yield return PlayFrameSequenceCoroutine(_loadingAnimFailPng, ResultAnimDuration);
        }

        if (_animElement != null)
        {
            _animElement.style.display = DisplayStyle.None;
            _animElement.style.backgroundImage = StyleKeyword.None;
        }

        _animCoroutine = null;
        ItemEnchantPacketServices.ReleaseInventoryReveal();
        bool shouldClose = _session.PendingCloseFromServer;
        _session.CompleteAnimation();
        if (shouldClose)
        {
            CloseFromServer();
        }
        else
        {
            RepopulateEnchantGridAfterResult();
            UpdateControlsInteractivity(true);
        }
    }

    private IEnumerator PlayFrameSequenceCoroutine(List<Texture2D> frames, float totalDuration)
    {
        if (_animElement == null || frames == null || frames.Count == 0)
        {
            if (totalDuration > 0f)
                yield return new WaitForSecondsRealtime(totalDuration);
            yield break;
        }

        float frameDuration = totalDuration > 0f ? totalDuration / frames.Count : 0.016f;
        for (int i = 0; i < frames.Count; i++)
        {
            Texture2D frame = frames[i];
            if (frame != null)
                _animElement.style.backgroundImage = new StyleBackground(frame);
            yield return new WaitForSecondsRealtime(frameDuration);
        }
    }
}
