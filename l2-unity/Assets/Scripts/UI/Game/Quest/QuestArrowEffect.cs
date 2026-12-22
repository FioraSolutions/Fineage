using UnityEngine;

/// <summary>
/// Retail quest arrow above the local player (Engine.dll UCanvas::DrawQuestArrow 0x10544600).
/// <list type="bullet">
/// <item>Emitter <c>LineageEffect.e_u088_a</c> spawned once, kept at retail DrawQuestArrow anchor
/// (<see cref="QuestArrowAnchor"/>), rotation = yaw of (target − pawn) with pitch/roll 0.
/// The questguide meshes point along their local <b>+X</b> (barbs at −X, thin tip at +X), so that yaw is applied as
/// <see cref="VectorUtils.UeXForwardYaw"/> — the shared UE X-forward → Unity Z-forward conversion (−90°).</item>
/// <item>|target − pawn| ≤ 128 UU (3D, DAT_108adda0): the arrow target is dropped (<see cref="QuestTargetService.ArriveArrow"/>),
/// the arrow emitter is removed and <c>e_u088_b</c> plays once at the same spot.</item>
/// <item>No arrow target: emitter removed.</item>
/// </list>
/// Both emitters come from the shared LineageEffect pipeline (L2EffectGenerator deco folders Data/Effects/e_u088_a|b, like e_u004_a).
/// A missing prefab throws once naming the path and the arrow stays off.
/// </summary>
public sealed class QuestArrowEffect : MonoBehaviour
{
    public const string ArrowPrefabPath = "Data/Effects/e_u088_a/e_u088_a";
    public const string ArrivePrefabPath = "Data/Effects/e_u088_b/e_u088_b";

    GameObject _arrowPrefab;
    GameObject _arrivePrefab;
    GameObject _arrow;
    bool _failed;

    void OnDestroy()
    {
        if (_arrow != null)
            Destroy(_arrow);
    }

    void LateUpdate()
    {
        if (_failed)
            return;

        PlayerEntity player = DomainPacketServices.LocalPlayer;
        if (player == null || !QuestTargetService.TryArrowTarget(out QuestTarget target))
        {
            Hide();
            return;
        }

        EnsurePrefabs();

        Vector3 targetWorld = VectorUtils.ConvertPosToUnity(new Vector3(target.X, target.Y, target.Z));
        Vector3 anchor = Anchor(player);
        // DrawQuestArrow tests |ArrowTarget − pawn| (pawn Location), not the raised draw point.
        Vector3 toTarget = targetWorld - anchor;
        if ((targetWorld - player.transform.position).magnitude / L2WorldUnits.UuToUnity <= QuestTargetService.ArriveUu)
        {
            QuestTargetService.ArriveArrow(target);
            Hide();
            PlayArrive(anchor);
            return;
        }

        if (_arrow == null)
        {
            _arrow = Instantiate(_arrowPrefab);
            _arrow.name = "QuestArrow_e_u088_a";
            Play(_arrow, oneShot: false);
        }

        _arrow.transform.SetPositionAndRotation(anchor, VectorUtils.UeXForwardYaw(toTarget));
    }

    /// <summary>DrawQuestArrow world position (same anchor as <see cref="LateUpdate"/>).</summary>
    public static Vector3 WorldDrawAnchor(PlayerEntity player) => Anchor(player);

    static Vector3 Anchor(PlayerEntity player)
    {
        if (player == null)
            throw new System.ArgumentNullException(nameof(player));

        if (player.Appearance == null)
        {
            if (player.Identity == null)
            {
                throw new System.InvalidOperationException(
                    "[QuestArrow] local player has no Identity; Appearance with CollisionHeight is required for DrawQuestArrow anchor.");
            }

            throw new System.InvalidOperationException(
                $"[QuestArrow] local player objectId={player.Identity.Id} has no Appearance; CollisionHeight is required for DrawQuestArrow anchor.");
        }

        return QuestArrowAnchor.WorldPositionFromFeet(player.transform.position, player.Appearance.CollisionHeight);
    }

    void EnsurePrefabs()
    {
        if (_arrowPrefab != null && _arrivePrefab != null)
            return;

        _failed = true;
        _arrowPrefab = Load(ArrowPrefabPath);
        _arrivePrefab = Load(ArrivePrefabPath);
        _failed = false;
    }

    static GameObject Load(string path)
    {
        GameObject prefab = Resources.Load<GameObject>(path);
        if (prefab == null)
            throw new InterludeDataMissingException("effect prefab", path, "Resources/" + path + ".prefab",
                "[QuestArrow] generate it with Unity -executeMethod L2EffectGeneratorWindow.GenerateQuestArrowCli.");
        return prefab;
    }

    void PlayArrive(Vector3 at)
    {
        GameObject fx = Instantiate(_arrivePrefab, at, Quaternion.identity);
        fx.name = "QuestArrow_e_u088_b";
        Play(fx, oneShot: true);
    }

    /// <summary>Arrow lives while there is a target (host-owned); the arrival burst ends with its authored streams.</summary>
    static void Play(GameObject fx, bool oneShot)
    {
        BaseEffect effect = fx.GetComponentInChildren<BaseEffect>(true);
        if (effect == null)
            throw new System.InvalidOperationException($"[QuestArrow] {fx.name} has no BaseEffect (regenerate with L2EffectGenerator).");
        if (oneShot)
            effect.BindLifetimeToAuthoredStreams();
        else
            effect.BindLifetimeToHost();
        effect.Play();
    }

    void Hide()
    {
        if (_arrow != null)
        {
            Destroy(_arrow);
            _arrow = null;
        }
    }
}
