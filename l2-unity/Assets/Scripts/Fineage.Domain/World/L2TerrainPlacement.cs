#if UNITY_EDITOR
using System;
using System.IO;
using UnityEngine;

/// <summary>
/// The one gate a map's placement passes before any terrain is built. The rule comes from the
/// metadata and the id, never from a name:
///
/// * <b>the <c>Location</c> line is always required.</b> A map without it is corrupt metadata and the
///   bake stops, naming the map and the file — a terrain silently built at the Unity origin is
///   exactly the bug this replaces.
/// * <b>if the id carries grid coordinates (<c>XX_YY</c>), <c>Location</c> is also checked against
///   them</b> (<see cref="L2TerrainTilePosition"/>). Disagreeing X/Y is corrupt metadata, not a tile
///   to place somewhere else.
/// * <b>if the id carries no grid coordinates, <c>Location</c> is the only source of position</b> and
///   there is nothing to check it against.
///
/// The login lobby is the current instance of the third case (256x256 sheet, X=-16384, Y=245760); it
/// is not a special case in this code, and any future off-grid map takes the same path.
/// </summary>
public static class L2TerrainPlacement
{
    /// <summary>
    /// Returns the map's world <c>Location</c>, or throws when the metadata cannot place it.
    /// </summary>
    /// <param name="tileId">Map id — <c>XX_YY</c> when it sits on the world grid; named in every error.</param>
    /// <param name="sourcePath">Metadata file the Location came from; named in every error.</param>
    /// <param name="hasLocation">Whether the metadata actually carried a <c>Location</c> line.</param>
    /// <param name="location">The parsed Location; only read when <paramref name="hasLocation"/> is true.</param>
    public static Vector3 RequireLocation(string tileId, string sourcePath, bool hasLocation, Vector3 location)
    {
        if (!hasLocation)
        {
            throw new InvalidDataException(
                "[Interlude terrain] " + tileId + ": metadata at '" + sourcePath + "' has no Location line. "
                + "Placement is never guessed — re-dump the tile with the tile importer.");
        }

        // Grid coordinates in the id are what make the grid check possible at all; an off-grid map
        // (the login lobby) has nothing to check against and its Location alone is the position.
        if (!L2TerrainTilePosition.TryParse(tileId, out _, out _))
            return location;

        return L2TerrainTilePosition.ValidatedLocationUu(tileId, location);
    }
}
#endif
