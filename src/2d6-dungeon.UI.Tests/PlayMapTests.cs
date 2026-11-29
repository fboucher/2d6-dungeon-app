using System.Text.RegularExpressions;
using c5m._2d6Dungeon.UI.Components.Pages;

namespace c5m._2d6Dungeon.UI.Tests;

/// <summary>
/// What the play screen asks of the map script, and the rules of the style sheet that size the map
/// and the touch targets. Only a browser shows the layout they give.
/// </summary>
public class PlayMapTests
{
    private static readonly string[] MapScripts =
        ["onResize", "DrawRoom", "DrawDoor", "panViewport", "centerViewportOn", "resetViewport"];

    private static (string, object?) AdventureId(int id) => (nameof(Play.AdventureId), id);

    [Fact]
    public async Task The_first_drawing_keeps_the_current_room_in_view()
    {
        await using var page = new ComponentHost<Play>();

        await page.Render(AdventureId(1));

        var calls = page.Scripts.Calls.Select(call => call.Identifier).ToList();
        Assert.Equal(["onResize", "keepRoomInView", "onResize", "DrawRoom"], calls.Take(4));
        // The current room of the fake adventure: its column, row, width and height.
        Assert.Equal([FakeD6Service.RoomColumn(1), 0, 4, 4], page.Scripts.Calls[1].Args);
    }

    // The script repaints after it moves the viewport; drawing again from here would only add delay.
    [Theory]
    [InlineData("Pan left (←)", "panViewport")]
    [InlineData("Pan right (→)", "panViewport")]
    [InlineData("Pan up (↑)", "panViewport")]
    [InlineData("Pan down (↓)", "panViewport")]
    [InlineData("Center on current room", "centerViewportOn")]
    [InlineData("Reset view to origin", "resetViewport")]
    public async Task A_map_button_only_moves_the_viewport(string title, string script)
    {
        await using var page = new ComponentHost<Play>();
        await page.Render(AdventureId(1));
        var before = page.Scripts.Calls.Count;

        await page.Click(title);

        Assert.Equal([script], page.Scripts.Calls.Skip(before).Select(call => call.Identifier)
            .Where(MapScripts.Contains));
    }

    [Fact]
    public void The_style_sheet_alone_sizes_the_map_and_gives_its_touches_to_the_script()
    {
        var board = File.ReadAllText(Path.Combine(UiSources.Library, "Components", "Shared", "PlayBoard.razor"));

        Assert.Contains("<canvas id=\"dotCanvas\" class=\"map-canvas\"></canvas>", board);
        var rule = Rule(StyleSheet(), "canvas.map-canvas");
        Assert.Contains("width: 100%;", rule);
        Assert.Contains("height: clamp(240px, calc(100dvh - 102px), 800px);", rule);
        // Without a height the older web views understand, the canvas would grow with its own drawing.
        Assert.Contains("height: clamp(240px, calc(100vh - 102px), 800px);", rule);
        Assert.Contains("touch-action: none;", rule);
        Assert.Contains("flex: 0 1 800px;", Rule(StyleSheet(), ".map-view"));
    }

    [Fact]
    public void Touch_screens_get_large_targets_without_double_tap_zoom()
    {
        var css = StyleSheet();
        var start = css.IndexOf("@media (pointer: coarse)", StringComparison.Ordinal);
        Assert.True(start >= 0);
        var touch = css[start..css.IndexOf("/* New room wizard", StringComparison.Ordinal)];

        var buttons = Rule(touch, "fluent-dialog fluent-button, fluent-dialog button");
        Assert.Contains("min-width: 44px;", buttons);
        Assert.Contains("min-height: 44px;", buttons);
        Assert.Contains(".play-board fluent-button, .play-board button,", touch);
        Assert.Contains("touch-action: manipulation;", Rule(touch, ".play-board,\n    fluent-dialog"));
        // The narrow columns of the steppers grow with their buttons.
        Assert.Contains("min-width: 44px;", Rule(touch, ".shift-buttons"));
        Assert.Contains("min-width: max-content;", Rule(touch, ".map-pad"));
    }

    private static string StyleSheet() =>
        File.ReadAllText(Path.Combine(UiSources.WebRoot, "app.css")).ReplaceLineEndings("\n");

    /// <summary>The declarations of the rule whose selectors end with this text.</summary>
    private static string Rule(string css, string selectors)
    {
        var rule = Regex.Match(css, Regex.Escape(selectors) + @"\s*\{(?<body>[^}]*)\}");
        Assert.True(rule.Success, selectors);
        return rule.Groups["body"].Value;
    }
}
