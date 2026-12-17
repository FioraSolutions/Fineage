using System;
using VContainer;

public partial class CharacterCreator
{
    LobbyPawnViewManipulator RequirePawnView()
    {
        if (_pawnViewCache != null)
            return _pawnViewCache;

        if (_lobbyScope == null)
        {
            throw new InvalidOperationException(
                "[CharacterCreator] RequirePawnView: lobby scope was not injected — LoginLifetimeScope did not register CharacterCreator.");
        }

        if (!_lobbyScope.TryResolve(out LobbyPawnViewManipulator view) || view == null)
        {
            throw new InvalidOperationException(
                "[CharacterCreator] RequirePawnView: LobbyPawnViewManipulator missing from login scope (Cameras prefab / LoginLifetimeScope).");
        }

        _pawnViewCache = view;
        return _pawnViewCache;
    }
}