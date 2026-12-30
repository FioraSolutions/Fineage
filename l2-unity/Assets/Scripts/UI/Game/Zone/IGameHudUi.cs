using UnityEngine.UIElements;

/// <summary>Live in-game HUD <see cref="UIDocument"/> owned by <see cref="L2GameUI"/>.</summary>
public interface IGameHudUi
{
    bool TryGetHudDocument(out UIDocument document);
}