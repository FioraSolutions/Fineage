using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// The one placement rule for a user pawn (hero and remote share it). Three things stay separate:
/// the replicated root (server XYZ is authoritative; only Y may move onto the walk mesh within
/// <see cref="WorldGrounding.SnapToleranceMeters"/>), the collision capsule (never used to place), and the visual
/// feet offset (<see cref="PawnFeetProfile"/>, data per race, verified once after gear + animator init).
/// No skinned-mesh bounds, no gravity, no per-race branches. A missing ground is a reported state, not a default.
/// </summary>
public static class PawnPlacement
{
    public readonly struct Result
    {
        public readonly Vector3 Root;
        public readonly bool Grounded;
        public readonly float GroundY;

        public Result(Vector3 root, bool grounded, float groundY)
        {
            Root = root;
            Grounded = grounded;
            GroundY = groundY;
        }
    }

    /// <summary>
    /// Root = reference XZ at (walkable ground Y within tolerance of the reference Y) + the race's root-above-sole offset.
    /// With no ground the root keeps the reference (server) Y and <see cref="Result.Grounded"/> is false: the caller
    /// must keep the pawn pending and report it (<see cref="DescribeMissingGround"/>).
    /// </summary>
    public static Result Resolve(Vector3 referenceUnityPos, IList<float> walkableYs, float rootAboveSole)
    {
        if (WorldGrounding.TryPick(referenceUnityPos.y, walkableYs, out float groundY))
            return new Result(
                new Vector3(referenceUnityPos.x, groundY + rootAboveSole, referenceUnityPos.z), true, groundY);
        return new Result(referenceUnityPos, false, referenceUnityPos.y);
    }

    /// <summary>Error text naming the map tile, the L2 and Unity coordinates and the object.</summary>
    public static string DescribeMissingGround(int objectId, string name, Vector3 referenceUnityPos)
    {
        Vector3 l2 = VectorUtils.ConvertPosUnityToL2j(referenceUnityPos);
        return "[PawnPlacement] no walkable ground within " + WorldGrounding.SnapToleranceMeters.ToString("F1")
            + " m of server height for id=" + objectId + " name='" + name + "' tile=" + VectorUtils.GetSwMapName(l2)
            + " l2=(" + l2.x.ToString("F0") + "," + l2.y.ToString("F0") + "," + l2.z.ToString("F0") + ")"
            + " unity=(" + referenceUnityPos.x.ToString("F2") + "," + referenceUnityPos.y.ToString("F2") + ","
            + referenceUnityPos.z.ToString("F2") + "): the tile has no walkable collider at this XY (not streamed or missing)";
    }

    /// <summary>
    /// Height of the lowest foot bone (Foot / Toe0, never a Nub) above the root, in the pose the rig has right now.
    /// Hair, face, armor and weapon meshes are irrelevant here: only the skeleton is read.
    /// </summary>
    /// <summary>
    /// Lowest foot-bone height above the root across several samples of a locomotion clip (Wait on spawn).
    /// Caller should disable the <see cref="Animator"/> while sampling so poses are deterministic.
    /// </summary>
    public static bool TryMeasureLowestFootClearanceDuringClip(
        GameObject rootGo,
        AnimationClip clip,
        int samples,
        out float lowestClearance)
    {
        lowestClearance = 0f;
        if (rootGo == null || clip == null || samples < 1)
            return false;

        Transform root = rootGo.transform;
        float lowest = float.PositiveInfinity;
        bool found = false;
        int steps = samples;
        for (int i = 0; i <= steps; i++)
        {
            float t = clip.length * i / steps;
            clip.SampleAnimation(rootGo, t);
            if (!TryMeasureFootClearance(root, out float clearance))
                continue;
            if (!found || clearance < lowest)
            {
                lowest = clearance;
                found = true;
            }
        }

        if (!found)
            return false;
        lowestClearance = lowest;
        return true;
    }

    public static bool TryMeasureFootClearance(Transform root, out float clearance)
    {
        clearance = 0f;
        if (root == null)
            return false;

        bool found = false;
        float lowest = 0f;
        Transform[] all = root.GetComponentsInChildren<Transform>(true);
        for (int i = 0; i < all.Length; i++)
        {
            string n = all[i].name;
            if (string.IsNullOrEmpty(n) || n.IndexOf("Nub", System.StringComparison.Ordinal) >= 0)
                continue;
            bool foot = n.IndexOf("Toe0", System.StringComparison.Ordinal) >= 0
                || n.IndexOf("Foot", System.StringComparison.OrdinalIgnoreCase) >= 0;
            if (!foot)
                continue;
            float y = all[i].position.y - root.position.y;
            if (!found || y < lowest)
            {
                lowest = y;
                found = true;
            }
        }

        clearance = lowest;
        return found;
    }
}

/// <summary>
/// Visual feet offset per race: how far the pawn root sits above the sole. Data, not code: the import pivot of
/// every Interlude body is the sole (the hero stands on it), so the table is empty and the default is 0. A race whose
/// pivot is not the sole gets a row here, never a branch in the placement code.
/// </summary>
public static class PawnFeetProfile
{
    public const float DefaultRootAboveSoleMeters = 0f;
    public const float MinFootBoneClearanceMeters = -0.05f;
    public const float MaxFootBoneClearanceMeters = 0.25f;

    static readonly Dictionary<CharacterRaceAnimation, float> RootAboveSoleByRace =
        new Dictionary<CharacterRaceAnimation, float>();

    static readonly Dictionary<CharacterRaceAnimation, float> Verified =
        new Dictionary<CharacterRaceAnimation, float>();

    public static float RootAboveSole(CharacterRaceAnimation race)
    {
        return RootAboveSoleByRace.TryGetValue(race, out float v) ? v : DefaultRootAboveSoleMeters;
    }

    /// <summary>
    /// Once per race, after gear and animator init: the lowest foot bone must sit within a sole-sized band over the
    /// root. Outside it the import pivot is wrong for this race and the profile row is missing: logged by race, not hidden.
    /// </summary>
    public static bool VerifyOnce(CharacterRaceAnimation race, Transform root, out float clearance)
    {
        if (Verified.TryGetValue(race, out clearance))
            return clearance >= MinFootBoneClearanceMeters && clearance <= MaxFootBoneClearanceMeters;

        if (!PawnPlacement.TryMeasureFootClearance(root, out clearance))
        {
            Debug.LogError("[PawnFeetProfile] race=" + race + ": no Foot/Toe0 bone under '" + (root != null ? root.name : "null")
                + "'; the feet offset cannot be verified");
            Verified[race] = float.NaN;
            return false;
        }

        Verified[race] = clearance;
        bool ok = clearance >= MinFootBoneClearanceMeters && clearance <= MaxFootBoneClearanceMeters;
        if (!ok)
        {
            Debug.LogError("[PawnFeetProfile] race=" + race + ": lowest foot bone is " + clearance.ToString("F3")
                + " m above the root (allowed " + MinFootBoneClearanceMeters + ".." + MaxFootBoneClearanceMeters
                + "); the import pivot is not the sole, add a RootAboveSole row for this race");
        }

        return ok;
    }

    public static void ResetForTests()
    {
        Verified.Clear();
    }
}
