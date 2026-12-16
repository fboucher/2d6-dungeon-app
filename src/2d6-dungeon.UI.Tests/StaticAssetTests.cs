using System.Text.RegularExpressions;
using c5m._2d6Dungeon.UI.Components;
using c5m._2d6Dungeon.UI.Components.Shared;

namespace c5m._2d6Dungeon.UI.Tests;

/// <summary>The library's static assets are loaded from _content/{assembly name}/ with relative URLs.</summary>
public partial class StaticAssetTests
{
    private const string AssetRoot = "_content/2d6-dungeon.UI/";

    private static IEnumerable<string> Referrers =>
        UiSources.Files("2d6-dungeon.UI", ".razor", ".js", ".css", ".cs")
            .Concat(UiSources.Files("2d6-dungeon-web-client", ".razor"));

    [Fact]
    public void The_asset_root_matches_the_assembly_name()
    {
        Assert.Equal(AssetRoot, $"_content/{typeof(Routes).Assembly.GetName().Name}/");
    }

    [Fact]
    public void Every_referenced_library_asset_exists_with_the_same_casing()
    {
        var assets = Directory.EnumerateFiles(UiSources.WebRoot, "*", SearchOption.AllDirectories)
            .Select(file => Path.GetRelativePath(UiSources.WebRoot, file).Replace('\\', '/'))
            .ToHashSet(StringComparer.Ordinal);

        var references = Referrers
            .SelectMany(file => AssetReference().Matches(File.ReadAllText(file)))
            .Select(match => match.Groups["path"].Value)
            .Where(path => path.Length > 0)    // the root alone, held in a C# constant
            .Distinct()
            .ToList();

        Assert.Contains("app.css", references);
        Assert.Contains("scripts/canvasTools.js", references);
        Assert.Contains("scripts/diceAnimation.js", references);
        Assert.Contains("scripts/diceThrow.js", references);
        Assert.Contains("sounds/dice-throw.wav", references);
        Assert.DoesNotContain(references, path =>
            // A folder is a prefix completed at run time, for example the dice images.
            path.EndsWith('/') ? !assets.Any(asset => asset.StartsWith(path, StringComparison.Ordinal))
                               : !assets.Contains(path));
    }

    // The old URLs resolved against the web host's own wwwroot, which no longer holds these files.
    [Fact]
    public void No_asset_is_referenced_without_the_asset_root()
    {
        Assert.Empty(Referrers
            .SelectMany(file => UnprefixedReference().Matches(File.ReadAllText(file))
                .Select(match => $"{Path.GetFileName(file)}: {match.Value}")));
    }

    [Fact]
    public void Every_dice_face_has_an_image()
    {
        foreach (var color in Enum.GetNames<Dice.DiceColor>())
        {
            for (var face = 0; face <= 6; face++)
            {
                Assert.True(File.Exists(Path.Combine(UiSources.WebRoot, "dice", $"{color}-dice{face}.png")),
                    $"{color}-dice{face}.png");
            }
        }
    }

    [GeneratedRegex(@"(?<![/\w])_content/2d6-dungeon\.UI/(?<path>[A-Za-z0-9_./-]*)")]
    private static partial Regex AssetReference();

    // A quoted or template-literal URL that starts at a folder of the library's wwwroot, in markup, script or C#.
    [GeneratedRegex("""(?:(?:src|href)=["']|`)/?(?:app\.css|(?:images|dice|scripts|sounds)/)|["']/?(?:images|dice|scripts|sounds)/|(?:src|href)=["']/_content/""")]
    private static partial Regex UnprefixedReference();
}
