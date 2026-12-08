using System;
using System.IO;
using System.Linq;
using Xunit;

namespace Fineage.Client.Domain.Tests;

public sealed class L2AssetPathCaseTests : IDisposable
{
    readonly string root = Path.Combine(Path.GetTempPath(), "l2-asset-case-" + Guid.NewGuid().ToString("N"));

    public L2AssetPathCaseTests() => Directory.CreateDirectory(root);

    public void Dispose() => Directory.Delete(root, true);

    string Touch(string relative)
    {
        string full = Path.Combine(root, relative);
        Directory.CreateDirectory(Path.GetDirectoryName(full)!);
        File.WriteAllBytes(full, new byte[] { 1 });
        return full;
    }

    [Fact]
    public void Dump_spelling_resolves_to_the_committed_folder_and_file_spelling()
    {
        Touch("Assets/Resources/Data/Textures/t_oren/OG_52.png");

        string resolved = L2AssetPathCase.Resolve(root, "Assets/Resources/Data/Textures/T_oren/og_52.png", out bool exists);

        Assert.True(exists);
        Assert.Equal("Assets/Resources/Data/Textures/t_oren/OG_52.png", resolved);
    }

    [Fact]
    public void Back_slashes_resolve_the_same_way()
    {
        Touch("Assets/Resources/Data/Textures/lobby_terrain_t/Height.Height.bmp");

        Assert.Equal(
            "Assets/Resources/Data/Textures/lobby_terrain_t/Height.Height.bmp",
            L2AssetPathCase.ResolveExisting(root, @"Assets\Resources\Data\Textures\Lobby_terrain_t\Height.Height.bmp"));
    }

    [Fact]
    public void Exact_spelling_is_kept_when_it_exists()
    {
        Touch("Assets/Resources/Data/Textures/T_Rune/PR_G03_4.png");

        Assert.Equal(
            "Assets/Resources/Data/Textures/T_Rune/PR_G03_4.png",
            L2AssetPathCase.ResolveExisting(root, "Assets/Resources/Data/Textures/T_Rune/PR_G03_4.png"));
    }

    [Fact]
    public void A_missing_file_is_reported_missing_and_the_path_is_left_as_written()
    {
        Touch("Assets/Resources/Data/Textures/lobby_terrain_t/H_M_04.png");

        string resolved = L2AssetPathCase.Resolve(root, "Assets/Resources/Data/Textures/Lobby_terrain_t/H_M_05.png", out bool exists);

        Assert.False(exists);
        Assert.Null(L2AssetPathCase.ResolveExisting(root, "Assets/Resources/Data/Textures/Lobby_terrain_t/H_M_05.png"));
        Assert.Equal("Assets/Resources/Data/Textures/lobby_terrain_t/H_M_05.png", resolved);
    }

    [Fact]
    public void A_missing_folder_leaves_the_rest_of_the_path_as_written()
    {
        Directory.CreateDirectory(Path.Combine(root, "Assets/Resources"));

        string resolved = L2AssetPathCase.Resolve(root, "assets/resources/Data/Textures/T_x/a.png", out bool exists);

        Assert.False(exists);
        Assert.Equal("Assets/Resources/Data/Textures/T_x/a.png", resolved);
    }

    [Fact]
    public void Two_entries_that_differ_only_by_case_are_an_error_unless_one_is_exact()
    {
        string a = Path.Combine(root, "t_oren");
        string b = Path.Combine(root, "T_Oren");
        Directory.CreateDirectory(a);
        Directory.CreateDirectory(b);
        if (Directory.GetDirectories(root).Length < 2)
            return; // case-insensitive disk cannot hold both

        InvalidOperationException error = Assert.Throws<InvalidOperationException>(
            () => L2AssetPathCase.Resolve(root, "T_OREN/x.png", out _));
        Assert.Contains("differ only by case", error.Message);

        Assert.Equal("T_Oren", L2AssetPathCase.Resolve(root, "T_Oren", out bool exact));
        Assert.True(exact);
    }

    [Fact]
    public void Committed_texture_folders_have_no_case_duplicates()
    {
        string dir = AppContext.BaseDirectory;
        while (dir != null && !Directory.Exists(Path.Combine(dir, "l2-unity", "Assets", "Resources", "Data", "Textures")))
            dir = Path.GetDirectoryName(dir);
        if (dir == null)
            throw new InvalidOperationException("repository root not found from " + AppContext.BaseDirectory);

        string textures = Path.Combine(dir, "l2-unity", "Assets", "Resources", "Data", "Textures");
        var duplicates = Directory.GetFileSystemEntries(textures)
            .Select(Path.GetFileName)
            .GroupBy(name => name, StringComparer.OrdinalIgnoreCase)
            .Where(group => group.Count() > 1)
            .Select(group => string.Join(" / ", group))
            .ToList();

        Assert.True(duplicates.Count == 0, "texture folders differ only by case: " + string.Join(", ", duplicates));
    }
}
