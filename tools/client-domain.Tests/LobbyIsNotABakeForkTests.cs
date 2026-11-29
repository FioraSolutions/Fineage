using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using Xunit;

namespace Fineage.Client.Domain.Tests;

/// <summary>
/// The bake must not grow a login branch. This is the in-suite half of the guard: it reads the
/// editor tile-bake sources and fails on a lobby-shaped fork. The broader menu/label rule (a
/// hardcoded map id in a <c>[MenuItem]</c>) is enforced by
/// <c>scripts/check-lobby-not-a-bake-fork.py</c>, which <c>scripts/ci-client-guards.sh</c> runs.
/// </summary>
public sealed class LobbyIsNotABakeForkTests
{
    static readonly string[] ScanRoots =
    {
        Path.Combine("l2-unity", "Assets", "Scripts", "Tools", "Terrain"),
        Path.Combine("l2-unity", "Assets", "Editor", "Terrain"),
    };

    static readonly (Regex Pattern, string Why)[] Forbidden =
    {
        (new Regex(@"\bisLoginLobby\b|\bisLoginMap\b|\bisLobby\b"), "lobby flag: a tile is a world input, not a pipeline mode"),
        (new Regex(@"\bBakeLobby\w*|\bBakeLogin\w*|\bFixLobby\w*"), "dedicated lobby bake step: the lobby must use the shared tile steps"),
        (new Regex("\"l2_lobby\"\\s*\\)"), "tile-id branch: resolve the package through L2InterludeWorldTileCatalog"),
        (new Regex(@"\b(?:tileId|tile)\s*[!=]=\s*""l2_lobby"""), "tile-id comparison: the lobby is not a special case"),
    };

    static string RepoRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir != null)
        {
            if (Directory.Exists(Path.Combine(dir.FullName, "l2-unity", "Assets", "Scripts", "Tools", "Terrain")))
                return dir.FullName;
            dir = dir.Parent;
        }

        throw new InvalidOperationException("repository root not found from " + AppContext.BaseDirectory);
    }

    [Fact]
    public void Tile_bake_code_has_no_lobby_login_fork()
    {
        string root = RepoRoot();
        var violations = new List<string>();
        int scanned = 0;

        foreach (string relative in ScanRoots)
        {
            string baseDir = Path.Combine(root, relative);
            Assert.True(Directory.Exists(baseDir), "scan root missing: " + baseDir);

            foreach (string file in Directory.GetFiles(baseDir, "*.cs", SearchOption.AllDirectories))
            {
                scanned++;
                string[] lines = File.ReadAllLines(file);
                for (int i = 0; i < lines.Length; i++)
                {
                    string line = lines[i];
                    if (line.Contains("lobby-fork-ok:", StringComparison.Ordinal))
                        continue;

                    foreach ((Regex pattern, string why) in Forbidden)
                    {
                        if (pattern.IsMatch(line))
                            violations.Add(Path.GetRelativePath(root, file) + ":" + (i + 1) + ": " + why + " -> " + line.Trim());
                    }
                }
            }
        }

        Assert.True(scanned > 0, "no bake sources scanned under " + string.Join(", ", ScanRoots));
        Assert.True(violations.Count == 0,
            "the tile bake must treat every world the same:\n  " + string.Join("\n  ", violations));
    }

    [Fact]
    public void Lobby_tile_resolves_to_its_package_not_to_a_hardcoded_output()
    {
        string root = RepoRoot();
        L2WorldTilePackage tile = L2InterludeWorldTileCatalog.Resolve(L2InterludeWorldTileCatalog.LobbyTileId, root);

        Assert.Equal("Lobby", tile.Package);
        Assert.True(File.Exists(tile.DumpPath), "missing dump " + tile.DumpPath);

        // A grid tile takes its package from the tile id; there is no per-tile table entry.
        string mapsDump = Path.Combine(root, "l2-unity", "docs", "interlude-ref", "world", "maps", "17_25.unr.json.gz");
        if (File.Exists(mapsDump))
        {
            L2WorldTilePackage grid = L2InterludeWorldTileCatalog.Resolve("17_25", root);
            Assert.Equal("17_25", grid.Package);
            Assert.False(grid.IsEnvPackage);
            Assert.Equal(mapsDump, grid.DumpPath);
        }
    }
}
