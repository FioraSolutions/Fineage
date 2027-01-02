using UnityEngine;
using UnityEngine.UIElements;

public abstract partial class L2UI : MonoBehaviour
{
    /// <summary>The HUD content container popup windows are added to.</summary>
    public VisualElement UiRoot => _rootVisualContainer;

    protected virtual void LoadUI()
    {
        _rootVisualContainer = _rootElement.Q<VisualElement>("UIContainer");
        _popupVisualContainer = _rootElement.Q<VisualElement>("UIContainerPopup");
        _tooltipVisualContainer = _rootElement.Q<VisualElement>("UIContainerTooltip");
        _slotVisualContainer = _rootElement.Q<VisualElement>("UIContainerSlot");
        _loadingElement = _rootElement.Q<VisualElement>("Loading");
    }

    public bool IsWindowContain(Vector2 vector2)
    {
        return _rootVisualContainer.worldBound.Contains(vector2);
    }

    public void StartLoading()
    {
        if (_loadingElement != null)
        {
            _loadingElement.style.display = DisplayStyle.Flex;
            _loadingElement.style.opacity = 1f;
        }
    }

    public void StopLoading()
    {
        SetTeleportOverlayVisible(false, 0f);
    }

    /// <summary>
    /// Legacy hook on the game HUD <c>Loading</c> element. In-world teleports use
    /// <see cref="TeleportFadeOverlay"/> (#3539); kept so <see cref="StopLoading"/> clears any stray state.
    /// </summary>
    public void SetTeleportOverlayVisible(bool visible, float opacity)
    {
        if (_loadingElement == null)
            return;

        if (!visible || opacity <= 0.001f)
        {
            _loadingElement.style.display = DisplayStyle.None;
            _loadingElement.style.opacity = 1f;
            return;
        }

        _loadingElement.style.display = DisplayStyle.Flex;
        _loadingElement.style.opacity = opacity < 0f ? 0f : opacity > 1f ? 1f : opacity;
    }

    public void SetHudVisible(bool visible)
    {
        if (_rootElement == null)
        {
            UIDocument document = GetComponent<UIDocument>();
            if (document != null)
            {
                _rootElement = document.rootVisualElement;
            }
        }

        if (_rootElement == null)
        {
            return;
        }

        _rootElement.style.visibility = visible ? Visibility.Visible : Visibility.Hidden;
        _rootElement.pickingMode = visible ? PickingMode.Position : PickingMode.Ignore;
    }
}
