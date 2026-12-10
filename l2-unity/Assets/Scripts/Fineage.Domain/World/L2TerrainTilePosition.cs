#if UNITY_EDITOR
using System;
using UnityEngine;

/// <summary>
/// The one place a tile's UE2 world position comes from.
///
/// Interlude lays the world out on a fixed grid: every tile is 32,768 Unreal units across and the
/// tile origin is <c>20_18</c> at (16,384, 16,384) — one half-tile, because a terrain actor's
/// <c>Location</c> is its centre, not its corner. So the X/Y of a tile follow from its own id:
///
/// <code>
/// X = 16384 + (tileX - 20) * 32768
/// Y = 16384 + (tileY - 18) * 32768
/// </code>
///
/// Z is the terrain's centre height and is <b>not</b> derivable from the id: tiles sit at 131.65,
/// 157.65, 160.0, 160.65, 176.0, 176.65, 353.65 … depending on the tile's relief. It has to come
/// from the tile's own metadata, and a tile without it is an error rather than a guess.
///
/// Verified against every tile that carries a committed <c>Location</c> (31 tiles) and every
/// extract dump in <c>.work/lobby-extract</c> (109 tiles): X/Y match to the last unit, zero
/// exceptions.
/// </summary>
public static class L2TerrainTilePosition
{
    /// <summary>Width of one tile in UE2 units (also the grid pitch).</summary>
    public const float TileSizeUu = 32768f;

    /// <summary>Origin tile of Fineage's world grid.</summary>
    public const int OriginTileX = 20;
    public const int OriginTileY = 18;

    /// <summary>X/Y of the origin tile's centre, in UE2 units.</summary>
    public const float OriginUu = 16384f;

    /// <summary>Tile id → (X, Y) on the world grid, in UE2 units. Throws on a malformed id.</summary>
    public static Vector2 GridUu(string tileId)
    {
        if (!TryParse(tileId, out int tileX, out int tileY))
        {
            throw new ArgumentException(
                "[TerrainGrid] tile id '" + (tileId ?? "(null)") + "' is not XX_YY; the tile position cannot be derived.",
                nameof(tileId));
        }

        return new Vector2(
            OriginUu + (tileX - OriginTileX) * TileSizeUu,
            OriginUu + (tileY - OriginTileY) * TileSizeUu);
    }

    /// <summary>
    /// Tile id → full UE2 <c>Location</c>. X/Y come from <see cref="GridUu"/>; Z is the tile's own
    /// measured terrain height and must be supplied by the caller from the tile metadata.
    /// </summary>
    public static Vector3 LocationUu(string tileId, float heightUu)
    {
        Vector2 grid = GridUu(tileId);
        return new Vector3(grid.x, grid.y, heightUu);
    }

    /// <summary>
    /// Checks a <c>Location</c> read from tile metadata against the grid. A tile whose X/Y disagree
    /// with its own id is corrupt metadata, not a tile to place somewhere else, so this throws and
    /// names both numbers.
    /// </summary>
    public static Vector3 ValidatedLocationUu(string tileId, Vector3 locationUu)
    {
        Vector2 expected = GridUu(tileId);
        const float tolerance = 0.5f;
        if (Mathf.Abs(locationUu.x - expected.x) > tolerance || Mathf.Abs(locationUu.y - expected.y) > tolerance)
        {
            throw new InvalidOperationException(
                "[TerrainGrid] tile " + tileId + " Location=(" + locationUu.x + ", " + locationUu.y + ", "
                + locationUu.z + ") disagrees with its grid position ("
                + expected.x + ", " + expected.y + "). The tile metadata is wrong; re-dump it.");
        }

        return locationUu;
    }

    public static bool TryParse(string tileId, out int tileX, out int tileY)
    {
        tileX = 0;
        tileY = 0;
        if (string.IsNullOrEmpty(tileId))
            return false;
        int underscore = tileId.IndexOf('_');
        if (underscore <= 0 || underscore >= tileId.Length - 1)
            return false;
        return int.TryParse(tileId.Substring(0, underscore), out tileX)
            && int.TryParse(tileId.Substring(underscore + 1), out tileY);
    }
}
#endif
