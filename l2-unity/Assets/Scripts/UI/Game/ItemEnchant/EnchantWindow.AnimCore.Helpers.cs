using UnityEngine.UIElements;

public partial class EnchantWindow
{
    private void StartEnchantAnim(bool isSuccess)
    {
        StopEnchantAnim();
        UpdateControlsInteractivity(false);
        _animCoroutine = StartCoroutine(PlayEnchantAnimationCoroutine(isSuccess));
    }

    private void StopEnchantAnim()
    {
        if (_animCoroutine != null)
        {
            StopCoroutine(_animCoroutine);
            _animCoroutine = null;
        }

        if (_animElement != null)
        {
            _animElement.style.display = DisplayStyle.None;
            _animElement.style.backgroundImage = StyleKeyword.None;
        }
    }
}
