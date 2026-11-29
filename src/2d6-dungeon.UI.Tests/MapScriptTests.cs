using Jint;

namespace c5m._2d6Dungeon.UI.Tests;

/// <summary>
/// The map script, run against a small stand-in for the browser: what it repaints and how it moves
/// the viewport. Only a browser shows the layout and what a real finger does.
/// </summary>
public class MapScriptTests
{
    // A room at column 4, row 3, of 5 by 2 squares of 30 pixels.
    private const string RoomWalls = "120,90,150,60";

    private static Engine Map(int width = 600, int height = 500, bool playMap = true)
    {
        var engine = new Engine();
        engine.Execute(File.ReadAllText(Path.Combine(UiSources.SourceRoot, "2d6-dungeon.UI.Tests", "MapBrowser.js")));
        engine.Execute(File.ReadAllText(Path.Combine(UiSources.WebRoot, "scripts", "canvasTools.js")));
        engine.Execute($"showCanvas({width}, {height}, {(playMap ? "true" : "false")}); onResize(); DrawRoom(4, 3, 5, 2, true, false);");
        return engine;
    }

    private static string Text(Engine engine, string expression) => engine.Evaluate(expression).AsString();

    private static double Number(Engine engine, string expression) => engine.Evaluate(expression).AsNumber();

    private static bool True(Engine engine, string expression) => engine.Evaluate(expression).AsBoolean();

    [Fact]
    public void A_resized_map_is_repainted_in_full_at_the_pixel_ratio()
    {
        var map = Map();

        map.Execute("sizeCanvas(700, 400);");

        Assert.Equal(RoomWalls, Text(map, "walls()"));
        Assert.Equal(1400, Number(map, "map.width"));
        Assert.Equal(800, Number(map, "map.height"));
        Assert.Equal(2, Number(map, "map.scale"));
        // A size written into the style would stop CSS from resizing the map.
        Assert.True(True(map, "Object.keys(map.style).length === 0"));
    }

    [Fact]
    public void A_window_resize_keeps_the_rooms()
    {
        var map = Map();
        map.Execute("map.rectangles = []; window.devicePixelRatio = 1.5;");

        map.Execute("dispatch('resize', {});");

        Assert.Equal(RoomWalls, Text(map, "walls()"));
        Assert.Equal(900, Number(map, "map.width"));
    }

    [Fact]
    public void A_map_drawn_while_hidden_shows_its_rooms_when_its_tab_is_shown()
    {
        var map = Map(0, 0);
        map.Execute("map.rectangles = [];");

        map.Execute("sizeCanvas(600, 500);");

        Assert.Equal(RoomWalls, Text(map, "walls()"));
    }

    [Fact]
    public void A_new_drawing_forgets_the_shapes_of_the_one_before()
    {
        var map = Map();

        map.Execute("onResize(); DrawRoom(1, 1, 2, 2); sizeCanvas(500, 500);");

        Assert.Equal("30,30,60,60", Text(map, "walls()"));
    }

    [Theory]
    [InlineData("left", "-2,0", "180,90,150,60")]
    [InlineData("right", "2,0", "60,90,150,60")]
    [InlineData("up", "0,-2", "120,150,150,60")]
    [InlineData("down", "0,2", "120,30,150,60")]
    public void Panning_with_a_button_moves_the_viewport_and_repaints(string direction, string offset, string walls)
    {
        var map = Map();

        map.Execute($"panViewport('{direction}'); runFrames();");

        Assert.Equal(offset, Text(map, "viewport()"));
        Assert.Equal(walls, Text(map, "walls()"));
    }

    [Fact]
    public void Centering_and_resetting_repaint_the_map()
    {
        var map = Map();

        map.Execute("centerViewportOn(14, 9); runFrames();");
        Assert.Equal("4,1", Text(map, "viewport()"));
        Assert.Equal("0,60,150,60", Text(map, "walls()"));

        map.Execute("resetViewport(); runFrames();");
        Assert.Equal(RoomWalls, Text(map, "walls()"));
    }

    [Fact]
    public void One_finger_drags_the_map_and_it_comes_to_rest_on_whole_squares()
    {
        var map = Map();

        map.Execute("pointer('pointerdown', 1, 300, 300); pointer('pointermove', 1, 200, 345);");

        Assert.Equal(RoomWallsAt(20, 135), Text(map, "walls()"));
        Assert.True(True(map, "map.captured.includes(1)"));

        map.Execute("pointer('pointerup', 1, 200, 345);");

        // 3.33 squares to the right and 1.5 up, rounded.
        Assert.Equal("3,-1", Text(map, "viewport()"));
        Assert.Equal(RoomWallsAt(30, 120), Text(map, "walls()"));

        // A finger that is gone no longer drags.
        map.Execute("pointer('pointermove', 1, 0, 0);");
        Assert.Equal("3,-1", Text(map, "viewport()"));
    }

    private static string RoomWallsAt(int x, int y) => $"{x},{y},150,60";

    [Theory]
    [InlineData("mouse", true)]
    // The preview of a new adventure is not a map to drag.
    [InlineData("touch", false)]
    public void A_mouse_or_a_finger_on_another_canvas_does_not_drag(string pointerType, bool playMap)
    {
        var map = Map(playMap: playMap);

        map.Execute($"pointer('pointerdown', 1, 300, 300, '{pointerType}'); pointer('pointermove', 1, 100, 100, '{pointerType}');");

        Assert.Equal("0,0", Text(map, "viewport()"));
    }

    [Theory]
    [InlineData(100, 140, 42)]
    [InlineData(40, 400, 60)]
    [InlineData(400, 20, 15)]
    public void Two_fingers_zoom_within_the_limits_and_repaint(int from, int to, int size)
    {
        var map = Map();

        map.Execute($$"""
            pointer('pointerdown', 1, 100, 100); pointer('pointerdown', 2, {{100 + from}}, 100);
            pointer('pointermove', 2, {{100 + to}}, 100);
            pointer('pointerup', 2, {{100 + to}}, 100); pointer('pointerup', 1, 100, 100);
            """);

        Assert.Equal(size, Number(map, "map.map.cubeSize"));
        Assert.EndsWith($",{5 * size},{2 * size}", Text(map, "walls()"));
        Assert.True(True(map, "Number.isInteger(viewportOffsetX) && Number.isInteger(viewportOffsetY)"));
    }

    [Fact]
    public void The_zoom_ends_with_a_reset_or_a_new_canvas()
    {
        var map = Map();
        const string zoom = "pointer('pointerdown', 1, 100, 100); pointer('pointerdown', 2, 200, 100); pointer('pointermove', 2, 400, 100); pointer('pointerup', 2, 400, 100); pointer('pointerup', 1, 100, 100);";

        map.Execute(zoom + "resetViewport(); runFrames();");
        Assert.Equal(RoomWalls, Text(map, "walls()"));

        map.Execute(zoom + "resetViewport(); showCanvas(300, 300, false); onResize(); DrawRoom(4, 3, 5, 2);");
        Assert.Equal(RoomWalls, Text(map, "walls()"));
    }

    [Theory]
    [InlineData("ArrowLeft", "-2,0")]
    [InlineData("ArrowRight", "2,0")]
    [InlineData("ArrowUp", "0,-2")]
    [InlineData("ArrowDown", "0,2")]
    public void An_arrow_key_pans_and_repaints_the_map(string key, string offset)
    {
        var map = Map();
        map.Execute("map.paints = 0;");

        var pageKeepsKey = True(map, $"pressKey('{key}', 'fluent-button', 'div')");

        Assert.False(pageKeepsKey);
        Assert.Equal(offset, Text(map, "viewport()"));
        Assert.Equal(1, Number(map, "map.paints"));
    }

    [Theory]
    [InlineData("input")]
    [InlineData("textarea")]
    // The input of a Fluent field is in its shadow root; the field is further up the path.
    [InlineData("fluent-text-field")]
    [InlineData("fluent-text-area")]
    [InlineData("fluent-number-field")]
    [InlineData("fluent-search")]
    [InlineData("fluent-select")]
    [InlineData("fluent-combobox")]
    [InlineData("fluent-option")]
    [InlineData("fluent-slider")]
    [InlineData("fluent-radio")]
    [InlineData("fluent-dialog")]
    public void An_arrow_key_of_a_form_control_is_left_to_it(string control)
    {
        var map = Map();

        foreach (var key in new[] { "ArrowLeft", "ArrowRight", "ArrowUp", "ArrowDown" })
        {
            Assert.True(True(map, $"pressKey('{key}', 'span', '{control}', 'div')"), key);
        }

        Assert.Equal("0,0", Text(map, "viewport()"));
    }

    [Fact]
    public void A_tab_keeps_left_and_right()
    {
        var map = Map();

        Assert.True(True(map, "pressKey('ArrowLeft', 'fluent-tab')"));
        Assert.True(True(map, "pressKey('ArrowRight', 'fluent-tab')"));
        Assert.False(True(map, "pressKey('ArrowDown', 'fluent-tab')"));
        Assert.Equal("0,2", Text(map, "viewport()"));
    }

    [Theory]
    [InlineData(0, true)]
    [InlineData(600, false)]
    public void Without_the_play_map_on_screen_the_arrow_keys_are_left_alone(int width, bool playMap)
    {
        var map = Map(width, width, playMap);

        Assert.True(True(map, "pressKey('ArrowDown', 'div')"));
        Assert.Equal("0,0", Text(map, "viewport()"));
    }

    [Theory]
    // A full size map stays where it is; a smaller one moves only when the room or a door is outside.
    [InlineData(800, 800, 40, "0,0")]
    [InlineData(600, 500, 4, "0,0")]
    [InlineData(600, 500, 40, "32,-4")]
    [InlineData(600, 500, 15, "7,-4")]
    public void A_smaller_map_moves_to_a_room_it_does_not_reach(int width, int height, int column, string offset)
    {
        var map = Map(width, height);

        map.Execute($"keepRoomInView({column}, 3, 5, 2);");

        Assert.Equal(offset, Text(map, "viewport()"));
    }

    [Fact]
    public void A_room_asked_for_on_a_hidden_map_is_found_when_the_map_is_shown()
    {
        var map = Map(0, 0);

        map.Execute("keepRoomInView(40, 3, 5, 2); sizeCanvas(600, 500);");

        Assert.Equal("32,-4", Text(map, "viewport()"));
    }
}
