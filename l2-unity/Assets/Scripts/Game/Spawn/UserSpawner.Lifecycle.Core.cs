using System;
using UnityEngine;

public sealed partial class UserSpawner
{
    public UserSpawner(
        CharacterBuilder characterBuilder,
        AppearFadeService appearFade,
        L2PawnYaw pawnYaw)
    {
        _characterBuilder = characterBuilder;
        _appearFade = appearFade;
        _pawnYaw = pawnYaw;
    }
}
